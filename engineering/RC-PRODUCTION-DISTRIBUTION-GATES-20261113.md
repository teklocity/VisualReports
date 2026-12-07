# TEKlocity Visual Reports v1.0 — Private RC installer / production-distribution qualification

**Date:** 2026-11-13  
**Baseline:** `VisualReports-v1-RC-Source-20261113.zip` (private, November 13 RC production-hardening source)  
**Disposition:** **PRIVATE RC; NOT production-approved; NOT publication-approved.**

## 1. Mandatory solution-wide impact / product-journey assessment

**Journey:** a developer authors `.vr.json` in Avalonia Designer → Save/Reload → host calls `SetValue` and `PrintSection` → Engine composes reports → Preview / Skia / native PDF / direct Windows GDI print → Windows driver/spooler → cancellation/error handling → storage/cleanup → installed Designer and Sample Dashboard → upgrade/uninstall → developer/API docs, license/NOTICE and OSS publication.

| Subsystem | Installer/distribution risk and required preservation | This increment |
|---|---|---|
| Core schema / Engine / API | Installer must ship exactly the tested application binaries; avoid changing execution semantics, `PrintSection`, persistence format or page limits. | **No C# / `.csproj` / report-format changes**. |
| Designer / Preview / Print / PDF / charts | Both app publishes need matching self-contained win-x64 dependencies. Never collide their native libraries. Prior owner acceptance is candidate-specific. | Separate publish directories retained. No printing UI, GDI, Skia, Preview or Designer changes. |
| Installed file lifecycle | Stable upgrade identity, per-user install, launch shortcuts, clean uninstall and preserve user data/preferences. Avoid false PASS from an old setup EXE. | Retain `AppId`, output name, isolated directories; remove stale setup before compilation; record setup SHA-256. |
| Security, provenance and licensing | Third-party binaries/assets and their licenses can be redistributed only after legal clearance. `NuGetAudit=false` is not a vulnerability scan. Installer and uninstaller remain unsigned. | Ship existing Apache LICENSE, preliminary NOTICE, existing Northwind provenance notices and NuGet inventory with private package. Publication still blocked. |
| Windows toolchain | Previously searched Inno 6 only, despite owner's Inno 7.1.1 prerequisite. Windows DLL/driver/installer proof is distinct from Linux build/test results. | Search Inno 7 and 6 install locations; no claim of Windows native verification. |
| QA/docs/OSS | Preserve all prior source, 12 release gates and owner acceptances; prepare focused install/repair/uninstall plan without repeating accepted large paper tests. | This plan and updated installer README; cumulative manifests; private-only distribution. |

**Cause:** The installer build command could miss an installed Inno Setup 7 compiler and pass along an existing installer artifact indistinguishable from a newly built one. The installed application lacked the product's existing LICENSE/NOTICE references.  
**Options:** force Inno 6 (reject: user already has Inno 7); untested Windows binaries from Linux (reject); narrow installer-only correction (selected).  
**Chosen change:** discover Inno 7/6; remove prior generated setup; stage current self-contained publishes; compile; record SHA-256; include current license/provenance references.  
**Unchanged:** GDI printing, 5,000+ physical-print API contract, PDF virtual-printer safeguard, Engine, Designer, page stores, report definitions, user preferences, and no `.vrd` / COM-OCX import requirement.

## 2. Source and qualification evidence

- `.NET SDK 10.0.402` on Linux x64, .NET 10.0.13 runtime; both Desktop/Headless Release `--no-restore --warnaserror` builds **PASS with zero warnings/errors**, re-executed on this source baseline. The container's unrelated `PLATFORM=linux/amd64` environment was unset for .slnx builds.
- Executed the four unchanged source-baseline regression assemblies: **Engine 115/115, Designer 118/118, Skia 24/24, Printing 33/33: total 290/290 PASS**. See `engineering/evidence/2026-11-13-distribution-gate/` logs.
- **No .NET production source files changed in this increment**. No Windows desktop, printer, Inno installer build, upgrade/uninstall, driver, signing or native security test was performed here.
- Inno Setup **7.1.1 x64** supplied binary SHA-256: `8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0`, matching the public Scoop distribution hash for official jrsoftware 7.1.1 release. This is a file-integrity comparison, **not** a Windows Authenticode verification or installation qualification.
- Offline package inventory lists Avalonia 12.1.2, SkiaSharp 3.119.4, HarfBuzzSharp 8.3.1.3 and dependencies. Inventory and local absence of obvious source secrets do **not** establish vulnerability or licensing clearance. Connected NuGet advisory scan and human asset-rights review remain open.
- The 9 legacy Northwind employee portrait PNGs remain embedded as samples. Their public redistribution rights and exact employee/image mapping **remain unverified**, a substantial public-release blocker.
- Historical main-source and published-docs DocFX result was **PASS** on the preceding production-hardening RC, with 1,836 local links; not newly rerun for this installer-only increment.

## 3. Minimal Windows installer acceptance — only on safe disposable test installation

