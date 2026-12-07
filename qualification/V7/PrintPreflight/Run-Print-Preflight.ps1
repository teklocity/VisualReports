# Private qualification; Microsoft Print to PDF only, no actual spool submission intended.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$results = Join-Path $root "V7-Print-Preflight-Results-$stamp"
$work = Join-Path $root "PrintWork-$stamp"
New-Item -ItemType Directory -Path $results,$work | Out-Null
$status = 'BLOCKED_OR_FAIL'
$old = $env:VR_PRINT_RESULTS
$oldRevocation = $env:NUGET_CERT_REVOCATION_MODE
$env:VR_PRINT_RESULTS = $results
$env:NUGET_CERT_REVOCATION_MODE = 'online'
function Assert-Hash([string]$Path,[string]$Hash) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing $Path" }
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash) { throw "SHA256 mismatch: $Path" }
}
function Invoke-CheckedDotnet([string]$Name,[string[]]$Arguments) {
    $log = Join-Path $results "$Name.log"
    & dotnet @Arguments *> $log
    $code = $LASTEXITCODE
    $code | Set-Content (Join-Path $results "$Name.exit.txt")
    Get-Content -LiteralPath $log -Tail 8
    if ($code -ne 0) { throw "$Name failed (exit $code)." }
    if (Select-String -LiteralPath $log -Pattern '\bNU190[0-5]\b|\bNU30[0-9][0-9]\b' -Quiet) { throw "$Name audit/signature diagnostic; review required." }
}
try {
    if ($env:OS -ne 'Windows_NT') { throw 'Native Windows required.' }
    $inputs = @(Import-Csv (Join-Path $root 'Expected-Inputs.csv'))
    foreach ($r in $inputs) { Assert-Hash (Join-Path $root $r.File) $r.Hash }
    $inputs | Export-Csv (Join-Path $results 'verified-inputs.csv') -NoTypeInformation
    $version = (& dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or $version -notmatch '^10\.') { throw '.NET 10 SDK required.' }
    $version | Set-Content (Join-Path $results 'dotnet-version.txt')
    $feed = Join-Path $work 'PrivateFeed'; $config = Join-Path $work 'NuGet.Config'
    Copy-Item -LiteralPath (Join-Path $root 'PrivateFeed') -Destination $feed -Recurse
    Copy-Item -LiteralPath (Join-Path $root 'NuGet.Config') -Destination $config
    $private = @(Import-Csv (Join-Path $root 'Expected-Private.csv'))
    $feedFiles = @(Get-ChildItem -LiteralPath $feed -File -Filter '*.nupkg')
    if ($private.Count -ne 8 -or $feedFiles.Count -ne 8) { throw 'Expected eight private packages.' }
    foreach ($r in $private) { Assert-Hash (Join-Path $feed $r.File) $r.Hash }
    $private | Export-Csv (Join-Path $results 'verified-private.csv') -NoTypeInformation
    # Build and verify BOTH consumers before any native dialog appears.
    foreach ($kind in @('Avalonia','WinForms')) {
        $name = "Consumer$kind"; $consumer = Join-Path $work $name
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $consumer -Recurse
        $project = Join-Path $consumer "${kind}Lifecycle.csproj"
        $lock = Join-Path $consumer 'packages.lock.json'; $lockHash = (Get-FileHash -LiteralPath $lock -Algorithm SHA256).Hash
        $graph = @(Import-Csv (Join-Path $consumer 'Expected-Graph.csv'))
        $expected = if ($kind -eq 'Avalonia') {32} else {11}
        if ($graph.Count -ne $expected) { throw "Unexpected graph inventory $kind" }
        $cache = Join-Path $work "Cache-$kind"; New-Item -ItemType Directory -Path $cache | Out-Null
        Invoke-CheckedDotnet "$kind-restore" @('restore',$project,'--locked-mode','--configfile',$config,'--packages',$cache,'--no-http-cache','--verbosity','normal','-p:NuGetAudit=true','-p:NuGetAuditMode=all','-p:NuGetAuditLevel=low')
        Assert-Hash $lock $lockHash
        Copy-Item -LiteralPath $lock -Destination (Join-Path $results "$kind.packages.lock.json")
        $all = @(Get-ChildItem -LiteralPath $cache -Recurse -File -Filter '*.nupkg')
        if ($all.Count -ne $expected) { throw "Unexpected cache inventory $kind" }
        foreach ($r in $graph) {
            $match = @($all | Where-Object { $_.Name -eq $r.File }); if ($match.Count -ne 1) { throw "Missing or duplicate dependency $($r.File)" }
            Assert-Hash $match[0].FullName $r.Hash
        }
        $all | Get-FileHash -Algorithm SHA256 | Select-Object @{Name='File';Expression={Split-Path $_.Path -Leaf}},Hash | Export-Csv (Join-Path $results "$kind-graph.csv") -NoTypeInformation
        # Private unsigned packages are hash-verified, third-party signatures required.
        foreach ($f in $all) {
            $first = @($private | Where-Object { $_.File -eq $f.Name })
            if ($first.Count -eq 1) { Assert-Hash $f.FullName $first[0].Hash }
            elseif ($first.Count -eq 0) { Invoke-CheckedDotnet "$kind-signature-$($f.BaseName)" @('nuget','verify','--all',$f.FullName) }
            else { throw "Ambiguous private package $($f.Name)" }
        }
        Invoke-CheckedDotnet "$kind-build" @('build',$project,'-c','Release','--no-restore')
        Assert-Hash $lock $lockHash
    }
    Write-Host 'Only Microsoft Print to PDF, All pages, one copy. First dialog in each application: Cancel. Next three: select virtual printer and Print. If an unexpected Save PDF dialog appears, cancel it.'
    foreach ($kind in @('Avalonia','WinForms')) {
        $project = Join-Path (Join-Path $work "Consumer$kind") "${kind}Lifecycle.csproj"
        Invoke-CheckedDotnet "$kind-run" @('run','--project',$project,'-c','Release','--no-build','--no-restore')
        $proof = Join-Path $results "$kind-Print.txt"
        if (!(Test-Path -LiteralPath $proof) -or !(Select-String -LiteralPath $proof -Pattern "RESULT $($kind.ToUpperInvariant()) 4/4 PASS" -Quiet)) { throw "$kind preflight evidence missing." }
        if (Select-String -LiteralPath $proof -Pattern ' FAIL ' -Quiet) { throw "$kind failure found." }
    }
    $status = 'PRIVATE_PRINT_PREFLIGHT_COMPLETED_PENDING_REVIEW'
} catch {
    $_ | Out-String | Set-Content (Join-Path $results 'failure.txt'); Write-Warning $_
} finally {
    $env:VR_PRINT_RESULTS = $old; $env:NUGET_CERT_REVOCATION_MODE = $oldRevocation
    $status | Set-Content (Join-Path $results 'status.txt')
    Compress-Archive -Path (Join-Path $results '*') -DestinationPath "$results.zip"
    Write-Host "Return: $results.zip"; Write-Host "Status: $status"
}
if ($status -ne 'PRIVATE_PRINT_PREFLIGHT_COMPLETED_PENDING_REVIEW') { exit 1 }
