<#
Read-only private release preflight of both actual Windows publish trees and optionally
an installed Visual Reports directory. Requires Python 3. No publication or approval.
Example: .\windows\Verify-Windows-Payload.ps1
Example: .\windows\Verify-Windows-Payload.ps1 -InstalledRoot "$env:LOCALAPPDATA\Programs\TEKlocity\Visual Reports"
#>
[CmdletBinding()]
param([string]$InstalledRoot)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$python=(Get-Command python -ErrorAction SilentlyContinue)
if (-not $python) { throw 'Python 3 is required for the private Windows binary payload verifier.' }
$dest=Join-Path $root 'artifacts\qa\windows-payload-preflight.json'
$args=@((Join-Path $root 'tools\verify_windows_payload.py'), '--publish-root',
    (Join-Path $root 'artifacts\installer\publish'), '--output', $dest)
if ($InstalledRoot) {$args += @('--installed-root', $InstalledRoot)}
& $python.Source @args
if ($LASTEXITCODE -ne 0) {throw 'Windows binary notice-closure preflight BLOCKED; inspect the JSON evidence.'}
Write-Host 'SCOPED PREFLIGHT PASS — independent legal/security/Windows/owner approvals still required.'