> **Do NOT run the new setup over a previously accepted install unless that installation is expendable.** The installer deliberately retains the same `AppId` for upgrades. Prefer a Windows test VM or a disposable Windows user/environment. This stage is not another 5,000-page print test.

1. In Windows PowerShell **at the extracted `VisualReports` source root**, confirm .NET 10 SDK with `dotnet --version` and install Inno Setup 7.1.1 (or supported 6.x). `ISCC.exe` is looked up automatically in normal install directories; the **compiler does not need to be added to PATH**. Do not execute the uploaded Inno installer unless you trust its origin and have verified its publisher/signature locally.
2. Run exactly: ` .\windows\Build-Windows-Setup.cmd ` (remove surrounding spaces; the command itself starts with `.`). It **publishes** Designer and Dashboard, compiles the private EXE, and creates `artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe.sha256.txt`. A prior EXE is removed first. **PASS requires the `BUILD PASS` message, newly created EXE and checksum file**. If this step fails, STOP and preserve the visible error; do not install an older EXE.
3. In PowerShell, verify hash again: `Get-FileHash .\artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe -Algorithm SHA256`. Record value and confirm it agrees with the SHA-256 displayed in the companion text file.
4. On the disposable Windows test instance, run the **private** setup. Confirm current-user install, Designer and Sample Dashboard Start Menu shortcuts, and that both launch **without .NET SDK installed on target** (when testing on an SDK-free machine). Verify installer adds `LICENSE`, `NOTICE`, and `Legal`/Northwind provenance files below its chosen install directory. App must not copy a full `northwind.json` dataset.
5. In installed Designer, create a disposable report, Save As to Documents, reopen and Save; the report must **not** be written inside the installation directory. In installed Dashboard, open the Northwind Sales Overview sample, Preview and save a short PDF, confirming readable contents. This is **installed-binary smoke**, not a redo of the earlier print-volume tests.
6. Close apps and rerun the **same** setup for repair/reinstall, verify both still launch and the saved user report is intact. (A genuine *version upgrade* is a separate test that requires two versioned installers; same-version reinstall is **not** a verified upgrade.)
7. Uninstall from Windows Settings. Verify app files/Start Menu shortcuts are removed and user report and `%LOCALAPPDATA%\TEKlocity\VisualReports\` preferences survive. Optional desktop shortcut is removed when selected. Do not delete saved user reports as a test cleanup step.
8. Record each result **PASS / FAIL / NOT TESTED**, test Windows version, Inno compiler version, installer hash, and significant error text in your release record. A failed installer/build step blocks production distribution; a passed short smoke does not close driver-load, high-DPI, accessibility or licensing gates.

**Evidence capture:** `artifacts\installer\output\VisualReports-Private-Setup-win-x64.exe`, companion `.sha256.txt`, user-recorded installer/repair/uninstall observations; no additional unverified PowerShell harness is required.

## 4. Production gate disposition (12 original gates preserved)

| Gate / obligation | Current grounded status | Evidence still required |
|---|---|---|
| VR-001 pagination | Automated PASS, large report Preview/PDF owner-reported PASS earlier | Final installed-candidate boundary fidelity |
| VR-002 historical text/graphics | Automated PASS | Approved native output differences |
| VR-003 persistence | Existing local atomic/conflict regressions, prior owner general acceptance | Detailed Windows locked/network/cancel scenarios as scoped |
| VR-004 Windows GUI | Owner earlier qualification PASS, Designer Delete Section latest RC owner-confirmed working | Installer-installed UX, current GUI/DPI/a11y specifics |
| VR-005 Designer | Current model tests PASS; Delete Section visible/working | Undo/Redo, Save/Reload detail if not individually confirmed; scale/responsiveness |
| VR-006 DPI/layout | Implemented, prior tests | Windows 100/125/150% scaling |
| VR-007 typography | Regressions PASS | Supported scripts/fonts and redistribution review |
| VR-008 PDF/export | Existing regressions, owner accepted large PDF export | Installed short PDF smoke and exceptional destinations |
| VR-009 accessibility | Design implementation | Narrator, focus, keyboard and contrast |
| VR-010 resource lifecycle | Prior owner observed temp-file cleanup, regressions PASS | Sustained Windows handle/memory soak |
| VR-011 direct/physical/virtual printing | Owner-reported direct physical print & PDF safeguard PASS **on preceding candidate**; latest printing logic 33/33 automated PASS | Native Windows verification of latest direct PDF streaming policy, controlled high-volume physical-driver spooling (no 5,000 paper sheets) |
| VR-012 historical/docs/OSS | Historical chart scope and DocFX previously passed; Apache-2.0 chosen | Third-party portrait/font/data rights, final NOTICE, connected vulnerability scan, publication decision |
| **Separate distribution gates** | Installer script hardened only; static audit done | New native setup compile, clean install, repair, uninstall, signature/publisher decision, release notes and owner approval |

**Formal release disposition: NO-GO for public production / OSS publication.** Do not interpret this report, a working unsigned installer, or any user-reported earlier printing result as final authorization. Production/internal distribution and public GitHub publication are separate owner-controlled approvals.
