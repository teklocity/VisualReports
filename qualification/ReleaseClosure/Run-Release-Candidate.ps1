# Private 1.0.0 candidate rebuild and WinForms sample delta; no repeated native printing.
# No automatic install, signing, version promotion, public release, or queue changes.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$work=Join-Path $root "Work-$stamp"
$results=Join-Path $root "VisualReports-1.0.0-Release-Results-$stamp"
New-Item -ItemType Directory -Path $work,$results | Out-Null
$state='BLOCKED_OR_FAIL'
$buildState='NOT_BUILT'
$nativeState='NOT_RUN'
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
    $manifest=Get-Content -Raw (Join-Path $src 'engineering\release-closure-20261130\Source-Integrity.json') | ConvertFrom-Json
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
        # Explicitly verify that the new authentic datasets AND attribution ship in the Dashboard.
        $dataRoot=Join-Path $src 'samples\data\real-world'
        $stage=Join-Path $src 'artifacts\installer\publish\Dashboard\real-world'
        $dataFiles=@('ATTRIBUTION.md','provenance.json','raw/sec-microsoft-companyfacts.json','raw/treasury-average-interest-rates.json','raw/worldbank-us-gdp.json')
        $actualData=@(Get-ChildItem -LiteralPath $stage -Recurse -File | ForEach-Object {$_.FullName.Substring($stage.Length+1).Replace('\','/')})
        if (@(Compare-Object ($dataFiles | Sort-Object) ($actualData | Sort-Object)).Count -ne 0){throw 'Unexpected or missing real-world staged file.'}
        $dataRows=@(foreach($f in $dataFiles){
            $original=if($f -eq 'ATTRIBUTION.md'){Join-Path $dataRoot $f}else{Join-Path (Join-Path $dataRoot 'snapshot') $f}
            $h=(Get-FileHash -LiteralPath $original -Algorithm SHA256).Hash
            Assert-Hash (Join-Path $stage $f) $h
            [pscustomobject]@{File=$f;Hash=$h}
        })
        $dataRows | Export-Csv (Join-Path $results 'public-data-payload.csv') -NoTypeInformation
        # Native sample selection correction only. Smoke exits itself; never prints or saves.
        $sample='samples\EmbeddedWinFormsPreview\VisualReports.Example.EmbeddedWinForms.csproj'
        Run-Logged 'WinForms-delta-restore' 'dotnet' @('restore',$sample,'--configfile',$sourceConfig,'-p:NuGetAudit=true','-p:NuGetAuditMode=all','-p:NuGetAuditLevel=low') -Audit
        Run-Logged 'WinForms-delta-build' 'dotnet' @('build',$sample,'-c','Release','--no-restore','--warnaserror')
        $oldSmoke=$env:VR_EMBEDDED_WINFORMS_SMOKE_OUTPUT
        $oldLifecycle=$env:VR_WINFORMS_LIFECYCLE_SMOKE_OUTPUT
        try {
            Remove-Item Env:VR_WINFORMS_LIFECYCLE_SMOKE_OUTPUT -ErrorAction SilentlyContinue
            foreach($id in @('public-microsoft','public-economy')){
                $resultFile=Join-Path $results "$id-smoke.txt"
                $env:VR_EMBEDDED_WINFORMS_SMOKE_OUTPUT=$resultFile
                Run-Logged "$id-run" 'dotnet' @('run','--project',$sample,'-c','Release','--no-build','--no-restore','--','--public-data',$id)
                if (!(Test-Path -LiteralPath $resultFile) -or !(Select-String -LiteralPath $resultFile -Pattern '^PASS .*standalone current report and permission parity' -Quiet)){throw "Native sample selection test failed: $id"}
            }
        }finally{$env:VR_EMBEDDED_WINFORMS_SMOKE_OUTPUT=$oldSmoke;$env:VR_WINFORMS_LIFECYCLE_SMOKE_OUTPUT=$oldLifecycle}
        $payloadProblems | Set-Content (Join-Path $results 'payload-problems.txt')
        if ($payloadProblems.Count){throw ('Payload graph requires review: '+($payloadProblems -join '; '))}
        'PASS staged source dependency/notice/hash reconciliation only. Native legal rights/signing/installation remain separate.' | Set-Content (Join-Path $results 'payload-status.txt')
    } finally {Pop-Location}
    # Build exact previously qualified package-only hosts for remaining MANUAL accessibility/dialog checks.
    # Do not repeat printer, PDF worker, or ordinary consumer smoke qualification.
    $cache=Join-Path $work 'ConsumerCache'
    New-Item -ItemType Directory -Path $cache | Out-Null
    $config=Join-Path $root 'NuGet.Config'
    $release=Join-Path $src 'qualification\V7\ReleaseBuild'
    $ma=Build-Consumer 'Avalonia-Manual' (Join-Path $release 'ManualAvalonia') $config $cache
    $mw=Build-Consumer 'WinForms-Manual' (Join-Path $release 'ManualWinForms') $config $cache
    @("dotnet run --project `"$ma`" -c Release --no-build --no-restore","dotnet run --project `"$mw`" -c Release --no-build --no-restore") | Set-Content (Join-Path $results 'manual-host-commands.txt')
    $nativeState='WINFORMS_SELECTION_SMOKE_COMPLETED_PENDING_REVIEW'
    $state='PRIVATE_BUILD_AND_NATIVE_TESTS_COMPLETE_PENDING_REVIEW'
    Write-Host 'Private build and native sample delta complete. No automatic installation, printing or public release.'
} catch {$_ | Out-String | Set-Content (Join-Path $results 'failure.txt');Write-Warning $_}
finally {
    if($manifest -and $src){try{Verify-Source;'PASS all manifest-covered source files after work' | Set-Content (Join-Path $results 'source-after.txt')}catch{$_ | Out-String | Set-Content (Join-Path $results 'source-after-failure.txt');$state='BLOCKED_OR_FAIL'}}
    $env:NUGET_CERT_REVOCATION_MODE=$oldRevocation;$env:NUGET_PACKAGES=$oldPackages
    [ordered]@{Status=$state;Build=$buildState;Native=$nativeState;PublicReleaseApproved=$false;Work=$work} | ConvertTo-Json | Set-Content (Join-Path $results 'status.json')
    Compress-Archive -Path (Join-Path $results '*') -DestinationPath "$results.zip"
    Write-Host "Return: $results.zip"
    Write-Host "Build: $buildState; Native: $nativeState; Status: $state"
}
if ($state -ne 'PRIVATE_BUILD_AND_NATIVE_TESTS_COMPLETE_PENDING_REVIEW'){exit 1}
