# Visual Reports — Print Preview Window Responsiveness Correction

Date: 2026-11-06. Candidate: Windows print-dialog freeze mitigation. Owner: TEKlocity LLC CTO.

## User report and source-confirmed behavior

User opened Northwind Sales Overview from the working Sample Dashboard in a Windows VM. The Preview printer list showed only the PDF printer, consistent with VM configuration. Clicking Print appeared to freeze the interface.

The source confirms `ReportPreviewWindow.PrintAsync` called `WindowsPrinterService.ShowDialog`, which synchronously invokes `comdlg32!PrintDlgW` on the Avalonia UI thread. A native common dialog can block that dispatcher while Windows/its print driver is initializing, or be inaccessible behind the owner. **The precise Windows VM-specific cause is unconfirmed without a Windows UI trace; a hidden dialog or driver issue is a hypothesis, not a verified root cause.** The Sample Dashboard actually opens its Preview with `Show(this)`, not `ShowDialog(this)`, so the failure must not be attributed categorically to nested modals.

## Corrective engineering change

- Replaced the **Preview entry path** through synchronous native `PrintDlgW` with `PrintSetupWindow`, an Avalonia-owned modal settings window. Driver initialization and GDI printing now take place in a background task while Preview continues pumping its UI dispatcher.
- Settings include explicit selected installed queue, all/current/custom inclusive page ranges, and copy count 1–99. GDI replays immutable composed pages for collated copies without rerunning report callbacks.
- `CreateForPrinter` opens a DC specifically for the selected queue via `CreateDCW("WINSPOOL", ...)` after validating its installed configuration; existing geometry, cancellation, rendering and disposal paths remain in place.
- Windows printer paper/orientation/duplex preferences are inherited from the queue. Direct preferences editing remains a **P0 acceptance gap** versus the old native dialog. This is an explicit temporary limitation, not a waived requirement.
- The previously public native `ShowDialog` method remains in the Windows assembly for source compatibility but is no longer used by Preview.

## Local verification

- Source base: `VisualReports-Windows-Test-Build-GUI-Smoke-Fix-20261106.zip` (701 source entries).
- Linux `.NET SDK 10.0.402`: `VisualReports.Desktop.slnx` Release `Any CPU` build **PASS**, 0 warnings, 0 errors.
- Printing regression harness **21/21 PASS** (includes copy validation and non-Windows guard); Designer **110/110 PASS**, Skia **19/19 PASS**.
- The new `PrintSetupWindow` compiles, but interactive native Windows UI and spooler output **NOT RUN**. A Windows-only regression cannot be called passed based on Linux.

## Required Windows acceptance steps

1. Rebuild Release Designer and Sample Dashboard using the patch/cumulative source package; no old binary reuse.
2. Open Northwind Sales Overview, click Print. An Avalonia Print settings dialog should appear immediately. Cancel and verify Preview navigates/zooms/exports normally. Repeat 3 times.
3. Verify the only installed Microsoft Print to PDF queue is selected in the VM. Try Print and inspect any Windows Save PDF prompt; if prompt is hidden or driver blocks, capture process/queue detail. Do not classify this as physical-printer acceptance.
4. Repeat opening Preview from the Designer and opening Print settings; verify no modal stacking deadlock.
5. On a host with a physical queue, test actual spool/printing, all/current/range/copies and cancellation; record printer/driver/paper settings.

**Release gate: OPEN.** This is a targeted UI responsiveness mitigation with verified builds/regression, not a certified Windows printing fix until tested on the reporter's VM and a physical device.
