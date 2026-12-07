# Hosting, asynchronous operations and resource ownership

Visual Reports consumes immutable composed pages; a viewer does not fetch data, rerun sections, approve actions or change the host's domain state. Authorize data access and export in the host before creating a viewer. `viewOnly` is a UI restriction, not a data security boundary.

| Scenario | Host contract |
|---|---|
| Compose | Create a separate `ReportExecution` for each report; execution itself is not thread safe. Call `Finish()` once, or `CompleteStreaming()` with a page sink. |
| UI | Construct, attach, navigate, change properties and dispose on the framework's UI thread (STA for WinForms). |
| Borrowed page store | Pass no `ownedPageStore`; maintain store lifetime until all viewers and active output work are finished. |
| Exclusive store | Pass `ownedPageStore` to one viewer only. It cancels active operations on disposal and releases the store once workers finish. Do not dispose it again in the host. |
| Replace | Remove old control, dispose it, attach a newly composed report/control. Do not materialize all pages from a disk-backed list. |
| Detach | Temporary removal and reattachment is distinct from disposal. Permanent removal must dispose. |
| Output | Native dialogs need a live host/window. Output workers must not overlap; allow cancellation to complete cooperatively. WinForms has public asynchronous output methods; Avalonia exposes toolbar operations and public cancellation. |

Use a fresh cancellation token for each output operation. The headless API `PdfWriter.Write(report, stream, token)` cooperatively checks cancellation between operations; `SkiaPdfWriter` also provides token-bearing overloads. An expensive individual operation may not stop immediately. Arbitrary caller streams may contain partial bytes on failure. Viewer local-file export uses atomic replacement protection, but nonlocal providers cannot promise the same semantics. Native print cancellation after submission is subject to the driver/spooler; it cannot recall paper already printed.

The original `.vr.json` definition is not the report's runtime state. Do not allow preview actions to trigger host business rules. In enterprise integrations, retain permission, tenant isolation, provenance and audit responsibility in the host.

See [large-report storage](large-report-output.md), [Avalonia](embedded-avalonia-preview.md), [WinForms](embedded-winforms-preview.md), [printing](physical-printing.md) and [release status](release-status.md).
