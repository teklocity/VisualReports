<#
.SYNOPSIS
    Automated evidence collection for Visual Reports production qualification on Windows.
.DESCRIPTION
    Runs targeted Release builds and four executable regression suites without rebuilding
    sixteen standalone PDF tutorials. Optionally runs native GUI smoke checks. Every
    command has its own log; the script writes a JSON gate register and a human acceptance
    checklist. It does NOT send jobs to a printer or mark physical printing accepted.
.EXAMPLE
    .\windows\Run-Release-Qualification.ps1
.EXAMPLE
    .\windows\Run-Release-Qualification.ps1 -IncludeGui -ExpectedRenderScale 1.25
#>
[CmdletBinding()]
param(
    [switch] $IncludeGui,
    [ValidateRange(0.5, 4.0)] [double] $ExpectedRenderScale,
    [ValidateRange(1, 100)] [int] $MinFreeGB = 4
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Push-Location $root
try {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $evidence = Join-Path $root "artifacts\qa\release-qualification-$stamp"
    New-Item -Path $evidence -ItemType Directory -Force | Out-Null
    $gates = New-Object System.Collections.Generic.List[object]
    $failed = $false
    $dotnet = (Get-Command dotnet -ErrorAction Stop).Source
    $sdk = (& $dotnet --version).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $sdk.StartsWith('10.')) { throw "Expected .NET 10; found '$sdk'." }
    $drive = Get-PSDrive -Name ([System.IO.Path]::GetPathRoot($root).Substring(0,1)) -ErrorAction SilentlyContinue
    if ($drive -and $drive.Free -lt ($MinFreeGB * 1GB)) {
        throw "Only $([Math]::Round($drive.Free/1GB,2)) GB available. " +
            'Use .\windows\Clear-Build-Outputs.ps1 to review generated-file cleanup before rebuilding.'
    }
    # Only source files are authoritative; generated build/QA folders are excluded.
    $reportSource = @('src','samples','tests','windows','docs','engineering')
    $sourceFiles = @(
        foreach ($folder in $reportSource) {
            Get-ChildItem -LiteralPath $folder -File -Recurse -ErrorAction Stop |
                Where-Object { $_.FullName -notmatch '[\\/](bin|obj|_site|artifacts)[\\/]' -and
                    $_.FullName -notmatch '[\\/]docs[\\/]api[\\/]' }
        }
    ) | Sort-Object -Property FullName
    $sourceFileCount = @($sourceFiles).Count
    $manifest = @($sourceFiles | ForEach-Object {
        $relative = $_.FullName.Substring($root.Length + 1).Replace('\','/')
        $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $relative"
    })
    $manifestPath = Join-Path $evidence 'source-sha256-manifest.txt'
    $manifest | Set-Content -LiteralPath $manifestPath -Encoding UTF8
    $manifestText = [string]::Join("`n", [string[]]$manifest)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $hashBytes = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($manifestText))
        $sourceManifestSha256 = [BitConverter]::ToString($hashBytes).Replace('-','').ToLowerInvariant()
    }
    finally { $sha.Dispose() }
    function Invoke-Gate([string]$name, [string]$file, [string[]]$arguments) {
        $safe = $name -replace '[^A-Za-z0-9]+','-'
        $log = Join-Path $evidence "$safe.log"
        Write-Host "Running $name ..." -ForegroundColor Cyan
        $started = Get-Date
        & $file @arguments *> $log
        $exitCode = $LASTEXITCODE
        $elapsed = [Math]::Round(((Get-Date) - $started).TotalSeconds, 1)
        $ok = ($exitCode -eq 0)
        $gates.Add([pscustomobject]@{ name=$name; status=$(if($ok){'PASS'}else{'FAIL'});
            exitCode=$exitCode; durationSeconds=$elapsed; log=([IO.Path]::GetFileName($log)) })
        if (-not $ok) {
            Get-Content -LiteralPath $log -Tail 18 | ForEach-Object { Write-Host $_ -ForegroundColor Red }
            throw "$name failed (exit $exitCode), see $log"
        }
        Write-Host "PASS $name ($elapsed s)" -ForegroundColor Green
    }
    try {
        Invoke-Gate 'Desktop-restore' $dotnet @('restore','VisualReports.Desktop.slnx','-p:NuGetAudit=false')
        Invoke-Gate 'Desktop-build' $dotnet @('build','VisualReports.Desktop.slnx','-c','Release','--no-restore','--warnaserror')
        foreach ($project in @('VisualReports.SelfTests','VisualReports.Skia.Tests','VisualReports.Printing.Tests')) {
            $path = "tests/$project/$project.csproj"
            Invoke-Gate "$project-restore" $dotnet @('restore',$path,'-p:NuGetAudit=false')
            Invoke-Gate "$project-build" $dotnet @('build',$path,'-c','Release','--no-restore','--warnaserror')
        }
        foreach ($project in @('VisualReports.SelfTests','VisualReports.Designer.Tests',
                                'VisualReports.Appearance.Tests','VisualReports.Skia.Tests','VisualReports.Printing.Tests')) {
            $assembly = "tests/$project/bin/Release/net10.0/$project.dll"
            if (-not (Test-Path -LiteralPath $assembly)) { throw "Missing expected test binary: $assembly" }
            $previous = $env:VR_PRINT_PARITY_EVIDENCE_DIR
            try {
                if ($project -eq 'VisualReports.Printing.Tests') {
                    $env:VR_PRINT_PARITY_EVIDENCE_DIR = (Join-Path $evidence 'printer-preview-parity')
                }
                Invoke-Gate "$project-regression" $dotnet @($assembly)
            }
            finally { $env:VR_PRINT_PARITY_EVIDENCE_DIR = $previous }
        }
        if ($IncludeGui) {
            if (-not [Environment]::OSVersion.Platform.ToString().StartsWith('Win')) {
                throw 'Native GUI acceptance must be run on Windows.'
            }
            $args = @('-NoProfile','-ExecutionPolicy','Bypass','-File',
                (Join-Path $root 'windows\Run-Windows-Ux-Smoke.ps1'))
            if ($PSBoundParameters.ContainsKey('ExpectedRenderScale')) {
                $args += @('-ExpectedRenderScale',
                    $ExpectedRenderScale.ToString([Globalization.CultureInfo]::InvariantCulture))
            }
            Invoke-Gate 'Windows-UI-smoke' 'powershell.exe' $args
        }
    }
    catch { $failed = $true; Write-Warning $_.Exception.Message }
    finally {
        $report = [ordered]@{
            product='Visual Reports'; generated=(Get-Date).ToString('o');
            sdk=$sdk; computer=$env:COMPUTERNAME; os=[Environment]::OSVersion.VersionString;
            sourceFileCount=$sourceFileCount;
            sourceManifestSha256=$sourceManifestSha256;
            automatedGates=@($gates.ToArray());
            overallAutomatedStatus=$(if($failed){'FAIL'}else{'PASS'});
            manualReleaseGates=[ordered]@{
                'Installed physical printers discovered'='PENDING';
                'Real printer: all pages, range, copies, cancellation'='PENDING';
                'Real printer vs Preview and PDF visual parity'='PENDING';
                'Windows locked/network save/export failure'='PENDING';
                'Windows 100/125/150% DPI and Narrator'='PENDING';
                'Windows resource/handle soak'='PENDING';
                'Original product functional parity'='PENDING';
                'Third-party licensing, IP and publication approval'='PENDING'
            }; releaseApproved=$false
        }
        $report | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $evidence 'release-gates.json') -Encoding UTF8
        @'
