# Large-report output: streaming and hybrid page storage

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

Visual Reports keeps the original **developer-directed** execution contract. The host supplies field values and calls `PrintSection` / `PrintNewPage`; the engine composes individual immutable, output-neutral pages. **The storage/output strategy is now independent of report composition.** This is a private engineering candidate pending native Windows qualification.

## 1. Direct host printing without full-report retention

The host selects a printer queue and creates a `WindowsPrinterService.StreamingWindowsPrintJob` sink. A `ReportExecution` configured with that sink calls `WritePage` **synchronously** as each page completes. `CompleteStreaming` delivers the final page, then `job.Complete()` ends the GDI print job. The reporting engine does not maintain the `_completed` list for this execution mode. The default direct-print sample now uses this path.

```csharp
using var job = WindowsPrinterService.CreateStreamingForPrinter(printerName, "Host report");
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(), job);
// Business logic (SetValue / PrintSection) remains entirely with the host.
execution.PrintSection("Detail");
var deliveredPages = execution.CompleteStreaming();
job.Complete();
```

**Safety constraint for Microsoft Print to PDF:** The built-in Microsoft driver
accepts raster pages through GDI. Direct forward-only jobs to its known queue
name **or driver identity** now require the caller to declare `maximumPages`
(1–100) up front; otherwise the call fails before `CreateDC`. The declared
maximum is enforced again before each page is submitted. Existing short
virtual-printer jobs remain possible with an explicit bound, for example:

```csharp
using var pdfQueueJob = WindowsPrinterService.CreateStreamingForPrinter(
    "Microsoft Print to PDF", "Short report", maximumPages: 12);
// Compose at most 12 pages and then CompleteStreaming/Complete.
```

There is no Visual Reports page ceiling for ordinary **physical** printers
when `maximumPages` is omitted. Sending more than 5,000 pages directly to a
physical printer remains supported by the API but still needs large-job native
Windows qualification; do not print thousands of test sheets unnecessarily.
The 100-page mitigation is an application policy for this particular virtual
driver, not a universal Windows/PDF or printer page-count specification.

The printer sink validates page geometry/glyph support, rasterizes **one** 300-DPI page, then calls Windows GDI `StartPage`, `StretchDIBits`, and `EndPage`; it can immediately release that page's raster buffer. It opens one `StartDoc` and closes one `EndDoc`; it is not a PDF or Preview intermediary. A slow driver naturally backpressures the application's execution rather than letting a producer queue grow. The sink must be disposed on success/failure; on failure/cancellation after `StartDoc`, it attempts `AbortDoc`.

This forward-only mode sends **one copy of all pages**. It cannot anticipate the final page count or rewind for page ranges/collated copies. Choose the replayable hybrid store for those scenarios. A failure after some pages have physically printed cannot retrieve that paper. The current engine still composes the active **section** into a temporary draw-operation list; unusually large single expandable sections can therefore have a larger peak than ordinary page-by-page sections. Do not claim unconditional constant process memory for arbitrary report content.

## 2. Hybrid memory/disk store for Preview and replay

`HybridPageStore` receives the *same* completed pages. It retains small reports in memory, then atomically spills to an indexed, versioned temporary file when either the approximate page-memory budget (**64 MiB**) or the in-memory page count (**128**) would be exceeded. Subsequent pages go directly to disk; random access reads back one page at a time through a **32-page, 64 MiB capped LRU**. Each drawing operation is serialized in an output-neutral binary representation, preserving text rotation, vectors, colors, clip coordinates and picture bytes. The default temporary-file quota is **8 GiB** and can be configured; exceeding it causes a clear failure instead of unlimited disk consumption.

The Sample Dashboard now composes into this store and transfers ownership to the Preview window. `AsComposedReport()` exposes an `IReadOnlyList` backed by indexed reads, so the existing Preview/PDF/Windows print paths can request individual pages without eagerly materializing every page. A report containing installed-font text is identified while pages are written, avoiding a full-document font-discovery pass at Preview initialization. The owner disposes the store when Preview closes; when printing is active, cleanup is deferred until the printer task exits. Temporary files use `DeleteOnClose`, with explicit cleanup on normal disposal.

The 16-entry / 16-million-pixel decoded image cache remains a **separate** Preview raster resource budget. For a large unique-image report, page-file size may be high because encoded pictures are currently stored with each page; the file quota and temporary-space availability are operational limits. This is an ephemeral cache, **not** a durable archived report or restart-resume database.

## 3. PDF and other outputs

The standard PDF writer still preflights the entire page sequence before touching the destination (by reopening pages as needed), but now defers page/image encoding by **page/operation indices rather than capturing the page objects**. This is essential to preserving bounded report-page retention with a disk-backed input. The Skia PDF renderer similarly iterates page-by-page. For non-local storage providers, the Preview PDF export stages content in a temporary file instead of a potentially enormous `MemoryStream`. Local file exports retain the existing atomic-write safeguards.

## 4. Engineering evidence and acceptance boundaries

The source regression suite exercises **1,500 streamed pages**, **4,000 indexed disk-backed pages** with random access and LRU eviction, all drawing operation types including embedded image bytes, exact PDF equivalence after disk replay, **1,200-page non-seekable PDF export**, count-triggered spill, quota rejection, sink failures and disposal/cleanup. These are automated checks, not a native Windows spooler acceptance.

Before v1.0 signoff on the new execution path, run a native Windows bounded short-print test to Microsoft Print to PDF **but never submit a 5,000-page raster job to it**. Qualify large-job submission and cancellation on a selected physical printer (ideally a monitored, paused/test queue with no paper waste), verify report output and job cancellation, and execute a 1,000–5,000-page Preview navigation/resource soak. Watch memory, handle counts, disk usage and cleanup on normal close and error paths. The user-confirmed direct-print and physical-print success on the **prior** release candidate does not qualify this changed code without retesting.
