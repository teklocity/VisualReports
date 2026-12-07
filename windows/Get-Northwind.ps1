<#
.SYNOPSIS
  Downloads and verifies the complete classic Northwind JSON export for offline sample reporting.
.DESCRIPTION
  This is an explicit one-time sample-data operation, not a build prerequisite.
  Subsequent dashboard runs are offline. Replaces no user report definitions.
#>
[CmdletBinding()]
param(
    [string]$Destination = (Join-Path (Split-Path $PSScriptRoot -Parent) 'samples\data\northwind.json')
)
$ErrorActionPreference = 'Stop'
$url = 'https://northwind.demodb.dev/data/northwind.json'
$target = [IO.Path]::GetFullPath($Destination)
$parent = Split-Path -Parent $target
New-Item -ItemType Directory -Path $parent -Force | Out-Null
$temp = Join-Path $parent ('.northwind-download-' + [Guid]::NewGuid().ToString('N') + '.json')
try {
    Write-Host "Downloading classic Northwind JSON from $url" -ForegroundColor Cyan
    Invoke-WebRequest -Uri $url -UseBasicParsing -OutFile $temp -TimeoutSec 90
    $bytes = (Get-Item $temp).Length
    if ($bytes -lt 100000 -or $bytes -gt 5000000) {
        throw "Unexpected Northwind JSON size: $bytes bytes. Existing data preserved."
    }
    $data = Get-Content -Path $temp -Raw -Encoding UTF8 | ConvertFrom-Json
    $expected = @{
        Customers = 93; Orders = 830; Products = 77; Employees = 9;
        Categories = 8; 'Order Details' = 2155
    }
    foreach ($table in $expected.Keys) {
        $property = $data.PSObject.Properties[$table]
        if ($null -eq $property) { throw "Missing table: $table" }
        $count = @($property.Value).Count
        if ($count -ne $expected[$table]) {
            throw "Table $table has $count records; expected $($expected[$table]). Existing data preserved."
        }
    }
    # Download and validate fully before replacing the prior local JSON.
    Move-Item -LiteralPath $temp -Destination $target -Force
    $hash = (Get-FileHash -Path $target -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Host "Northwind downloaded and verified: $bytes bytes" -ForegroundColor Green
    Write-Host "Location: $target"
    Write-Host "SHA-256: $hash"
    Write-Host "Restart the Sample Dashboard to load all 830 orders and 93 customers."
}
finally {
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
}