# Visual Reports — Windows release acceptance (human evidence)

Automated tests are **not** proof of physical printing or Windows UX quality.
Attach screenshots, printer model/driver, operating system, and test date.

- [ ] Real physical printer appears in Preview's printer selector and stays selected in Windows Print dialog.
- [ ] Print entire Northwind sales overview (chart, table, colors, rules); compare with Preview and saved PDF.
- [ ] Print employee portraits; confirm actual photos and crop/scale are acceptable.
- [ ] Print multi-page invoice: all pages, page 2 only, selected range, 2 copies, duplex (if supported).
- [ ] Cancel a job; no extra pages or locked preview; verify spooler state.
- [ ] Test missing/disconnected printer and mismatched paper/orientation; graceful error, no wrong-paper print.
- [ ] Check output with Windows scaling at 100%, 125%, 150%, and second monitor (if available).
- [ ] Check keyboard Tab/Space, scrollbar clipping, drag/drop, high contrast, and Narrator.
- [ ] Locked/read-only/network path: Save, Save As, PDF export preserve original files after failure.
- [ ] Long-run large report resources (memory, GDI, handles, CPU); attach measurements.
- [ ] Verify original legacy functionality and charts against signed functional parity inventory.
- [ ] Licensing, image provenance, distribution, documentation, API compatibility, release approval.

**Status:** OPEN. No public release authorization implied.
'@ | Set-Content -LiteralPath (Join-Path $evidence 'windows-acceptance.md') -Encoding UTF8
        Write-Host "Evidence: $evidence" -ForegroundColor Yellow
    }
    if ($failed) { exit 1 }
    Write-Host 'Automated qualification PASS; ALL manual release gates remain PENDING.' -ForegroundColor Green
}
finally { Pop-Location }
