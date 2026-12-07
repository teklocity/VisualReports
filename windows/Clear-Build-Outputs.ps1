<#
.SYNOPSIS
    Show or remove ONLY generated bin/obj folders in the Visual Reports source tree.
.DESCRIPTION
    The default mode is a dry run. -Delete explicitly removes bin/obj under project
    folders in src, samples and tests; it does not delete source, report definitions,
    the NuGet cache, installed SDKs or artifacts outside those generated folders.
.EXAMPLE
    .\windows\Clear-Build-Outputs.ps1
.EXAMPLE
    .\windows\Clear-Build-Outputs.ps1 -Delete
#>
[CmdletBinding()]
param([switch]$Delete)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectRoots = @('src','samples','tests')
$directories = @(
    foreach ($projectRoot in $projectRoots) {
        $container = Join-Path $root $projectRoot
        if (-not (Test-Path -LiteralPath $container)) { continue }
        foreach ($project in (Get-ChildItem -LiteralPath $container -Filter '*.csproj' -Recurse -File)) {
            $projectDirectory = Split-Path -Parent $project.FullName
            foreach ($folder in @('bin','obj')) {
                $target = Join-Path $projectDirectory $folder
                if (Test-Path -LiteralPath $target -PathType Container) {
                    # Prevent any unexpected path outside the working source tree.
                    $resolved = (Resolve-Path -LiteralPath $target).Path
                    if (-not $resolved.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
                        throw "Unsafe cleanup path: $resolved"
                    }
                    $resolved
                }
            }
        }
    }
)
$directories = @($directories | Sort-Object -Unique)
$totalBytes = [long]0
foreach ($directory in $directories) {
    $files = Get-ChildItem -LiteralPath $directory -Recurse -File -ErrorAction SilentlyContinue
    $bytes = ($files | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $bytes) { $bytes = 0 }
    $totalBytes += [long]$bytes
    Write-Host ("{0:N1} MB  {1}" -f ($bytes / 1MB), $directory)
}
Write-Host ("Found {0} generated build directories totaling approximately {1:N1} MB." -f $directories.Count, ($totalBytes / 1MB))
if (-not $Delete) {
    Write-Host 'DRY RUN ONLY. To remove these build outputs, run .\windows\Clear-Build-Outputs.ps1 -Delete' -ForegroundColor Yellow
    return
}
foreach ($directory in $directories) {
    Remove-Item -LiteralPath $directory -Recurse -Force
}
Write-Host 'Generated bin/obj folders removed. Source, report definitions, and NuGet cache were preserved.' -ForegroundColor Green
