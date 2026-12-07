<#
.SYNOPSIS
    Run isolated real Visual Reports Designer GUI diagnostics on a Windows desktop.
.DESCRIPTION
    Compile first with windows/Build-And-Run.ps1 -NoLaunch. This script launches
    twenty-one separate Avalonia desktop processes, captures each result and its exit
    code, then stops failed/hung sessions. It does NOT certify Narrator, 100/125/150%
    display scaling, manual mouse interaction or a physical printer. Keep those
    checks as independent CTO sign-offs. The Standard-14 glyph-width check
    produces a TSV with actual substitute-font differences on this Windows machine.
.EXAMPLE
    .\windows\Run-Windows-Ux-Smoke.ps1
.EXAMPLE
    # After manually setting 125% Windows scaling, reject a run reporting any other scale.
    .\windows\Run-Windows-Ux-Smoke.ps1 -ExpectedRenderScale 1.25 -DpiOnly
#>
[CmdletBinding()]
param(
    [ValidateRange(15, 240)] [int] $TimeoutSeconds = 75,
    [ValidateSet('Debug', 'Release')] [string] $Configuration = 'Release',
    [ValidateRange(0.5, 4.0)] [double] $ExpectedRenderScale,
    [switch] $DpiOnly
)
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -and $PSVersionTable.PSEdition -eq 'Core') {
    throw 'This acceptance runner requires a native Windows desktop session.'
}
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$app = Join-Path $root "src\VisualReports.Designer.Avalonia\bin\$Configuration\net10.0\VisualReports.Designer.Avalonia.dll"
$folder = Join-Path $root ("artifacts\qa\windows-ui-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$results = @()
# Establish the NATIVE Windows display DPI independently of Avalonia before
# running the GUI process. An Avalonia screen list containing only '1' is not
# proof the user's intended Windows monitor is at 100% or 150%.
$nativeDisplays = @()
if ($PSBoundParameters.ContainsKey('ExpectedRenderScale')) {
    try {
        $nativeDisplays = @(& (Join-Path $PSScriptRoot 'Get-Windows-Monitor-Dpi.ps1'))
        $nativeDisplays | ConvertTo-Json -Depth 4 | Set-Content -Path (Join-Path $folder 'windows-native-monitor-dpi.json') -Encoding UTF8
    }
    catch {
        'Native Windows DPI preflight failed: ' + $_.Exception.Message |
            Set-Content -Path (Join-Path $folder 'windows-native-dpi-error.txt') -Encoding UTF8
        throw "DPI qualification INCONCLUSIVE: Windows DPI preflight could not read active monitors. Details: $folder"
    }
    $nativeSummary = ($nativeDisplays | ForEach-Object {
        "$($_.Monitor)=$($_.EffectiveScale) ($($_.EffectiveDpiX) DPI)"
    }) -join '; '
    Write-Host "Windows native monitor DPI: $nativeSummary"
    $matchingNativeDisplays = @($nativeDisplays | Where-Object {
        [Math]::Abs($_.EffectiveScale - $ExpectedRenderScale) -le 0.05
    })
    if ($matchingNativeDisplays.Count -eq 0) {
        throw "DPI qualification INCONCLUSIVE: Windows itself does not expose a $ExpectedRenderScale-scale monitor in this session. Native monitors: $nativeSummary. Select the correct monitor in Settings > System > Display and check Scale, then sign out/in if Windows requests it. No GUI smoke tests were rerun. Evidence: $folder"
    }
}

# Only require a compiled Designer after the independent Windows monitor
# preflight succeeds, so checking available scale never requires a rebuild.
if (-not (Test-Path -LiteralPath $app)) {
    throw "Designer application not built at '$app'. Run .\windows\Build-And-Run.ps1 -NoLaunch first."
}
$dotnet = (Get-Command dotnet -ErrorAction Stop).Source
$checks = [ordered]@{
    'Designer' = 'VR_DESIGNER_SMOKE_OUTPUT'
    'Fields scrolling' = 'VR_FIELDS_OVERFLOW_DEMO_OUTPUT'
    'Large canvas' = 'VR_LARGE_DOCUMENT_SMOKE_OUTPUT'
    'Keyboard outline' = 'VR_OUTLINE_KEYBOARD_SMOKE_OUTPUT'
    'Delete Section' = 'VR_DELETE_SECTION_SMOKE_OUTPUT'
    'Delete Fields' = 'VR_DELETE_FIELD_SMOKE_OUTPUT'
    'Keyboard command policy' = 'VR_KEYBOARD_COMMAND_POLICY_SMOKE_OUTPUT'
    'Undo and Delete keyboard accelerators' = 'VR_UNDO_DELETE_ACCELERATOR_SMOKE_OUTPUT'
    'Delete after switching sample reports' = 'VR_SAMPLE_SWITCH_DELETE_SMOKE_OUTPUT'
    'Property grid' = 'VR_IDE_PROPERTY_GRID_SMOKE_OUTPUT'
    'Font dialog/proof' = 'VR_FONT_DIALOG_SMOKE_OUTPUT'
    'Preview lifecycle' = 'VR_PREVIEW_LIFECYCLE_SMOKE_OUTPUT'
    'Designer modeless sample Preview' = 'VR_PREVIEW_MODELESS_SMOKE_OUTPUT'
    'Preview toolbar accessibility' = 'VR_PREVIEW_TOOLBAR_SMOKE_OUTPUT'
    'Preview keyboard and UIA page number' = 'VR_PREVIEW_KEYBOARD_SMOKE_OUTPUT'
    'Standard font baselines' = 'VR_PDF_BASELINE_SMOKE_OUTPUT'
    'PDF substitute glyph widths' = 'VR_PDF_WIDTH_SMOKE_OUTPUT'
    'Selection redraw' = 'VR_SELECTION_REDRAW_SMOKE_OUTPUT'
    'Incremental field edits' = 'VR_FIELD_EDIT_SMOKE_OUTPUT'
    'Chart label baselines' = 'VR_CHART_BASELINE_SMOKE_OUTPUT'
    'Line and shape properties' = 'VR_STROKE_PROPERTIES_SMOKE_OUTPUT'
}
if ($DpiOnly) {
    if (-not $PSBoundParameters.ContainsKey('ExpectedRenderScale')) {
        throw 'DPI-only qualification requires -ExpectedRenderScale (for example 1.25).'
    }
    # Reuse one existing GUI test for each DPI setting; all other GUI tests
    # remain available through the ordinary full qualification command.
    $checks = [ordered]@{
        'Preview keyboard and UIA page number' = 'VR_PREVIEW_KEYBOARD_SMOKE_OUTPUT'
    }
}
foreach ($name in $checks.Keys) {
    $variable = $checks[$name]
    $safeName = ($name -replace '[^A-Za-z0-9]+','-').ToLowerInvariant()
    $resultFile = Join-Path $folder "$safeName.txt"
    $stdoutFile = Join-Path $folder "$safeName.stdout.log"
    $stderrFile = Join-Path $folder "$safeName.stderr.log"
    $env:VR_AUTO_EXIT_AFTER_SMOKE = '1'
    # Select the requested display for the DPI diagnostic; do not assume
    # Avalonia's default owned Preview will open on the display Windows Settings
    # currently shows. The application records the actual owning screen after show.
    if ($variable -eq 'VR_PREVIEW_KEYBOARD_SMOKE_OUTPUT' -and
        $PSBoundParameters.ContainsKey('ExpectedRenderScale')) {
        $env:VR_DPI_TARGET_RENDER_SCALE = $ExpectedRenderScale.ToString([Globalization.CultureInfo]::InvariantCulture)
    }
    [System.Environment]::SetEnvironmentVariable($variable, $resultFile, 'Process')
    $process = $null
    try {
        # Supply an explicitly quoted path; project/workspace directories can contain spaces.
        $process = Start-Process -FilePath $dotnet -ArgumentList ('"' + $app + '"') -NoNewWindow -PassThru `
            -RedirectStandardOutput $stdoutFile -RedirectStandardError $stderrFile
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
            Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
            throw "$name exceeded the ${TimeoutSeconds}-second GUI timeout."
        }
        $process.Refresh()
        $content = if (Test-Path -LiteralPath $resultFile) { Get-Content -LiteralPath $resultFile -Raw } else { '' }
        # Windows PowerShell 5.1 sometimes reports an empty ExitCode even after
        # WaitForExit. Treat a missing code as unknown, not as a test failure:
        # the diagnostic must still have written an explicit PASS result.
        $exitCode = $process.ExitCode
        if (($null -ne $exitCode -and $exitCode -ne 0) -or $content -notmatch '^PASS:') {
            $exitLabel = if ($null -eq $exitCode) { 'unavailable' } else { [string]$exitCode }
            throw "$name failed (exit code $exitLabel). Result: $content; stderr: $(Get-Content -LiteralPath $stderrFile -Raw)"
        }
        # A manual 100/125/150% Windows DPI pass must prove the actual Avalonia
        # scaling, not merely trust the Windows Settings selection. The Preview
        # keyboard diagnostic reports RenderScaling from its live TopLevel.
        if ($variable -eq 'VR_PREVIEW_KEYBOARD_SMOKE_OUTPUT' -and
            $PSBoundParameters.ContainsKey('ExpectedRenderScale')) {
            if ($content -match 'render scale ([0-9]+(?:\.[0-9]+)?)') {
                $observed = [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture)
            }
            else { throw 'Preview keyboard diagnostic did not record the actual render scale.' }
            # The GUI diagnostic also reports which monitor actually owns Preview.
            # Do not mark a per-monitor rendering defect as PASS, and do not treat
            # the Windows Settings value for one monitor as proof of another one.
            $screenScale = $null
            if ($content -match 'screen scale ([0-9]+(?:\.[0-9]+)?)') {
                $screenScale = [double]::Parse($Matches[1], [Globalization.CultureInfo]::InvariantCulture)
            }
            $processArch = if ($content -match 'process (x64|x86)') { $Matches[1] } else { 'unavailable' }
            $availableScales = if ($content -match 'available monitor scales ([0-9.,]+)') {
                $Matches[1].TrimEnd('.')
            } else { 'unavailable' }
            $dpiAwareness = if ($content -match 'process DPI awareness ([a-z-]+)') { $Matches[1] } else { 'unavailable' }
            $win32Dpi = if ($content -match 'native Preview window DPI ([0-9]+)') { $Matches[1] } else { 'unavailable' }
            $expectedText = $ExpectedRenderScale.ToString([Globalization.CultureInfo]::InvariantCulture)
            $observedText = $observed.ToString([Globalization.CultureInfo]::InvariantCulture)
            $screenText = if ($null -eq $screenScale) { 'unavailable' } else {
                $screenScale.ToString([Globalization.CultureInfo]::InvariantCulture)
            }
            $dpiRecord = @(
                "Expected render scale: $expectedText",
                "Preview window render scale: $observedText",
                "Preview monitor scale: $screenText",
                "Application process architecture: $processArch",
                "Application Win32 process DPI awareness: $dpiAwareness",
                "Native Preview window DPI: $win32Dpi",
                "Native Windows display DPI: $nativeSummary",
                "Available Avalonia monitor scales: $availableScales",
                "Recorded by: $name",
                "Diagnostic result: $($content.Trim())"
            )
            $dpiRecord | Set-Content -Path (Join-Path $folder 'dpi-scale-evidence.txt') -Encoding UTF8
            if ($null -eq $screenScale) {
                throw 'DPI qualification INCONCLUSIVE: the GUI test did not report the Preview monitor scale. See dpi-scale-evidence.txt.'
            }
            if ([Math]::Abs($screenScale - $ExpectedRenderScale) -gt 0.05) {
                throw "DPI qualification FAIL: Native Windows exposes a $expectedText-scale monitor, but Avalonia reports Preview monitor $screenText and monitor scales $availableScales. This requires process DPI-awareness/window-placement investigation; do not treat it as a user configuration error. Evidence: $folder"
            }
            if ([Math]::Abs($observed - $screenScale) -gt 0.05) {
                throw "DPI qualification FAIL: Preview's Avalonia RenderScaling is $observedText on a $screenText-scale monitor (process $processArch). This may be an application/runtime DPI issue; do not approve DPI acceptance. Evidence: $folder"
            }
            Write-Host "PASS: Preview render scale $observedText matches its monitor scale $screenText (process $processArch)" -ForegroundColor Green
        }
        Write-Host "PASS: $name" -ForegroundColor Green
        $results += "PASS: $name - $($content.Trim())"
    }
    finally {
        [System.Environment]::SetEnvironmentVariable($variable, $null, 'Process')
        [System.Environment]::SetEnvironmentVariable('VR_DPI_TARGET_RENDER_SCALE', $null, 'Process')
        if ($null -ne $process) { $process.Dispose() }
    }
}
if (-not $DpiOnly) {
# Two separate process launches are necessary to test restart persistence.
# A test-only, guarded preference override keeps real operator settings intact.
$env:VR_WORKSPACE_PREFS_TEST_PATH = Join-Path $folder 'workspace-test-preferences.json'
foreach ($phase in @('seed', 'reload')) {
    $env:VR_WORKSPACE_PANES_PHASE = $phase
    $resultFile = Join-Path $folder "workspace-panes-$phase.txt"
    $stdoutFile = Join-Path $folder "workspace-panes-$phase.stdout.log"
    $stderrFile = Join-Path $folder "workspace-panes-$phase.stderr.log"
    $env:VR_WORKSPACE_PANES_SMOKE_OUTPUT = $resultFile
    $process = $null
    try {
        $process = Start-Process -FilePath $dotnet -ArgumentList ('"' + $app + '"') -NoNewWindow -PassThru `
            -RedirectStandardOutput $stdoutFile -RedirectStandardError $stderrFile
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
            Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
            throw "Workspace $phase exceeded ${TimeoutSeconds}-second timeout."
        }
        $process.Refresh()
        $content = if (Test-Path -LiteralPath $resultFile) { Get-Content -LiteralPath $resultFile -Raw } else { '' }
        $exitCode = $process.ExitCode
        if (($null -ne $exitCode -and $exitCode -ne 0) -or $content -notmatch '^PASS:') {
            $exitLabel = if ($null -eq $exitCode) { 'unavailable' } else { [string]$exitCode }
            throw "Workspace $phase failed (exit code $exitLabel). Result: $content; " +
                "stderr: $(Get-Content -LiteralPath $stderrFile -Raw)"
        }
        $results += "PASS: Workspace $phase - $($content.Trim())"
        Write-Host "PASS: Workspace $phase" -ForegroundColor Green
    }
    finally { if ($null -ne $process) { $process.Dispose() } }
}
foreach ($key in @('VR_WORKSPACE_PANES_PHASE', 'VR_WORKSPACE_PANES_SMOKE_OUTPUT', 'VR_WORKSPACE_PREFS_TEST_PATH')) {
    [System.Environment]::SetEnvironmentVariable($key, $null, 'Process')
}
} # End full GUI workspace-persistence checks.
Remove-Item Env:\VR_AUTO_EXIT_AFTER_SMOKE -ErrorAction SilentlyContinue
$results | Set-Content -Path (Join-Path $folder 'summary.txt') -Encoding utf8
if ($DpiOnly) {
    Write-Host "DPI-only automated qualification passed at expected scale $ExpectedRenderScale. Evidence: $folder" -ForegroundColor Green
} else {
    Write-Host "All $($checks.Count) isolated Windows GUI diagnostics passed. Evidence: $folder" -ForegroundColor Green
}
Write-Warning 'Manual UI scaling, Narrator, mouse/drop and printer acceptance remain separate.'
