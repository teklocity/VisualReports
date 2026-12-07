# Embed a native Windows Forms report preview

Target `net10.0-windows`, set `UseWindowsForms=true`, and reference `TEKlocity.VisualReports.Preview.WinForms` at exact SDK version `1.0.0`. The historical SDK passed native Windows qualification; the 1.0.0 candidate still requires native packaging and delta verification. Not released publicly. No Avalonia control or Designer dependency is involved.

On the STA UI thread of an existing Windows Forms application, given an already composed and authorized `ComposedReport report` and a `Panel panel`:

```csharp
using VisualReports.Preview.WinForms;

var viewer = new ReportPreviewControl(report, "Financial review", viewOnly: false);
viewer.Dock = DockStyle.Fill;
panel.Controls.Add(viewer);
viewer.ShowPage(0);
viewer.StatusChanged += (_, e) => Console.WriteLine(e.Message);
// On permanent removal:
panel.Controls.Remove(viewer);
viewer.Dispose();
```

For a standalone modal view of the same report (while borrowed resources remain alive):

```csharp
using var window = new ReportPreviewForm(report, "Financial review", viewOnly: true);
window.ShowDialog();
```

`PageCount`, `DisplayedPageNumber`, `ZoomMode`, `ShowPage`, `Status`, `StatusChanged`, `SavePdfAsync`, `PrintAsync` and `CancelCurrentOperation` expose navigation and output state. `ShowPage` is zero-based; the displayed page number is one-based. Await output operations on the UI thread; the native dialog must have a valid host context. `ViewOnly` disables print/export in the viewer but is not an authorization or DRM mechanism. The form exposes its control via `Preview`.

`ownedPageStore` transfers exclusive ownership; `OwnedPageStoreReleased` notifies release after active PDF/print workers finish. Do not transfer one store to two viewers. See [lifecycle](host-lifecycle.md) for borrowed stores, cancellation and cleanup. The API reference includes the three documented native WinForms types.

Source example: `samples/EmbeddedWinFormsPreview`. Package-only example: `samples/NuGetWinFormsStable`. On Windows:

```powershell
dotnet run --project samples/EmbeddedWinFormsPreview -c Release -- --public-data public-microsoft
```

The standalone button uses the current composed report and view-only setting. Native WinForms build, independent hosting, active PDF/print preflight and selection have passed prior qualification. Remaining SDK-specific accessibility and release gates are in [release status](release-status.md).
