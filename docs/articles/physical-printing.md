# Direct Windows printing from executed-report Preview

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

**Status: private release candidate, not yet authorized for production or public distribution.** The product owner reported successful physical output through Preview and successful short host-direct physical output on November 13, 2026. These observations are preserved as owner-reported acceptance; final changed-source Windows validation and high-volume driver soak remain open. Physical printing is a mandatory v1.0 feature; PDF export is not a substitute for real printer output.

## Workflow — November 6, 2026 nonblocking print settings correction

1. Execute an application-controlled report and open **Print Preview**.
2. Select a Windows queue in Preview's **Printer** control and select **Print…** (or Ctrl+P).
3. An **Avalonia-owned Print settings window**, centered over Preview, lets you confirm the printer, choose **All**, **Current page**, or an inclusive **Page range**, and select **1–99 copies**. **Printer properties…** offers the selected driver's Windows paper/orientation/duplex and related preferences for this print job only; supported controls vary by driver. The driver UI runs on a dedicated Windows STA rather than the Avalonia dispatcher.
4. Select **Print** to submit the already-composed pages. The dialog closes, and Preview remains responsive while driver initialization, rasterization, and spooling run on a background worker. **Cancel printing** requests a spool abort.
5. **Cancel** in Print settings returns to Preview without contacting the printer. The completion status means submitted to the spooler, **not** physically delivered on paper.

The previous path synchronously called `PrintDlgW` on the Avalonia UI thread while Preview was open. Under some Windows configurations, the dialog could be hidden or block the UI. The Preview action now **does not call `PrintDlgW`**: it uses its own owned Avalonia dialog and explicitly opens the selected Windows queue through a GDI device context on a worker thread. The old `WindowsPrinterService.ShowDialog` public entry point remains for source compatibility, but is no longer called by Preview.

### Printer-driver preferences (new candidate; Windows acceptance pending)

The **Printer properties…** button opens the selected queue driver's native DocumentProperties UI on a separate STA thread. On OK, the driver-validated DEVMODE, including the driver's private extension, is copied and applied to the selected job via `CreateDCW`; the queue's default settings are **not modified**. Cancel preserves the previous settings (or defaults). Switching queues invalidates the old driver's mode. The top Preview queue selector follows the confirmed Print dialog selection. Supported paper, orientation, duplex, tray and other settings depend on the actual driver. A report-paper mismatch still fails before `StartDoc`; per-report margins remain part of the authored page geometry, not the printer-driver dialog. Windows per-job preference handling requires native printer tests; this code is NOT accepted as tested on a physical printer.

**Virtual printer note:** Microsoft Print to PDF may itself request a filename through Windows during spooling. Use **Save PDF…** for direct application PDF output; an available virtual PDF printer does not establish real physical-printer readiness.

## Technical design

- `PrintSetupWindow` is an owned Avalonia window using `ShowDialog<PrintSetupSelection?>(Preview)`. It does **not** nest a blocking native Win32 printer dialog inside the Avalonia dispatcher.
- `WindowsPrinterPreferencesService.ShowPreferencesAsync` opens the selected driver's `DocumentPropertiesW` on a dedicated STA thread with the Avalonia Print Settings HWND as owner. It only returns immutable, validated, queue-bound per-job driver bytes if the user accepts the dialog. Native driver dialog focus and latency still require Windows qualification.
- `WindowsPrinterService.CreateForPrinter` verifies the installed printer and opens `CreateDCW("WINSPOOL", queueName, ..., jobDEVMODE)` on a background worker, applying the returned per-job DEVMODE when provided; otherwise it uses defaults. It never redirects to another queue and owns/disposes its printer DC.
- `WindowsPrintJob.Print` uses GDI `StartDocW` / `StartPage` / `EndPage` / `EndDoc`, aborting on failure or cancellation; all drawing uses the original immutable `ComposedReport` with **no repeated `SetValue` / `PrintSection` calls**. It rasterizes pages one at a time at 300 DPI and loops composed pages for collated copies, preserving bounded per-page memory.
- Geometry is checked against driver paper size and orientation before starting a job. Printer hard margins are device-dependent. Exact text spacing and Unicode font support across Preview/PDF/printer remain under qualification.
- Windows-only; on Linux and macOS, `Save PDF…` remains available while Print is disabled.

## Windows acceptance checklist (VR-PRN-P0)

- [ ] In the Sample Dashboard's **Northwind Sales Overview**, select **Print…**. Confirm the owned print settings opens visibly over Preview; its Cancel button works; Preview does not freeze and remains usable afterward.
- [ ] Open Preview from the **Designer** (where Preview itself is modeless) and repeat, verifying that the single Avalonia-owned Print Settings dialog keeps correct focus and ownership.
- [ ] With only a virtual printer installed in a VM, confirm **Print settings** opens and Cancel returns without submitting. Verify `Save PDF…` works separately. Record that this does not qualify a physical printer.
- [ ] On a host with a real physical printer, select it explicitly and print a Northwind Sales Overview page; compare charts, headers, images, colors and pagination with Preview and PDF.
- [ ] Print all, current page, inclusive page range, and 2 collated copies. Verify printer name, exact page count, and no unintended re-execution of report callbacks.
- [ ] Open **Printer properties…**; verify native driver UI appears in front, does not freeze Preview, returns per-job paper/orientation/duplex selections when supported, and does not modify global queue defaults. Verify switching to a second installed queue invalidates the prior DEVMODE. This implementation is not Windows-tested yet.
- [ ] Test offline and disconnected queues, cancellation, driver delays and failure, with the Preview UI remaining responsive and no DC/handle leaks. A third-party printer driver may block spooling even while Preview stays responsive; cancellation can be best effort.
- [ ] Repeat on Windows at 100%, 125%, 150% scale; verify keyboard traversal and assistive technology, including on small screens.

See `engineering/QA-PRINT-PREVIEW-NONBLOCKING-20261106.md` for the focused diagnosis and verification boundary.

## Host-initiated streaming without Preview (November 13 private RC hardening)

`samples/DirectWindowsPrint` uses `CreateStreamingForPrinter` and sends each
page as the host executes `SetValue` / `PrintSection`; it does not call `Finish()`
or allocate a complete in-memory `ComposedReport`. The Preview print path remains
replayable for ranges/copies/driver preferences. The owner reported that a small
direct physical job succeeded on November 13, but the newer safety correction
must receive its own native Windows qualification before production signoff.

**Microsoft Print to PDF virtual driver:** forward-only raster streaming must
specify `maximumPages` between 1 and 100. Calling `CreateStreamingForPrinter`
without this bound for the named queue, or a renamed queue with the same installed
driver identity, fails **before opening a printer device context**. Each page
is checked against the bound before rasterization or `StartPage`, and an overrun
aborts the GDI job rather than claiming a valid PDF. The demo supplies a
100-page ceiling only when the queue name is `Microsoft Print to PDF` (renamed
virtual queues still fail safely unless the caller opts in with a bound). For
large digital output use native **Save PDF**, not the Windows raster PDF queue.

**Physical driver:** an omitted `maximumPages` means there is **no application-
imposed total-page limit**. Hosts can stream over 5,000 pages, subject to actual
printer/driver/spooler capabilities and native Windows acceptance. If a host
*chooses* to supply a positive `maximumPages`, the sink enforces that application
contract on any destination. The printing sink cannot guarantee paper delivery
or recall already physically printed sheets on error/cancellation. See
[large-report output](large-report-output.md) for retention and failure tradeoffs.
