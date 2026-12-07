# V7 private qualification-only increment — November 25, 2026

## Tested package-only PDF boundary
`PdfBoundary` is an independent console consumer of four exact private preview.2 packages (Engine/Pdf direct, Core/Charts transitive), with no ProjectReference, native dependencies, Designer, or Archy. The generated lock belongs only to this new project. It was restored again against a second empty local package cache using locked mode and passed 5/5 cases. It is not an integrated Avalonia/WinForms UI test. No existing binary or runtime source was changed.

From the VisualReports source root with a .NET 10 SDK, set `$feed` to the folder with the seven original `.nupkg` files and run:

```powershell
dotnet restore .\qualification\V7\PdfBoundary\PdfBoundary.csproj --locked-mode --source $feed -p:NuGetAudit=false
dotnet run --project .\qualification\V7\PdfBoundary\PdfBoundary.csproj -c Release --no-restore
```

The offline audit flag is for this four-first-party-package test only, not a security qualification. It generates and cleans its own temporary files. Expected `RESULT 5/5 PASS (PDF boundary only)`. The headless test checks a barrier inside a live PDF worker, cancellation with an existing valid local destination and with an absent destination, atomic rollback after a late invalid page, and 1,000-/5,000-page disk-backed PDF generation with bounded page-store cache and cleanup. It does not establish total process peak memory, native printing, installed-font Skia output, view ownership or GUI behavior.

## Dependency blocker / Windows action
The next dependent test is an integrated lifecycle host using actual Avalonia preview.2 binaries and platform dialog/worker path. Fresh locked restore from the supplied offline third-party feed twice exceeded sandbox execution limits. Official NuGet.org could not be resolved. Do not weaken existing locks. See `WINDOWS-DEPENDENCY-PREFLIGHT.md` for one isolated restore/evidence collection action, without running the GUI or any print job. The existing focused kit and seven binary packages are unchanged. The native WinForms eighth package remains pending.

## Milestone disposition
M03 prechange assessment completed. M04 PDF boundary portion PASS; integrated preview lifecycle host not implemented/qualified in this increment, M04 remains OPEN. M05 and later dependent milestone closure prohibited until actual integrated evidence. Independent Core 117/117, Designer Model 118/118, and package graph 7/7 reverified. No fresh Desktop/Headless solution build, Skia, Appearance, print-planning, GUI or DocFX run completed in this increment. Prior PASS records remain baseline-specific. Production/publication/Archy integration NO-GO.
