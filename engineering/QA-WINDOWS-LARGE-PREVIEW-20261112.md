# Visual Reports v1.0 — Native Windows large-Preview acceptance

**Date:** November 12, 2026  
**Scope:** VR-005/VR-010 — stress-test *real GUI* random-access Preview backed by `HybridPageStore`.  
**Status:** Linux compile, headless source tests, and Xvfb GUI smoke passed; native Windows owner acceptance **PENDING**. No new core/printing/installer changes.

## Why this fixture exists

The November 11 streaming/hybrid candidate exercises 1,500 pages into a streaming sink
and 4,000 pages in `HybridPageStore` through engine regressions. The Dashboard did not
expose a large sample, so opening the ordinary Northwind cards could not qualify
the desktop Preview under large page counts. This follow-up adds two **Dashboard-only**
synthetic samples, not new product features or a different cache implementation.

## Windows testing: 1000 then 5000

1. Extract the cumulative ZIP in a **fresh** development folder. Keep your earlier
   working installation unchanged. From the extracted `VisualReports` root run
   `./windows/Run-Sample-Dashboard.ps1` (this builds the sample as needed).
2. In the Dashboard, scroll to **Large Preview qualification — 1,000 pages**.
   Click **Run report**. The footer should show `PREVIEW OPEN: 1,000 pages`,
   `disk-backed: True`, and a nonzero temporary storage footprint.
3. In the resulting **Print Preview**: verify **Page 1 of 1000** and
   `PAGE-ID: LP-1000-00001`. Press **Ctrl+End** and verify
   `PAGE-ID: LP-1000-01000` and Page 1000 of 1000. Press **Ctrl+Home** to
   return to page 1, and **Ctrl+Page Down/Up** to exercise adjacent navigation.
   Repeat first-last-first several times. Avoid printing all 1000 pages.
4. While Preview is open, check Windows Task Manager > Details for the
   `VisualReports.Example.PrintPreview` process (or its corresponding `dotnet` host).
   Note its memory, commit and handle counts before/after navigation. Press
   **Win+R**, enter `%TEMP%`, and look for `VisualReports-*.pages`.
   Some temporary files may be locked or inaccessible by design (`FileShare.None`).
5. **Close Preview**. The Dashboard footer should report
   `temporary page file removed — PASS`. Confirm the large temporary file
   disappeared from `%TEMP%` and check the process remains responsive.
6. Repeat using **Large Preview qualification — 5,000 pages**. Verify first and
   last page IDs (`LP-5000-00001` and `LP-5000-05000`), disk-backed storage,
   and cleanup. Compare memory and handles to the 1000-page test; they should
   not grow linearly with the fivefold increase in page count. Some GC/heap
   variation is expected; log actual numbers rather than assuming a fixed MB cap.
7. Run the 5,000-page fixture a second time. Successful repeatability and
   complete temp cleanup are required. Do **not** attempt to print all 5,000
   pages just to test Preview.

**What constitutes a PASS:** exact page counts and IDs; responsive first/last/adjacent
navigation; disk-backed evidence; no exceptions, freezes, missing pages or runaway
RAM/handle growth; temporary store removed after each normal close. The code
caps its decoded-page LRU at 32 pages / approximately 64 MiB, but that is **not**
a cap on the entire Avalonia process. The test should record observed process
measurements and Windows version/DPI.

**Not covered:** disk-full recovery, forced process termination, encrypted spill,
image-heavy 5000-page workloads, printer spool cancellation, and PDF generation
from all 5000 pages. These need separate targeted qualification where required.

## Verification completed locally

- .NET SDK 10.0.402 full Desktop Release solution: **PASS, 0 warnings/errors**.
- Four existing regression suites: Engine **115/115**, Designer **117/117**,
  Skia **24/24**, Printing **25/25** — **281/281**.
- Headless, fixture-specific test: 1,000 pages and 5,000 pages; disk-backed indexed
  replay of first/middle/last/out-of-order pages; memory-cache bounds;
  temporary-file cleanup: **PASS**.
- Actual Avalonia GUI on Linux/Xvfb: opens 1,000- and 5,000-page Preview windows;
  navigates first/middle/last; verifies cleanup on close: **PASS**.
- Existing Dashboard GUI smoke: 13 cards; Northwind/overview/picture/chart cases;
  no automatic PDF export: **PASS**.
- **Native Windows GUI, memory and handle behavior: NOT YET VERIFIED.**

**Source architecture:** Same `ReportExecution` + `HybridPageStore` +
`ReportPreviewWindow` as real samples. The new sample is purely synthetic and
does not change the engine page-storage, printing, renderer, Installer or public API.

## November 12 owner follow-up — Preview/PDF PASS; Microsoft Print to PDF large-spool FAIL

The owner confirmed that the 1,000-page and 5,000-page previews and **Save PDF** exports worked on Windows. A separate Print command to Microsoft Print to PDF for the large qualification report created a zero-byte locked PDF with an active background job; closing Preview left the page-store file pending release. This is **VR-011 OPEN**, not a Preview/PDF export failure. A targeted corrective source candidate is documented at `engineering/QA-WINDOWS-PDF-SPOOLING-20261112.md` and adds a pre-spool safeguard and accurate deferred-cleanup status. Retest with that procedure; do not attempt to print all 5,000 pages through Microsoft Print to PDF.
