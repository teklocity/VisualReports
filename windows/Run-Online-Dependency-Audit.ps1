<#
.SYNOPSIS
    Online, fail-closed NuGet vulnerability audit for Visual Reports v1.0.
.DESCRIPTION
    Must run on a network-enabled development machine with .NET SDK 10.
    Checks that the NuGet audit service serves VulnerabilityInfo, restores
    both solutions AND both win-x64 shipping project graphs with transitive
    auditing enabled; records vulnerability and full-inventory JSON, and
    fails on any advisories or missing audit evidence.
    Makes no changes to production code or printer settings.
.EXAMPLE
    .\windows\Run-Online-Dependency-Audit.ps1
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$evidence = Join-Path $root "artifacts\qa\online-nuget-audit-$stamp"
New-Item -Path $evidence -ItemType Directory -Force | Out-Null
$report = [ordered]@{gate='NuGet online audit'; started=(Get-Date).ToString('o');
    status='BLOCKED'; sdk=$null; evidence=$evidence; checks=@(); findings=@(); targets=@()}
$failed = $false
# Use the same native process launch proven by the Windows restore diagnostic.
# Separate stdout/stderr: Windows PowerShell 5.1 native stream adapters must not
# interrupt execution or contaminate JSON. Start-Process does not use those adapters.
function Invoke-AuditNative([string[]]$Arguments, [string]$Stdout, [string]$Stderr) {
    # All arguments are fixed switches or file paths. Quote every token for
    # Start-Process (which joins its ArgumentList); reject ambiguous quoting.
    $quoted = @($Arguments | ForEach-Object {
        if ($_ -match '["\r\n]' -or $_.EndsWith('\')) {throw "Unsupported native argument: $_"}
        '"' + $_ + '"'
    })
    $process = Start-Process -FilePath $dotnet -WorkingDirectory $root `
        -ArgumentList $quoted -RedirectStandardOutput $Stdout `
        -RedirectStandardError $Stderr -NoNewWindow -Wait -PassThru -ErrorAction Stop
    $code = $process.ExitCode
    Set-Content -LiteralPath ($Stdout + '.exit.txt') -Value $code -Encoding UTF8
    if ($null -eq $code -or $code -ne 0) {throw "Native audit command failed ($code); stdout: $Stdout; stderr: $Stderr"}
    if (!(Test-Path -LiteralPath $Stdout -PathType Leaf) -or !(Test-Path -LiteralPath $Stderr -PathType Leaf)) {throw "Native audit output missing: $Stdout / $Stderr"}
    if ((Get-Item -LiteralPath $Stdout).Length -eq 0) {throw "Native audit stdout empty: $Stdout"}
    $diagnostics = @(Select-String -LiteralPath @($Stdout,$Stderr) -Pattern '\bNU190[0-5]\b|\bNU30[0-9][0-9]\b')
    if ($diagnostics.Count -gt 0) {
        $report.findings += @($diagnostics | ForEach-Object { "${Stdout}: $($_.Line)" })
        throw "NuGet audit/signature diagnostics present; inspect $Stdout and $Stderr"
    }
}
try {
    $dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    $versionLog = Join-Path $evidence 'sdk-version.log'
    Invoke-AuditNative @('--version') $versionLog (Join-Path $evidence 'sdk-version.stderr.log')
    $sdk = (Get-Content -Raw -LiteralPath $versionLog -Encoding UTF8).Trim()
    if (-not $sdk.StartsWith('10.')) {throw "Requires .NET 10 SDK; found $sdk"}
    $report.sdk=$sdk
    $service = Invoke-RestMethod -Uri 'https://data.nuget.org/v3/index.json' -TimeoutSec 40
    $vulnerabilityResources = @($service.resources | Where-Object { $_.'@type' -match 'VulnerabilityInfo' })
    if ($vulnerabilityResources.Count -eq 0) {throw 'NuGet security endpoint did not advertise VulnerabilityInfo; audit is untrusted.'}
    $report.checks += 'VulnerabilityInfo service discovered'
    # Dedicated config avoids treating a package-cache-only offline restore as a security scan.
    $config = Join-Path $evidence 'NuGet.Audit.Config'
    @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources>
  <auditSources><clear /><add key="nuget-security" value="https://data.nuget.org/v3/index.json" /></auditSources>
</configuration>
'@ | Set-Content -LiteralPath $config -Encoding UTF8
    Push-Location $root
    try {
        # Audit source graph AND the runtime-specific dependency graphs of both
        # actual installer payloads. A solution-only restore can miss packages
        # selected only for win-x64; those packages must not escape review.
        $targets = @(
            @{label='DesktopSolution'; path='VisualReports.Desktop.slnx'; runtime=$null},
            @{label='HeadlessSolution'; path='VisualReports.slnx'; runtime=$null},
            @{label='WinFormsSolution'; path='VisualReports.WinForms.slnx'; runtime=$null},
            @{label='WinX64Designer'; path='src/VisualReports.Designer.Avalonia/VisualReports.Designer.Avalonia.csproj'; runtime='win-x64'},
            @{label='WinX64Dashboard'; path='samples/PrintPreview/VisualReports.Example.PrintPreview.csproj'; runtime='win-x64'}
        )
        foreach($target in $targets) {
            $name = $target.label
            $path = $target.path
            if (-not (Test-Path -LiteralPath $path)) {throw "Missing audit target: $path"}
            $restoreArgs = @('restore', $path, '--configfile', $config, '--force-evaluate',
                '-p:NuGetAudit=true', '-p:NuGetAuditMode=all', '-p:NuGetAuditLevel=low', '--verbosity', 'normal')
            if ($target.runtime) {$restoreArgs += @('-r', $target.runtime, '-p:SelfContained=true')}
            $log=Join-Path $evidence "$name.restore.log"
            Invoke-AuditNative $restoreArgs $log (Join-Path $evidence "$name.restore.stderr.log")
            $report.checks += "Audit-enabled restore completed: $name"

            $jsonFile=Join-Path $evidence "$name.vulnerable.json"
            Invoke-AuditNative @('package','list','--project',$path,'--include-transitive','--vulnerable','--format','json','--no-restore') $jsonFile (Join-Path $evidence "$name.vulnerable.stderr.log")
            $parsed = Get-Content -Raw -LiteralPath $jsonFile -Encoding UTF8 | ConvertFrom-Json
            if (-not $parsed.projects) {throw "Vulnerability JSON missing projects: $jsonFile"}
            foreach($project in @($parsed.projects)) {
                foreach($framework in @($project.frameworks)) {
                    foreach($item in @($framework.topLevelPackages) + @($framework.transitivePackages)) {
                        if ($item.vulnerabilities -and @($item.vulnerabilities).Count -gt 0) {
                            $report.findings += "${name}: $($project.path): $($item.id) $($item.resolvedVersion) vulnerability"
                        }
                    }
                }
            }
            if (@($report.findings).Count -gt 0) {throw "NuGet reported vulnerable dependencies in $name"}
            # Full inventory is needed to reconcile transitive dependencies and
            # native/runtime-specific package closure before final distribution.
            $allJsonFile=Join-Path $evidence "$name.all-packages.json"
            Invoke-AuditNative @('package','list','--project',$path,'--include-transitive','--format','json','--no-restore') $allJsonFile (Join-Path $evidence "$name.all-packages.stderr.log")
            $allParsed = Get-Content -Raw -LiteralPath $allJsonFile -Encoding UTF8 | ConvertFrom-Json
            if (-not $allParsed.projects) {throw "Full inventory JSON missing projects: $allJsonFile"}
            $report.targets += $name
            $report.checks += "Direct/transitive advisory list clear and package inventory captured: $name"
        }
        $report.status='PASS'
    } finally {Pop-Location}
} catch {
    $report.status='BLOCKED_OR_FAIL'
    $report.error=$_.Exception.Message
    if ([string]::IsNullOrWhiteSpace($report.error)) {$report.error=($_ | Out-String).Trim()}
    $report.errorDetail=($_ | Out-String).Trim()
    Write-Host "SECURITY GATE NOT CLEARED: $($report.error)" -ForegroundColor Red
    $failed=$true
} finally {
    $report.completed=(Get-Date).ToString('o')
    $result=Join-Path $evidence 'audit-result.json'
    $report | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $result -Encoding UTF8
    Write-Host "Evidence: $result"
}
if ($failed) {exit 1}
Write-Host 'NuGet online vulnerability audit PASS (current advisory feed; not a guarantee of zero vulnerabilities).' -ForegroundColor Green
