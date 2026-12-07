# Visual Reports — Windows large virtual-printer spooling qualification

**Date:** November 12, 2026 (America/Chicago)  
**Status:** Corrective source candidate; native Windows requalification **OPEN**.  
**Release gate:** VR-011 printing / VR-010 resource ownership and cancellation. **P0** until retested.

## Reproduction evidence and what was actually accepted

The product owner reports that the Windows Sample Dashboard's **1,000-page** and **5,000-page** synthetic qualification reports both opened, navigated in Preview and exported successfully using **Save PDF**. Those observations support large-report Preview/navigation and native PDF export, but do not prove every resource/handle soak case or VR-011 printing.

During a subsequent print attempt from large Preview, the owner selected **Microsoft Print to PDF**, supplied a Windows filename, and observed a **0-byte, locked PDF output** with an apparently active background job. The Dashboard footer showed: `CLOSED 5,000-page qualification: temporary page file still present (check active printing).` The owner described the report as 500 pages in prose; the supplied screenshot identifies the **5,000-page** fixture. Both 500 and 5,000 pages exceed the new virtual-printer workload threshold.

**Do not mark the Windows PDF printer job as PASS.** A zero-byte file is incomplete. An active printer worker legitimately keeps the hybrid page store open; the prior Dashboard footer reported that intermediate state as though it were a final outcome.

## Source-level cause and risk

- `ReportPreviewWindow.PrintAsync` spools on `Task.Run`, retaining the Preview-owned `HybridPageStore` while print processing is active to prevent use-after-dispose.
- The Windows GDI print service renders **each page as a 300-DPI bitmap**. A Letter page is approximately 2550×3300×4 = 33.7 MB of raw pixels before driver/spool overhead. 500 pages represent roughly 16.8 GB of raw raster content across the print loop; 5,000 pages roughly 168 GB. This is **cumulative raster work**, not one simultaneously allocated buffer, and actual spool file size is driver-dependent.
- A Microsoft Print to PDF job is not equivalent to Visual Reports' direct vector PDF export. `StartDoc` / `EndDoc` / driver processing can block even when the Avalonia UI stays responsive. The exact blocked native call was **not** observed; this is a workload-consistent diagnosis, not a claimed stack trace.
- `WindowsPrintJob.Print` previously validated the entire disk-backed page range before the first spool operation without checking cancellation inside that preflight loop.
- The Dashboard only inspected `File.Exists` at Preview close; it did not update when the worker subsequently released the page store.

## Controlled correction in this candidate

1. **Pre-spool protection:** Microsoft Print to PDF jobs containing **more than 100 printed pages including copies** are rejected at Print Settings confirmation with an actionable message directing the user to Preview's **Save PDF**. A shorter selected page range is supported. The same guard also runs in `WindowsPrinterService.CreateForPrinter` and the older native-dialog job path, before starting the spool job. Physical printer queues are not capped by this virtual-printer policy.
2. **Cancellable preflight:** The print path checks cancellation on every page during page geometry/glyph preflight and no longer creates a second full array of page references/geometries. It preserves fail-before-StartDoc validation for the selected pages.
3. **Accurate cleanup status:** Preview raises `OwnedPageStoreReleased` when its worker has actually released the hybrid store; the Dashboard reports `cleanup pending` after closing during an active print job and updates to `temporary page file removed — PASS` only once the file is gone. A lingering file after release is reported explicitly.
4. **No changes to** report composition, `SetValue`/`PrintSection`, hybrid page serialization, raster resolution for normal print jobs, direct native PDF export, physical printing, or Windows installer.

**Policy scope:** This first protective limit identifies the standard queue name `Microsoft Print to PDF`. Renamed or third-party PDF queues and blocking native driver calls still require Windows qualification. The 100-page limit is a conservative safeguard, not a driver-published capacity or performance guarantee.

## Local source verification

- .NET SDK **10.0.402** on Linux.
- Printing code + full printer regressions: **28/28 PASS**, including three new workload-policy cases, changed preflight path build, and existing Skia/raster/PDF parity checks.
- Engine: **115/115 PASS**; Designer Model: **117/117 PASS**; Skia: **24/24 PASS**. Total four suites: **284/284 PASS**.
- Preview/Avalonia project Release build: **PASS**, 0 warnings / 0 errors.
- Modified Dashboard source files compiled in a separate temporary dependency-equivalent source compilation probe: **PASS**, 0 warnings / 0 errors. The separate full Sample Dashboard executable restore could not be completed in this isolated environment; do **not** claim a complete fresh Windows or full Desktop solution build.
- Native Windows printing/spooler cancellation, final PDF file creation and driver interop: **NOT TESTED** in Linux.

## Windows acceptance (single focused cycle; no new harness)

Use a clean extraction of the cumulative source; do not replace the previously working installed release candidate. Build and launch the normal Sample Dashboard with the established script. Before testing, clear the *earlier failed print queue job* through Windows **Printers & scanners > Microsoft Print to PDF > Open print queue > Cancel**. Keep unrelated jobs safe. Do not force-delete a locked PDF.

- In **5,000-page** Preview select **Print… > Microsoft Print to PDF > All pages > Print**. It must **refuse before the Windows filename prompt**, displaying the Save PDF guidance; no new 0-byte PDF or long-running spool job should appear.
- Use **Save PDF…** on the same Preview to export the entire 5,000-page report. It must complete with correct first/last page identifiers.
- From the same 5,000-page Preview, choose Microsoft Print to PDF and **Current page only** (or a small page range). A valid PDF must be saved and open correctly. Cancel Print Settings once as an additional control.
- Close Preview with **no active print**: the Dashboard footer must report **temporary page file removed — PASS** and no `VisualReports-*.pages` temporary file should remain. If a small spool is still active, footer may show cleanup pending first, then PASS once the worker has exited.
- Recheck physical printer and direct-app printing only as appropriate after acceptance; a prior successful physical print does not prove the latest large-preview cancellation path.

**Release disposition:** This is a source-level mitigation and improved diagnostic lifecycle; it is **not yet a demonstrated Windows fix** to the original stalled driver job. Do not approve VR-011 / large-driver cancellation until native evidence is recorded.
