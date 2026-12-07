# Direct printing from a host program — Windows

This example demonstrates the original Visual Reports model: **the host application**
composes a report from supplied values/`PrintSection` calls and sends **each
completed page** directly to a named installed Windows printer, without opening
Preview, storing the full report, exporting a PDF, or re-executing report callbacks.

The example delegates report composition to the same first-party `SampleCatalog`
scenarios used by the Dashboard so the test exercises a real report. A real host
application can use `ReportExecution(..., pageSink)` and
`WindowsPrinterService.CreateStreamingForPrinter(...)`, call `CompleteStreaming()`
on the execution, and then `Complete()` on the printer job.

```powershell
# From the VisualReports root, list queues (no printing):
dotnet run --project samples/DirectWindowsPrint -c Release -- --list-printers

# Explicitly print one supported report to an installed printer (actual paper):
dotnet run --project samples/DirectWindowsPrint -c Release -- --print "<Exact printer name>" overview --confirm
```

Supported sample IDs are listed in `SampleCatalog.All`. `--help` requires no
Windows printer and never submits a job. All unintended/ambiguous invocations
fail without printing; an explicit `--confirm` is required.

The printed report must match the composed report. Validate physical output,
correct printer selection, pagination and error paths on Windows. A successful
Linux compile or a Preview print cannot replace this host-program acceptance.

The CLI uses queue defaults for paper/orientation/duplex. It is a developer
example rather than a production UI for printer preferences.

## Scalability boundaries

This direct-print path delivers pages synchronously in host execution order,
so a slow spooler backpressures the host rather than building an unbounded queue.
It retains the active page/section operations and one disposable 300-DPI raster
surface, not the entire report. No total-page-count preflight is possible in this
mode. The job uses one copy, all pages, default printer settings. Page ranges,
collated copies, replay, and total-page-count placeholders require the disk-backed
Preview/ComposedReport path (or an explicitly designed two-pass workflow).
An error after earlier pages have spooled causes `AbortDoc`, but cannot recall
physical paper already printed. Printer submission is not proof of physical output.

## November 13 direct-streaming Microsoft PDF safeguard

The `Microsoft Print to PDF` queue is not suitable for unbounded high-volume
300-DPI raster jobs. Host calls to `CreateStreamingForPrinter` directed to the
named Microsoft queue **or a renamed queue using its driver** must specify
`maximumPages: 1..100`. The printer service checks this before opening its
Windows device context, then enforces it per page. An overrun attempts to abort
partial output, not to produce a valid PDF. The provided small-report example
supplies a 100-page ceiling for the standard named PDF queue. Other PDF drivers
require independent assessment. For thousands of digital pages, prefer the
native Visual Reports PDF export.

Physical queues have **no application-imposed page ceiling** when the optional
`maximumPages` argument is omitted, including reports exceeding 5,000 pages.
A caller-specified positive maximum is honored as an explicit contract for
any driver. Page-submission performance, Windows spooler completion and
physical delivery remain distinct qualification dimensions.
