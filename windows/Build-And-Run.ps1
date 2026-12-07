<#
.SYNOPSIS
    Restore, compile, test and optionally launch Visual Reports on Windows.
    The default validation builds the Desktop solution and the engine self-tests without
    generating the optional console/PDF tutorial outputs. -FullValidation runs all samples.
.DESCRIPTION
    The source handoff does not redistribute Avalonia/Skia binaries. Online NuGet restore is
    supported, or supply the CTO-provided Archy-NuGet-Nupkgs ZIP with -NuGetZip.
.EXAMPLE
    .\windows\Build-And-Run.ps1
.EXAMPLE
    .\windows\Build-And-Run.ps1 -NuGetZip "C:\Downloads\Archy-NuGet-Nupkgs(3).zip"
.EXAMPLE
    .\windows\Build-And-Run.ps1 -NoLaunch
.EXAMPLE
    .\windows\Build-And-Run.ps1 -NoLaunch -FullValidation
#>
[CmdletBinding()]
param(
    [string] $NuGetZip = '',
    [switch] $NoLaunch,
    [switch] $FullValidation
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $root
try {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw 'The .NET 10 SDK is required. Install it and rerun this script.'
    }
    $version = (& dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $version.StartsWith('10.')) {
        throw "A .NET 10 SDK is required; found '$version'."
    }
    Write-Host "Visual Reports | .NET SDK $version" -ForegroundColor Cyan

    # A failed copy with MSB3026 / "There is not enough space on the disk" is a
    # storage failure, not a compiler diagnostic. Check free space before restoring.
    if ($root -match '^[A-Za-z]:') {
        $disk = Get-PSDrive -Name $root.Substring(0, 1) -ErrorAction SilentlyContinue
        if ($null -ne $disk -and $null -ne $disk.Free) {
            $freeGb = [Math]::Round($disk.Free / 1GB, 2)
            $requiredGb = if ($FullValidation) { 6.0 } else { 2.0 }
            Write-Host "Build volume free space: $freeGb GB (minimum preflight: $requiredGb GB)"
            if ($disk.Free -lt ($requiredGb * 1GB)) {
                throw "Insufficient disk space ($freeGb GB free). Run .\windows\Clear-Build-Outputs.ps1 to review safe cleanup, then add -Delete to remove generated bin/obj directories. No application source is deleted."
            }
        }
    }

    $extra = @()
    if ($NuGetZip) {
        $zip = (Resolve-Path -LiteralPath $NuGetZip).Path
        $unpack = Join-Path $root '.visualreports-local-nuget'
        if (-not (Test-Path $unpack)) { New-Item -ItemType Directory $unpack | Out-Null }
        Write-Host "Extracting offline packages from $zip..."
        Expand-Archive -LiteralPath $zip -DestinationPath $unpack -Force
        $package = Get-ChildItem -LiteralPath $unpack -Filter 'avalonia.12.1.2.nupkg' -File -Recurse | Select-Object -First 1
        if ($null -eq $package) { throw 'Offline ZIP does not include avalonia.12.1.2.nupkg.' }
        $extra = @('--source', $package.Directory.FullName)
    }
    Write-Host 'Restoring Avalonia and project dependencies...'
    & dotnet restore 'VisualReports.Desktop.slnx' @extra -p:NuGetAudit=false
    if ($LASTEXITCODE -ne 0) { throw 'Avalonia restore failed.' }

    Write-Host 'Compiling designer and model tests in Release...'
    & dotnet build 'VisualReports.Desktop.slnx' -c Release --no-restore --warnaserror
    if ($LASTEXITCODE -ne 0) { throw 'Desktop solution build failed.' }

    Write-Host 'Running designer-model regressions...'
    & dotnet 'tests/VisualReports.Designer.Tests/bin/Release/net10.0/VisualReports.Designer.Tests.dll'
    & dotnet 'tests/VisualReports.Appearance.Tests/bin/Release/net10.0/VisualReports.Appearance.Tests.dll'
    if ($LASTEXITCODE -ne 0) { throw 'Designer-model regressions failed.' }

    if ($FullValidation) {
        Write-Host 'Full validation: building all headless tutorial projects and engine regressions...'
        & dotnet restore 'VisualReports.slnx' @extra -p:NuGetAudit=false
        if ($LASTEXITCODE -ne 0) { throw 'Headless restore failed.' }
        & dotnet build 'VisualReports.slnx' -c Release --no-restore --warnaserror
        if ($LASTEXITCODE -ne 0) { throw 'Headless build failed.' }
    }
    else {
        Write-Host 'Building engine self-tests without copying native assets into sixteen PDF tutorial outputs...'
        & dotnet restore 'tests/VisualReports.SelfTests/VisualReports.SelfTests.csproj' @extra -p:NuGetAudit=false
        if ($LASTEXITCODE -ne 0) { throw 'Engine test restore failed.' }
        & dotnet build 'tests/VisualReports.SelfTests/VisualReports.SelfTests.csproj' -c Release --no-restore --warnaserror
        if ($LASTEXITCODE -ne 0) { throw 'Engine self-tests build failed.' }
    }
    & dotnet 'tests/VisualReports.SelfTests/bin/Release/net10.0/VisualReports.SelfTests.dll'
    if ($LASTEXITCODE -ne 0) { throw 'Engine regressions failed.' }

    Write-Host 'Running native-print page planning and rasterization regressions...'
    & dotnet 'tests/VisualReports.Printing.Tests/bin/Release/net10.0/VisualReports.Printing.Tests.dll'
    if ($LASTEXITCODE -ne 0) { throw 'Printer regression tests failed.' }

    Write-Host 'Running optional Skia text/PDF regressions...'
    & dotnet 'tests/VisualReports.Skia.Tests/bin/Release/net10.0/VisualReports.Skia.Tests.dll'
    if ($LASTEXITCODE -ne 0) { throw 'Skia typography tests failed.' }

    if ($FullValidation) {
        Write-Host 'Exporting seven runnable gallery samples (definitions and direct PDFs)...'
        $gallery = Join-Path $root 'artifacts\gallery'
        & dotnet 'samples/VisualReports.GalleryExport/bin/Release/net10.0/VisualReports.GalleryExport.dll' $gallery
        if ($LASTEXITCODE -ne 0) { throw 'Gallery execution/export failed.' }
    
        Write-Host 'Running sixteen independent PDF developer source examples...'
        $examples = @('GettingStarted','CustomerDirectory','Invoice','EmployeePictures',
                      'MailingLabels','ExpandableMemo','ConditionalReporting','CustomField','Charting',
                      'UnicodeTypography','FontSelection','ForegroundColors','ChartCatalog',
                      'MultiSeriesCharts','ClippedPicture','StandardFontProof')
        $exampleOutput = Join-Path $root 'artifacts\examples'
        New-Item -ItemType Directory -Path $exampleOutput -Force | Out-Null
        foreach ($example in $examples) {
            $assembly = "samples/$example/bin/Release/net10.0/VisualReports.Example.$example.dll"
            $output = Join-Path $exampleOutput "$example.pdf"
            & dotnet $assembly $output
            if ($LASTEXITCODE -ne 0) { throw "Example '$example' execution failed." }
            if (-not (Test-Path -LiteralPath $output) -or (Get-Item -LiteralPath $output).Length -lt 900) {
                throw "Example '$example' did not create a usable PDF."
            }
        }
        Write-Host 'PASS: full Desktop/headless builds, tests, gallery and all developer examples.' -ForegroundColor Green
    }
    else {
        Write-Host 'PASS: Desktop build and all four regression suites; skipped optional PDF tutorial exports.' -ForegroundColor Green
        Write-Host 'To run interactive report samples without writing PDFs, use .\windows\Run-Sample-Dashboard.ps1' -ForegroundColor Cyan
        Write-Host 'To compile every command-line PDF tutorial, rerun with -FullValidation after checking disk space.'
    }
    if (-not $NoLaunch) {
        Write-Host 'Launching Visual Reports Designer. Close its window to return to PowerShell.' -ForegroundColor Cyan
        & dotnet run --project 'src/VisualReports.Designer.Avalonia/VisualReports.Designer.Avalonia.csproj' -c Release --no-build --no-restore
        if ($LASTEXITCODE -ne 0) { throw 'Visual Reports Designer exited with an error.' }
    }
}
finally { Pop-Location }
