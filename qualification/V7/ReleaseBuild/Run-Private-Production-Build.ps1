# Private production-configuration build and final focused native qualification.
# No automatic install, signing, version promotion, public release, or queue changes.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$work=Join-Path $root "Work-$stamp"
$results=Join-Path $root "V7-Production-Build-Results-$stamp"
New-Item -ItemType Directory -Path $work,$results | Out-Null
$state='BLOCKED_OR_FAIL'
$buildState='NOT_BUILT'
$nativeState='NOT_RUN'
$oldPrint=$env:VR_PRINT_RESULTS
$oldRevocation=$env:NUGET_CERT_REVOCATION_MODE
$oldPackages=$env:NUGET_PACKAGES
$env:NUGET_CERT_REVOCATION_MODE='online'
$src=$null
$manifest=$null
function Assert-Hash([string]$Path,[string]$Hash) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) {throw "Missing file: $Path"}
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash) {throw "SHA256 mismatch: $Path"}
}
function Run-Logged([string]$Name,[string]$Exe,[string[]]$Arguments,[switch]$Audit) {
    $log=Join-Path $results "$Name.log"
    Write-Host "Running $Name"
    & $Exe @Arguments *> $log
    $code=$LASTEXITCODE
    $code | Set-Content (Join-Path $results "$Name.exit.txt")
    Get-Content -LiteralPath $log -Tail 6 | Write-Host
    if ($code -ne 0) {throw "$Name failed (exit $code). See $log"}
    if ($Audit -and (Select-String -LiteralPath $log -Pattern '\bNU190[0-5]\b|\bNU30[0-9][0-9]\b' -Quiet)) {throw "$Name audit/signature diagnostics; review required."}
}
function Verify-Source {
    foreach($f in $manifest.files.PSObject.Properties){Assert-Hash (Join-Path $work $f.Name) $f.Value}
}
function Assert-VirtualQueue {
    $q=Get-Printer -Name 'Microsoft Print to PDF' -ErrorAction Stop
    if ($q.Name -ne 'Microsoft Print to PDF' -or $q.DriverName -ne 'Microsoft Print To PDF' -or $q.PortName -ne 'PORTPROMPT:') {throw 'Expected Microsoft PDF virtual queue/driver/PORTPROMPT: not present. No alternate queue or configuration change permitted.'}
    if (@(Get-PrintJob -PrinterName $q.Name -ErrorAction Stop).Count -ne 0) {throw 'Virtual queue not empty; do not cancel existing jobs.'}
    $q | Select-Object Name,DriverName,PortName | ConvertTo-Json | Set-Content (Join-Path $results 'virtual-queue.json')
}
function Build-Consumer([string]$Name,[string]$Folder,[string]$Config,[string]$Cache) {
    $project=@(Get-ChildItem -LiteralPath $Folder -Filter '*.csproj' -File)
    if ($project.Count -ne 1) {throw "Expected one project in $Folder"}
    $path=$project[0].FullName
    $lock=Join-Path $Folder 'packages.lock.json'
    $hash=(Get-FileHash -LiteralPath $lock -Algorithm SHA256).Hash
    Run-Logged "$Name-restore" 'dotnet' @('restore',$path,'--locked-mode','--configfile',$Config,'--packages',$Cache,'-p:NuGetAudit=true','-p:NuGetAuditMode=all','-p:NuGetAuditLevel=low') -Audit
    Assert-Hash $lock $hash
    # Every package is compared against the previously signature-qualified Windows graph.
    # First-party unsigned packages retain their exact approved private hashes.
    $graph=@(Import-Csv (Join-Path $Folder 'Expected-Graph.csv'))
    $assets=Get-Content -Raw (Join-Path $Folder 'obj\project.assets.json') | ConvertFrom-Json
    $actual=@($assets.libraries.PSObject.Properties | Where-Object {$_.Value.type -eq 'package'} | ForEach-Object {($_.Name -replace '/','.')+'.nupkg'})
    if (@(Compare-Object @($graph.File | Sort-Object) @($actual | Sort-Object)).Count -ne 0) {throw "Unexpected dependency graph: $Name"}
    foreach($r in $graph){
        $match=@(Get-ChildItem -LiteralPath $Cache -Recurse -File -Filter $r.File)
        if ($match.Count -ne 1){throw "Missing/duplicate package $($r.File)"}
        Assert-Hash $match[0].FullName $r.Hash
    }
    $graph | Export-Csv (Join-Path $results "$Name-verified-graph.csv") -NoTypeInformation
    Run-Logged "$Name-build" 'dotnet' @('build',$path,'-c','Release','--no-restore')
    Assert-Hash $lock $hash
    return $path
}
try {
    if ($env:OS -ne 'Windows_NT'){throw 'Native Windows required.'}
    foreach($r in @(Import-Csv (Join-Path $root 'Expected-Kit.csv'))){Assert-Hash (Join-Path $root $r.File) $r.Hash}
    $sdk=(& dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or $sdk -notmatch '^10\.'){throw '.NET 10 SDK required.'}
    $sdk | Set-Content (Join-Path $results 'dotnet-version.txt')
    Expand-Archive -LiteralPath (Join-Path $root 'Source.zip') -DestinationPath $work
    $src=Join-Path $work 'VisualReports'
    $manifest=Get-Content -Raw (Join-Path $src 'engineering\V7-RELEASE-BUILD-SOURCE-INTEGRITY-20261127.json') | ConvertFrom-Json
    Verify-Source
    'PASS all manifest-covered source files before build' | Set-Content (Join-Path $results 'source-before.txt')
    $private=@(Import-Csv (Join-Path $root 'Expected-Private.csv'))
    if ($private.Count -ne 8 -or @(Get-ChildItem (Join-Path $root 'PrivateFeed') -File -Filter '*.nupkg').Count -ne 8){throw 'Expected eight private packages.'}
    foreach($r in $private){Assert-Hash (Join-Path (Join-Path $root 'PrivateFeed') $r.File) $r.Hash}
    $private | Export-Csv (Join-Path $results 'verified-private.csv') -NoTypeInformation
    # The original source auditor covers Desktop/headless and RID-specific source projects.
    # Supplement it with the exact self-contained shipping graph. Do not repeat accepted consumer GUI/PDF/package creation.
    $sourceConfig=Join-Path $src 'NuGet.Config'
    if (Test-Path $sourceConfig){throw 'Unexpected root NuGet.Config in authoritative source.'}
    @'
<configuration><packageSources><clear/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources><auditSources><clear/><add key="security" value="https://data.nuget.org/v3/index.json"/></auditSources></configuration>
'@ | Set-Content -LiteralPath $sourceConfig -Encoding UTF8
    Push-Location $src
    try {
        Run-Logged 'source-online-audit' 'powershell.exe' @('-NoProfile','-File',(Join-Path $src 'windows\Run-Online-Dependency-Audit.ps1')) -Audit
        $audits=@(Get-ChildItem (Join-Path $src 'artifacts\qa') -Directory -Filter 'online-nuget-audit-*')
        if($audits.Count -ne 1){throw 'Missing/ambiguous source audit evidence'}
        Copy-Item -LiteralPath $audits[0].FullName -Destination (Join-Path $results 'SourceAudit') -Recurse
        if ((Get-Content -Raw (Join-Path $results 'SourceAudit\audit-result.json') | ConvertFrom-Json).status -ne 'PASS'){throw 'Source online audit did not pass.'}
        $targets=@(
            @{Name='Designer';Path='src\VisualReports.Designer.Avalonia\VisualReports.Designer.Avalonia.csproj';Assembly='VisualReports.Designer.Avalonia'},
            @{Name='Dashboard';Path='samples\PrintPreview\VisualReports.Example.PrintPreview.csproj';Assembly='VisualReports.Example.PrintPreview'}
        )
        foreach($t in $targets){
            Run-Logged "$($t.Name)-shipping-audit" 'dotnet' @('restore',$t.Path,'-r','win-x64','-p:SelfContained=true','--configfile',$sourceConfig,'--force-evaluate','-p:NuGetAudit=true','-p:NuGetAuditMode=all','-p:NuGetAuditLevel=low','--verbosity','normal') -Audit
            $asset=Join-Path (Split-Path $t.Path -Parent) 'obj\project.assets.json'
            Copy-Item -LiteralPath $asset -Destination (Join-Path $results "$($t.Name)-audited-assets.json")
        }
        # Existing, private, native Inno Setup build. It compiles both actual win-x64 self-contained apps.
        Run-Logged 'installer-build' (Join-Path $src 'windows\Build-Windows-Setup.cmd') @()
        $setup=Join-Path $src 'artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe'
        if (!(Test-Path -LiteralPath $setup -PathType Leaf) -or (Get-Item $setup).Length -le 0){throw 'Native setup artifact missing.'}
        $buildState='BUILT_PRIVATE_NOT_APPROVED'
        Get-FileHash -LiteralPath $setup -Algorithm SHA256 | Select-Object Path,Hash | Export-Csv (Join-Path $results 'installer-sha256.csv') -NoTypeInformation
        $setup | Set-Content (Join-Path $results 'installer-path.txt')
        # Collect actual payload tree and exact package graph; no Python installation required.
        $notice=@(Import-Csv (Join-Path $src 'engineering\OSS-PACKAGE-METADATA-20261117.csv'))
        $payloadProblems=@()
        foreach($t in $targets){
            $dir=Join-Path $src "artifacts\installer\publish\$($t.Name)"
            foreach($ext in @('.exe','.dll','.deps.json','.runtimeconfig.json')){if (!(Test-Path -LiteralPath (Join-Path $dir ($t.Assembly+$ext)) -PathType Leaf)){throw "Missing $($t.Name) payload $ext"}}
            $deps=Join-Path $dir ($t.Assembly+'.deps.json')
            $libs=(Get-Content -Raw $deps | ConvertFrom-Json).libraries.PSObject.Properties
            $audited=(Get-Content -Raw (Join-Path $results "$($t.Name)-audited-assets.json") | ConvertFrom-Json).libraries.PSObject.Properties
            $published=Get-Content -Raw (Join-Path (Split-Path $t.Path -Parent) 'obj\project.assets.json') | ConvertFrom-Json
            $packageRows=@($libs | Where-Object {$_.Value.type -eq 'package'})
            if($packageRows.Count -eq 0){throw "$($t.Name) published graph empty"}
            foreach($l in $packageRows){
                $parts=$l.Name -split '/',2
                $row=@($notice | Where-Object {$_.package_id -eq $parts[0] -and $_.version -eq $parts[1]})
                if($row.Count -ne 1){$payloadProblems+="$($t.Name) unlisted notice dependency $($l.Name)";continue}
                if($l.Name -notin @($audited.Name)){$payloadProblems+="$($t.Name) dependency not in audited shipping graph $($l.Name)"}
                $assetRow=$published.libraries.PSObject.Properties[$l.Name]
                if(!$assetRow){$payloadProblems+="$($t.Name) dependency not in final assets $($l.Name)";continue}
                $archives=@(foreach($base in $published.packageFolders.PSObject.Properties.Name){$pkg=Join-Path $base $assetRow.Value.path; $file=Join-Path $pkg ($parts[0].ToLowerInvariant()+'.'+$parts[1]+'.nupkg'); if(Test-Path -LiteralPath $file -PathType Leaf){$file}})
                if($archives.Count -lt 1){$payloadProblems+="$($t.Name) missing package archive $($l.Name)"}else{Assert-Hash $archives[0] $row[0].local_nupkg_sha256}
            }
            foreach($unsafe in @('northwind.json','appearance.json','user-secrets.json')){if (@(Get-ChildItem -LiteralPath $dir -Recurse -File -Filter $unsafe).Count){$payloadProblems+="$($t.Name) private material $unsafe"}}
            Copy-Item -LiteralPath $deps -Destination (Join-Path $results "$($t.Name).deps.json")
            Copy-Item -LiteralPath (Join-Path $dir ($t.Assembly+'.runtimeconfig.json')) -Destination (Join-Path $results "$($t.Name).runtimeconfig.json")
            Copy-Item -LiteralPath (Join-Path (Split-Path $t.Path -Parent) 'obj\project.assets.json') -Destination (Join-Path $results "$($t.Name)-published-assets.json")
            Get-ChildItem -LiteralPath $dir -Recurse -File | ForEach-Object{[pscustomobject]@{File=$_.FullName.Substring($dir.Length+1);Bytes=$_.Length;Hash=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash}} | Export-Csv (Join-Path $results "$($t.Name)-payload.csv") -NoTypeInformation
        }
        $payloadProblems | Set-Content (Join-Path $results 'payload-problems.txt')
        if ($payloadProblems.Count){throw ('Payload graph requires review: '+($payloadProblems -join '; '))}
        'PASS staged source dependency/notice/hash reconciliation only. Native legal rights/signing/installation remain separate.' | Set-Content (Join-Path $results 'payload-status.txt')
    } finally {Pop-Location}
    # Next true Windows-only gates, using a shared cache and no repeat signature operations for already authenticated bytes.
    $cache=Join-Path $work 'ConsumerCache'
    New-Item -ItemType Directory -Path $cache | Out-Null
    $config=Join-Path $root 'NuGet.Config'
    $env:VR_PRINT_RESULTS=$results
    $pre=Join-Path $src 'qualification\V7\PrintPreflight'
    $release=Join-Path $src 'qualification\V7\ReleaseBuild'
    $a=Build-Consumer 'Avalonia-Print' (Join-Path $pre 'ConsumerAvalonia') $config $cache
    $w=Build-Consumer 'WinForms-Print' (Join-Path $pre 'ConsumerWinForms') $config $cache
    $spool=Build-Consumer 'Spool-Abort' (Join-Path $release 'SpoolAbort') $config $cache
    $ma=Build-Consumer 'Avalonia-Manual' (Join-Path $release 'ManualAvalonia') $config $cache
    $mw=Build-Consumer 'WinForms-Manual' (Join-Path $release 'ManualWinForms') $config $cache
    @("dotnet run --project `"$ma`" -c Release --no-build --no-restore","dotnet run --project `"$mw`" -c Release --no-build --no-restore") | Set-Content (Join-Path $results 'manual-host-commands.txt')
    Assert-VirtualQueue
    Write-Host 'Printer preflight: each framework: first dialog CANCEL; next three choose Microsoft Print to PDF, All pages, one copy. NEVER choose a physical queue. Cancel unexpected Save As dialogs.'
    Run-Logged 'Avalonia-Print-run' 'dotnet' @('run','--project',$a,'-c','Release','--no-build','--no-restore')
    if (!(Select-String -LiteralPath (Join-Path $results 'Avalonia-Print.txt') -Pattern 'RESULT AVALONIA 4/4 PASS' -Quiet)){throw 'Avalonia print evidence not passed.'}
    Assert-VirtualQueue
    Run-Logged 'WinForms-Print-run' 'dotnet' @('run','--project',$w,'-c','Release','--no-build','--no-restore')
    if (!(Select-String -LiteralPath (Join-Path $results 'WinForms-Print.txt') -Pattern 'RESULT WINFORMS 4/4 PASS' -Quiet)){throw 'WinForms print evidence not passed.'}
    Assert-VirtualQueue
    # Separate real post-EndPage virtual spool test. Never alter or cancel any unrelated printer/job.
    $title='VR7-ABORT-'+[Guid]::NewGuid().ToString('N')
    $tempPdf=Join-Path $work "$title.pdf"
    Write-Host 'Next: one two-page synthetic virtual spool cancellation test. If Windows requests a PDF filename, use this disposable path:'
    Write-Host $tempPdf
    Run-Logged 'Spool-Abort-run' 'dotnet' @('run','--project',$spool,'-c','Release','--no-build','--no-restore','--',$title)
    $proof=Join-Path $results 'Spool-Abort-run.log'
    if (!(Select-String -LiteralPath $proof -Pattern '^AFTER_ENDPAGE 1$' -Quiet) -or !(Select-String -LiteralPath $proof -Pattern '^PASS post-EndPage cancellation' -Quiet)){throw 'Post-EndPage cancellation not evidenced.'}
    $deadline=(Get-Date).AddSeconds(30)
    do {$remaining=@(Get-PrintJob -PrinterName 'Microsoft Print to PDF' -ErrorAction Stop | Where-Object {$_.DocumentName -eq $title});if(!$remaining.Count){break};Start-Sleep -Milliseconds 500} while ((Get-Date) -lt $deadline)
    if($remaining.Count){throw 'Unique test job remained visible; do not cancel unrelated jobs.'}
    [pscustomobject]@{Title=$title;RemainingMatchingJobs=$remaining.Count;TemporaryOutputExists=(Test-Path $tempPdf);Scope='After EndPage cancellation and queue observation; AbortDoc return not exposed'} | ConvertTo-Json | Set-Content (Join-Path $results 'spool-abort-observation.json')
    $nativeState='AUTOMATED_FOCUSED_NATIVE_TESTS_COMPLETED_PENDING_REVIEW'
    $state='PRIVATE_BUILD_AND_NATIVE_TESTS_COMPLETE_PENDING_REVIEW'
    Write-Host 'Build and focused printer tests finished. Do not install or publish automatically. Manual UX and release decisions remain.'
} catch {$_ | Out-String | Set-Content (Join-Path $results 'failure.txt');Write-Warning $_}
finally {
    if($manifest -and $src){try{Verify-Source;'PASS all manifest-covered source files after work' | Set-Content (Join-Path $results 'source-after.txt')}catch{$_ | Out-String | Set-Content (Join-Path $results 'source-after-failure.txt');$state='BLOCKED_OR_FAIL'}}
    $env:VR_PRINT_RESULTS=$oldPrint;$env:NUGET_CERT_REVOCATION_MODE=$oldRevocation;$env:NUGET_PACKAGES=$oldPackages
    [ordered]@{Status=$state;Build=$buildState;Native=$nativeState;PublicReleaseApproved=$false;Work=$work} | ConvertTo-Json | Set-Content (Join-Path $results 'status.json')
    Compress-Archive -Path (Join-Path $results '*') -DestinationPath "$results.zip"
    Write-Host "Return: $results.zip"
    Write-Host "Build: $buildState; Native: $nativeState; Status: $state"
}
if ($state -ne 'PRIVATE_BUILD_AND_NATIVE_TESTS_COMPLETE_PENDING_REVIEW'){exit 1}
