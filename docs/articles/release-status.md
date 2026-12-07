# Release status and support boundaries

**Visual Reports 1.0.0 — Release Candidate, private production build qualified; release closure in progress.** SDK target **1.0.0**; version promotion qualification in progress. Eight historical private 1.1.0-preview.2 packages remain frozen. Neither is approved for public distribution. The December 1, 2026 production build and reported installation review are preserved. Version alignment is authorized for private candidate construction, not public distribution.

| Area | Evidence and boundary |
|---|---|
| Desktop and headless | .NET 10; Windows and Linux builds qualified in prior engineering. Windows x64 installer built and reviewed. |
| WinForms | Native Windows-only .NET 10 control and form, independent package consumer, PDF lifecycle and print preflight passed. |
| Avalonia | Desktop source and independent package consumers exercised on Linux/X11 and Windows; embedded viewer requires explicit ownership and disposal. |
| Printing | Native Windows only; small physical jobs and virtual-printer cancellation tested in prior qualification. No blanket claim for every driver; high-volume physical stress deferred. |
| Fonts and rendering | Direct PDF Standard-14 fonts; Skia installed-font path has platform and licensing limitations; complex-script shaping/fallback not fully qualified. Preview pixels are not a PDF proof. |
| Large reports | 1,000/5,000-page disk-backed scenarios qualified; page cache bounds are not total-process memory bounds. |
| macOS, browser/WASM, mobile | Not release-qualified; WebAssembly is outside 1.0.0 scope. |
| Compatibility | JSON format v1; previous binary `.vrd` import and COM/OCX compatibility not included. No permanent ABI/schema guarantee yet. |

Prior engineering records: 354/354 automated checks, eight private packages, December 1 native gallery and naming corrections, current-at-build dependency audit. These are recorded results for identified baselines, not a new run or a guarantee of security today. Outstanding: complete SDK API documentation and clean-checkout qualification, SDK accessibility (keyboard/Narrator/DPI/contrast/dialog focus), full installation lifecycle and user-file preservation, first enterprise reference integration, rights and attribution review, publisher/signing and final SDK candidate qualification, explicit owner approval. No high-volume physical-printer rerun unless the relevant runtime changes. See [Release scope](modern-v1-release-scope.md) and [Support and troubleshooting](troubleshooting.md).

The next source-based installer build includes supplemental vendor-provided notices not present in the December 1 installer recipe. The installed December 1 build remains the qualified private runtime baseline. This attribution-only installer change is not a new qualified installer; final runtime-pack notices and legal approval remain open.
