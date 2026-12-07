# Private print worker preflight qualification (candidate)

This is not a spooler-abort or physical-print test. It exercises the real printer dialog, device context and first active preflight page read, then requests cancellation before StartDoc. Only synthetic reports; no production source/package changes, no printer configuration changes. Required queue: **Microsoft Print to PDF**. If unavailable, stop; do not choose a physical or alternate queue. If any unexpected save/output dialog appears, cancel it and return the logs. Never save a printed PDF or submit to hardware for this test.

Extract the outer ZIP in File Explorer to a new short directory, e.g. `C:\work\source\repos\VR7-Print`. Do not extract into VisualReports. In PowerShell, run:

```powershell
cd C:\work\source\repos\VR7-Print
Test-Path .\Run-Print-Preflight.ps1
Test-Path .\ConsumerAvalonia\AvaloniaLifecycle.csproj
Test-Path .\ConsumerWinForms\WinFormsLifecycle.csproj
@(Get-ChildItem .\PrivateFeed\*.nupkg).Count
.\Run-Print-Preflight.ps1
```

Expected preflight True, True, True, 8. Both builds occur first. Two applications run in succession (Avalonia then WinForms). Each has four printer dialogs. Read the prompt before each dialog.

- Dialog 1: click **Cancel**. Do not click Print.
- Dialogs 2, 3, 4: choose **Microsoft Print to PDF**, **All pages**, **one copy**; then Print. The harness cancels the worker at the first page read. Do not manually close the preview or cancel the active worker. No Save As dialog is expected. If one appears, cancel it and report the observation. If the virtual queue is not present or selection is unclear, cancel the print dialog and stop.

Return the generated `V7-Print-Preflight-Results-*.zip` even if the test fails. If an application hangs, close any open dialog using Cancel, then close the host if possible. Return available results folder as a ZIP if the script cannot finalize. No recompile of Visual Reports source, signing, or public release. This kit is a candidate: Avalonia source compiled directly against exact reference assemblies in Linux, the shared test fixture and unsupported OS guard ran successfully, but full locked Avalonia project restore timed out and neither native GUI harness nor this PowerShell script has been executed on Windows. WinForms candidate compilation requires native WindowsDesktop reference pack. No native print PASS claimed.
