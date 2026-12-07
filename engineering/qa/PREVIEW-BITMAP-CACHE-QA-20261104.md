# Visual Reports — VR-010 bounded preview-picture cache QA

**Engineering date:** November 4, 2026. **Source status:** Linux-verified candidate; native Windows and release authorization OPEN.

## Implemented

- Page rendering accepts an optional report-owned `PreviewBitmapCache`. The per-page ownership path remains supported for callers that do not pass a cache.
- Cache key combines picture media type and SHA-256 of encoded content, preventing accidental reuse across unlike bytes.
- The preview retains at most **16 bitmap entries** and **16,000,000 decoded pixels**. Over-budget images remain page-owned and dispose on frame replacement; any cached image survives page disposal and is released on window close.
- The same decoded bitmap is reused for duplicate images on the current page and across page transitions. A failed transition does not destroy the previous frame.
- Exception during first-page construction disposes any retained pictures. The composed-report, source JSON, pagination and PDF writers were not changed.

## Local checks executed

- .NET SDK 10.0.402. Both Desktop and Headless solutions built in **Debug and Release**, zero warnings/errors, using verified restored offline NuGet metadata after a fresh restore timed out.
- Actual engine **71/71**, designer-model **106/106**, Skia **18/18** in each configuration: **195/195 distinct regression cases**.
- Existing Linux Avalonia GUI diagnostics: 11 scenarios passed individually. The combined runner progressed through eight scenarios but was interrupted by its execution-time limit; the last three scenarios were rerun separately and exited successfully. Do **not** count this as a clean uninterrupted combined suite run.
- Modified picture-lifecycle GUI diagnostic: 12 pages, 3 picture placements per page, **240 page navigations**, **one decode of recurring picture content**, cross-page cache hits, resource cleanup, page-failure rollback. Additional 21 distinct valid images verify the 16-entry bound and transient ownership.
- All **15 portable PDF examples** independently executed and parsed with PyMuPDF; optional installed-font Unicode example not rerun in this increment.
- Local DocFX link/API-project preflight PASS. **Full DocFX site build NOT RUN** (tool unavailable offline). Native Windows UI, DPI, hardware printer, GPU memory soak **NOT RUN**.

## Safety and acceptance limits

The cache only bounds retained **decoded picture pixels**, not total process memory. Some decoded images beyond the cache size reside in active frames, and the underlying platform may allocate additional GPU/system copies. Native Windows 100/125/150% scaling, UI Automation/Narrator and long-running memory/handle stability remain pending.
