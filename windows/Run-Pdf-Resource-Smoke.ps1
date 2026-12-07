<#
.SYNOPSIS
    Record VR-010 managed PDF retention and execution timing on native Windows.
.DESCRIPTION
    Executes the dependency-free engine regression suite and optional 240-page
    resource measurement. This is a local CPU/managed-memory diagnostic only;
    it is NOT a GUI/scale/GPU/handle/printing or Windows release sign-off.
#>
[CmdletBinding()]
param([ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core' -and -not $IsWindows) {
    throw 'This diagnostic wrapper is intended for a native Windows desktop.'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$folder = Join-Path $root ('artifacts\qa\windows-pdf-resource-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$original = [Environment]::GetEnvironmentVariable('VR_PDF_RESOURCE_DIAGNOSTIC', 'Process')
Push-Location $root
try {
    $env:VR_PDF_RESOURCE_DIAGNOSTIC = '1'
    $lines = @(& dotnet run --project tests/VisualReports.SelfTests -c $Configuration --no-restore 2>&1)
    $lines | Set-Content -LiteralPath (Join-Path $folder 'resource-diagnostic.log') -Encoding utf8
    if ($LASTEXITCODE -ne 0) { throw "Resource regression run failed with exit code $LASTEXITCODE" }
    $summary = @($lines | Where-Object { $_ -match '^RESULT ([1-9][0-9]*)/\1 PASS$' })
    $record = @($lines | Where-Object { $_ -match '^VR_PDF_RESOURCE_DIAGNOSTIC,' })
    if ($summary.Count -ne 1 -or $record.Count -ne 1) {
        throw 'Missing full-pass regression summary or mandatory resource measurement.'
    }
    $record | Set-Content -LiteralPath (Join-Path $folder 'resource-measurement.csv') -Encoding utf8
    Write-Host "PASS: Windows PDF resource measurement saved to $folder" -ForegroundColor Green
    Write-Host $record[0]
    Write-Warning 'Only measured managed first-write retention, process peak working set and elapsed time. GPU, handle, long-run and printer acceptance remain OPEN.'
}
finally {
    [Environment]::SetEnvironmentVariable('VR_PDF_RESOURCE_DIAGNOSTIC', $original, 'Process')
    Pop-Location
}
