# Independent C# developer examples

The primary product distinction is **unbanded, developer-directed execution**. A layout does not fetch data, decide whether a section prints, or decide its ordering. The calling application does that by setting values and invoking `PrintSection()`.

The sixteen standalone PDF examples (fifteen portable plus one opt-in Unicode sample) have an individual `.csproj`, executable `Program.cs` and README. They compile within the **headless** `VisualReports.slnx` solution and do not reference Avalonia.

| Example | Shows |
|---|---|
| [GettingStarted](GettingStarted/README.md) | A definition created in C# and explicit section printing. |
| [CustomerDirectory](CustomerDirectory/README.md) | Application-supplied records and repeated detail sections. |
| [Invoice](Invoice/README.md) | Calculated totals, footer callbacks, multi-page output. |
| [EmployeePictures](EmployeePictures/README.md) | Caller-owned image bytes in picture fields. |
| [MailingLabels](MailingLabels/README.md) | Reusing a label section without data binding. |
| [ExpandableMemo](ExpandableMemo/README.md) | Text continuation over page boundaries. |
| [ConditionalReporting](ConditionalReporting/README.md) | Application-controlled group headers, totals and conditional notes. |
| [Charting](Charting/README.md) | Application-provided chart data, Bar/Pie fields and direct vector PDF. |
| [CustomField](CustomField/README.md) | Custom `IReportField` plus injectable `IFieldHandler` registered without modifying the engine. |
| [UnicodeTypography](UnicodeTypography/README.md) | Opt-in font-backed PDF/PNG prototype for simple LTR international text. |
| [FontSelection](FontSelection/README.md) | Portable PDF font families Helvetica, Times, Courier, with styling. |
| [ForegroundColors](ForegroundColors/README.md) | App-specified RGB text colors, underlines, direct PDF rendering and persisted report definitions. |
| [ChartCatalog](ChartCatalog/README.md) | Nine single-series chart styles rendered as vector PDF. |
| [MultiSeriesCharts](MultiSeriesCharts/README.md) | Six multi-series chart styles with immutable application data. |
| [ClippedPicture](ClippedPicture/README.md) | Expandable picture retaining full scaling across two page fragments. |
| [StandardFontProof](StandardFontProof/README.md) | Portable two-page PDF typeface proof for all twelve Standard-14 faces, with independently verifiable glyph advances. |

From the solution root, run an example using `dotnet run --project samples/Invoice -c Release -- artifacts/examples/Invoice.pdf`; replace `Invoice` with any entry above. The destination is the optional first command-line argument.

The original `VisualReports.Sample` application and `VisualReports.GalleryExport` tool remain available. The designer's gallery is powered by the same first-party `VisualReports.Samples.SampleCatalog` definitions used by eight of the examples. The individual `Program.cs` files deliberately contain their own explicit **caller orchestration** to serve as independent tutorials; the gallery uses its own demonstration data.

**Current limits:** These are newly authored synthetic examples, not conversions of historical `.vrd` files. Built-in PDF text still supports only printable ASCII; custom field serialization and design-time editor discovery are not implemented. The custom-field tutorial demonstrates runtime registration only.

## Optional Unicode typography experiment

[`UnicodeTypography`](UnicodeTypography/README.md) is an optional stand-alone developer sample.
It demonstrates simple Western European, Greek and Cyrillic text using the **optional**
Skia PDF renderer and a locally installed font. This is not the default PDF backend or a
full Unicode shaping implementation; see `docs/articles/typography-experiment.md`.

## Standalone interactive Sample Dashboard and Print Preview (GUI)

[`PrintPreview`](PrintPreview/README.md) is the interactive **Sample Dashboard**
application in `VisualReports.Desktop.slnx`, not one of the PDF-producing tutorials. It
lists 17 report scenarios (15 Gallery cases plus two large-report stress cards). Clicking **Run report** executes the scenario's real
`SetValue()` and `PrintSection()` sequence and opens a paginated Print Preview.

```powershell
dotnet run --project samples/PrintPreview -c Release
```

Alternatively, launch a sample directly with `-- invoice`, `-- picture`, etc. The
interactive run **does not create a PDF by default**. PDF export is optional from Preview,
and the Windows physical-printer command is qualified within the recorded scope.

## Vector chart catalog and image-fragment examples

`ChartCatalog` outputs all nine chart kinds on three PDF pages. `MultiSeriesCharts` renders
six opt-in named-series styles on two pages. `ClippedPicture` demonstrates PDF viewport
clipping for a picture in an expandable section. Each sample retains application-directed
execution and independently runnable source.

## Direct application-initiated physical printing (Windows)

[`DirectWindowsPrint`](DirectWindowsPrint/README.md) shows a host application
composing and printing a report to an installed Windows queue without Preview.
Printing requires the explicit `--print` and `--confirm` arguments.

The Designer and interactive Sample Dashboard also expose two editable reports
from `SampleCatalog`: **Chart showcase - nine styles** (3 pages) and
**Chart showcase - multiple series** (2 pages). These are not limited to the
standalone PDF-generating console examples.

## Private public-data showcase

Two additional Sample Dashboard cards demonstrate SEC company facts and World Bank GDP / Treasury average-interest observations. See [Public-data developer showcase](../docs/articles/real-data-showcase.md). The authentic November 30 snapshots are bundled, and both reports are available in the Designer Gallery and Dashboard. Test-only fixtures are separate.

## SDK 1.0.0 private candidates

Use `NuGetSdkHeadlessStable`, `NuGetAvaloniaPreviewStable`, and (once native packaging is complete) `NuGetWinFormsStable`. Earlier preview samples and their locks are historical only. See [SDK guide](../README.SDK.md).
