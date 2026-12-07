# Visual Reports V7 — consolidated private production-configuration build
November 27, 2026. **Not a public release.**

This kit preserves the exact eight already qualified `1.1.0-preview.2` packages and builds the Windows x64 Designer/Sample Dashboard setup from the new cumulative source. It does not replace the original v1.0 source/installation, change SDK package versions, install, sign, publish, or modify Archy. No sample enhancements are included.

## Operator action (one invocation)

1. Extract the **outer** ZIP in Windows File Explorer to a new short folder such as `C:\work\VR7`. Leave `Source.zip` intact. Do not extract over your existing VisualReports repository.
2. Open PowerShell in that folder and run:

```powershell
Test-Path .\Run-Private-Production-Build.ps1
Test-Path .\Source.zip
@(Get-ChildItem .\PrivateFeed\*.nupkg).Count
.\Run-Private-Production-Build.ps1
```

Expected preflight: True, True, 8. Native Windows .NET 10, Inno Setup 7.x/6.3+, network access to official NuGet security/package services and normal Windows Print Management cmdlets are prerequisites. No Python installation is needed for the new collection procedure. Do not change printer settings. The script automatically extracts a separate Work folder, verifies source and package identities, audits the current shipping graphs, builds the private self-contained Windows setup and captures actual staged payload inventory. It then builds focused binary-only native test hosts against the exact previously verified packages, sharing one cache; no package recreation, WinForms PDF repeat, or repeated signature checks of previously authenticated bytes.

## Printer interaction (only after the setup is built)

Both framework preflight hosts prompt four times. For **each host**, first dialog **Cancel**, next three select **Microsoft Print to PDF**, All pages, one copy. Never select a physical or alternate queue. Cancel any unexpected Save As prompt during these eight preflight dialogs. The harness cancels before StartDoc. If the queue is unavailable, cancel and stop; don't change its configuration. The script requires Microsoft PDF driver, PORTPROMPT: and no pre-existing jobs.

The subsequent direct two-page synthetic test intentionally opens a virtual spool job and requests cancellation synchronously after first EndPage. This is a different test. If Windows requests an output filename for this test, use only the temporary path printed by the script. No physical printing. A temporary/partial output may exist; never use a production filename. The script observes the uniquely named job no longer in the queue; it does not claim to inspect AbortDoc's native return. If the test blocks or encounters a printer/paper mismatch, stop safely and return results; no changes to printer defaults. No high-volume physical printer stress.

Return the single `V7-Production-Build-Results-*.zip` even on failure. If interruption prevents compression, ZIP the result directory with File Explorer. The actual Setup EXE remains on your machine; its path and SHA-256 are in the results (no need to upload the full installer unless specifically requested). A build PASS can coexist with a native test failure; both statuses are recorded.

## Remaining manual/owner gates, not asserted by the script

- Manual host commands are recorded in `manual-host-commands.txt` if built. Use the exact package-only hosts to confirm the **previously unqualified** Windows SDK DPI (100/125/150% as applicable), keyboard focus and shortcut scoping, Narrator names/status and high-contrast/theme-independent page content. Avalonia native Save PDF dialog: cancel then save to a disposable path; check focus returns to host. WinForms PDF dialog and lifecycle already accepted and should not be repeated. Use Windows settings manually only if desired; record actual scale and restore previous settings. No queue/no-printer scenario on a disposable VM only; do not remove or disable your existing queues.
- Do not automatically install this new setup over the accepted v1.0 installation. Installed payload, repair/uninstall and personal-document preservation need focused acceptance on a disposable Windows test environment, following installer/README.md in extracted source. Capture actual installer hash.
- Final native runtime redistribution/legal/branding and code-signing/publisher decisions, formal stable SDK version promotion and historical preview.1 binary comparison remain separate. A production-configured private build is not a release-approved public artifact. Explicit owner authorization remains mandatory. No sample application enhancements until the baseline is frozen.

The PowerShell wrapper has been statically reviewed, not executed on native Windows. The new direct probe compiled with .NET 10 and passed its Linux unsupported-platform guard only. No actual Windows installer has been built or native printing executed in the sandbox. If a step fails, return evidence rather than trying to fix the package locks, switch printer, or manually change source.
