# Build the full Visual Reports documentation from an offline DocFX 2.81.0 NuGet tool.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)] [string]$DocfxNupkg,
    [switch]$SkipCompile
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$package = (Resolve-Path $DocfxNupkg).Path
$toolRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('visualreports-docfx-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $toolRoot -Force | Out-Null
try {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($package)
    try {
        foreach ($entry in $archive.Entries) {
            if (-not ($entry.FullName.StartsWith('tools/net10.0/any/') -or $entry.FullName.StartsWith('templates/'))) { continue }
            if ($entry.FullName.EndsWith('/')) { continue }
            $file = Join-Path $toolRoot ($entry.FullName.Replace('/', [IO.Path]::DirectorySeparatorChar))
            [System.IO.Directory]::CreateDirectory((Split-Path -Parent $file)) | Out-Null
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $file, $true)
        }
    }
    finally { $archive.Dispose() }
    $docfx = Join-Path $toolRoot 'tools/net10.0/any/docfx.dll'
    if (-not (Test-Path $docfx)) { throw 'The package lacks DocFX net10.0 binaries.' }
    Push-Location $root
    try {
        if (-not $SkipCompile) {
            & dotnet build VisualReports.Desktop.slnx -c Release --warnaserror
            if ($LASTEXITCODE -ne 0) { throw 'Documented API project build failed.' }
            & dotnet build VisualReports.WinForms.slnx -c Release --warnaserror
            if ($LASTEXITCODE -ne 0) { throw 'Native WinForms API build failed.' }
        }
        foreach ($dir in @('docs/api','docs/_site')) { if (Test-Path $dir) { Remove-Item -LiteralPath $dir -Recurse -Force } }
        & dotnet $docfx docs/docfx.json --warningsAsErrors 2>&1 | Tee-Object -Variable docfxOutput
        if ($LASTEXITCODE -ne 0) { throw 'DocFX site build failed.' }
        if (($docfxOutput -join "`n") -match '\b[1-9][0-9]* warning\(s\)') {
            throw 'DocFX completed with warnings; inspect the log before accepting the site.'
        }
        $python = Get-Command py -ErrorAction SilentlyContinue
        if ($null -ne $python) {
            & py -3 tools/apply_docfx_brand.py docs/_site
            if ($LASTEXITCODE -ne 0) { throw 'Brand finalization failed.' }
            & py -3 tools/check_docfx_brand.py docs/_site
            if ($LASTEXITCODE -ne 0) { throw 'Brand verification failed.' }
            & py -3 tools/check_docfx_site.py
            if ($LASTEXITCODE -ne 0) { throw 'Site verification failed.' }
            & py -3 tools/check_api_coverage.py docs/_site
        } else {
            $python = Get-Command python -ErrorAction SilentlyContinue
            if ($null -eq $python) { throw 'Python 3 is required to verify the generated documentation site.' }
            & python tools/apply_docfx_brand.py docs/_site
            if ($LASTEXITCODE -ne 0) { throw 'Brand finalization failed.' }
            & python tools/check_docfx_brand.py docs/_site
            if ($LASTEXITCODE -ne 0) { throw 'Brand verification failed.' }
            & python tools/check_docfx_site.py
            if ($LASTEXITCODE -ne 0) { throw 'Site verification failed.' }
            & python tools/check_api_coverage.py docs/_site
        }
        if ($LASTEXITCODE -ne 0) { throw 'Generated DocFX website verification failed.' }
        Write-Host "PASS: full Visual Reports DocFX website built at $root/docs/_site" -ForegroundColor Green
    }
    finally { Pop-Location }
}
finally { Remove-Item -LiteralPath $toolRoot -Recurse -Force -ErrorAction SilentlyContinue }
