param(
    [ValidateSet('Debug','Release')]
    [string]$Configuration = 'Release',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'samples/PrintPreview/VisualReports.Example.PrintPreview.csproj'
Push-Location $root
try {
    if (-not $NoBuild) {
        & dotnet restore $project
        if ($LASTEXITCODE -ne 0) { throw "Sample Dashboard restore failed ($LASTEXITCODE)." }
        & dotnet build $project -c $Configuration --no-restore
        if ($LASTEXITCODE -ne 0) { throw "Sample Dashboard build failed ($LASTEXITCODE)." }
    }
    & dotnet run --project $project -c $Configuration --no-build --no-restore -- --dashboard
    if ($LASTEXITCODE -ne 0) { throw "Sample Dashboard ended with error ($LASTEXITCODE)." }
}
finally { Pop-Location }
