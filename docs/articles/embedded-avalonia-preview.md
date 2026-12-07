# Embed a native Avalonia report preview

Target .NET 10 with Avalonia 12.1.2. The SDK package `TEKlocity.VisualReports.Preview.Avalonia` at `1.0.0` hosts already-composed immutable pages in a native Avalonia control. The standalone `ReportPreviewWindow` hosts the same control. No Designer, WinForms or separate process is needed.

On the UI thread, given a host `ContentControl panel` and already authorized `ComposedReport report`:

```csharp
using VisualReports.Preview.Avalonia;

var viewer = new ReportPreviewControl(report, "Financial review", viewOnly: false);
viewer.StatusChanged += (_, e) => Console.WriteLine(e.Message);
panel.Content = viewer;
viewer.ShowPage(0);
viewer.ZoomMode = "Fit width";
// On permanent removal:
panel.Content = null;
viewer.Dispose();
```

Page index is zero-based. The viewer exposes `PageCount`, `DisplayedPageNumber`, `ZoomMode`, `Status`, `StatusChanged`, `CancelCurrentOperation` and optional Close affordance (`showCloseButton`). PDF and print operations are invoked through its toolbar; the underlying handlers are private, unlike the WinForms public `SavePdfAsync` and `PrintAsync`. The host must provide an attached TopLevel for dialogs. Temporary detach does not dispose; permanent removal requires explicit disposal. For disk-backed reports use the exclusive owned-store contract or keep a borrowed store alive. See [host lifecycle](host-lifecycle.md).

`viewOnly: true` removes output actions, including keyboard printing. It does not enforce application authorization over data already delivered to the viewer. Report colors are independent of UI theme.

Source example `samples/EmbeddedAvaloniaPreview`; package-only example `samples/NuGetAvaloniaPreviewStable`:

```powershell
dotnet run --project samples/EmbeddedAvaloniaPreview -c Release -- --public-data public-economy
```

Private independent package consumer and PDF lifecycle passed on Linux and Windows, with printer preflight on Windows. Native dialog focus and remaining SDK accessibility acceptance are separate gates. See [release status](release-status.md).

![Actual embedded Avalonia financial report preview](../assets/embedded-avalonia.png)
