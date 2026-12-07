# Developer programming guide

## 1. First report: compose and export

Visual Reports deliberately separates layout and execution. A `ReportDefinition` contains page geometry and named sections with fields. Application code creates `ReportExecution`, assigns values and invokes sections in the desired order. No data source runs automatically. This complete example matches the portable GettingStarted tutorial:

```csharp
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

var definition = new ReportDefinition("Greetings", new PageSettings(),
[
    new SectionDefinition("Header", 44,
    [new TextField("Title", new FieldBounds(0, 4, 480, 28), 18, "HELLO", Bold: true)]),
    new SectionDefinition("Detail", 30,
    [new TextField("Greeting", new FieldBounds(0, 2, 450, 24))])
]);
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.PrintSection("Header");
foreach (var person in new[] { "Ada", "Grace", "Barbara" })
{
    engine.SetValue("Detail", "Greeting", $"Hello, {person}!");
    engine.PrintSection("Detail");
}
using var output = File.Create("Greetings.pdf");
PdfWriter.Write(engine.Finish(), output);
```

Run the full source in `samples/GettingStarted/Program.cs` using `dotnet run --project samples/GettingStarted -c Release -- artifacts/examples/GettingStarted.pdf`. The sample creates its output directory. Reference `Core`, `Engine` and `Pdf` from the SDK or use the source projects. See [SDK installation](private-nuget-sdk.md).

## 2. Page geometry, sections and field values

Dimensions are physical points (72 per inch). A field's bounds are section-local, not page coordinates. Names must be unique in their scope. The definition validator rejects invalid page margins, names and field geometry. Section `Height` is a minimum; `Expandable` permits supported contents to continue, while `KeepTogether` moves a fitting section to a fresh page. See [field reference](field-reference.md) and [definition format](definition-format.md).

`SetValue(sectionName, fieldName, value)` stores execution-local values; `PrintSection(sectionName)` captures current values and lays out the section. Values persist until changed or cleared; call `ClearSection` before reusing a row whose optional fields would otherwise inherit old values. Definitions can be reused across independent executions, but do not share a mutable execution between threads.

## 3. Pagination and totals

Use `SetPageFooter` before printing; subscribe to `PrintFooter` to print the reserved footer. A first header is explicit; `NewPage` can print subsequent headers. Use `PrintNewPage()` for an intentional page break. A footer callback cannot print arbitrary sections or recursively trigger a page. `Finish()` closes the final page and freezes the result. The executable `samples/Invoice` demonstrates totals and page callbacks. See [execution model](execution-model.md).

## 4. Hierarchy and conditional sections

Use ordinary loops and conditions in the host; no subreport engine or database-driven bands are necessary. A report can print multiple group headers, details, subtotals and conditional notes nested to any logical depth supported by the application and available resources. Example pattern (section names correspond to the host's definition):

```csharp
foreach (var year in years)
{
    engine.SetValue("YearHeader", "Year", year.Label);
    engine.PrintSection("YearHeader");
    foreach (var statement in year.Statements)
    {
        engine.SetValue("StatementHeader", "Title", statement.Title);
        engine.PrintSection("StatementHeader");
        foreach (var metric in statement.Metrics)
        {
            engine.ClearSection("Detail");
            engine.SetValue("Detail", "Metric", metric.Label);
            engine.SetValue("Detail", "Value", metric.FormattedValue);
            engine.PrintSection("Detail");
        }
        if (statement.HasMissingFacts)
            engine.PrintSection("MissingDataNote");
    }
}
```

The data types and section names above are illustrative host types, not new SDK APIs. Executable conditional example: `samples/ConditionalReporting`. Actual hierarchical financial implementation: `src/VisualReports.Samples/PublicDataShowcase.cs`. It groups fiscal years, statements and metric rows, computes comparisons in the host, and prints provenance and conditional notes. [See the finished report](../assets/microsoft-financial.pdf) and [real-data tutorial](real-data-showcase.md).

## 5. Charts, pictures, text and extensibility

Assign runtime `ChartData` or supported `ChartSeriesData` to a chart field; the layout and renderer use the same values across Preview and PDF. Nine single-series styles and six multi-series styles are demonstrated by the `ChartCatalog` and `MultiSeriesCharts` tutorials. Use `PictureData` for runtime image bytes; a picture field's `AssetKey` is a logical identifier, not a path or remote fetch. `FontSelection`, `ForegroundColors`, `ExpandableMemo`, `EmployeePictures` and `ClippedPicture` demonstrate text and pictures. Direct PDF supports portable Standard-14 fonts, with a separate Skia installed-font path. `CustomField` demonstrates runtime registration of an `IReportField` and `IFieldHandler`; arbitrary custom field serialization/design-time discovery is not promised.

## 6. External JSON and repeatable output

The Northwind host loads related JSON tables, joins and calculates totals in application code. The real-data host consumes three frozen public snapshots and records source provenance. Do not embed credentials or live network requests in a report definition. Validate input records, normalize units and mark missing data rather than inventing figures. See [Northwind](northwind-sample-dashboard.md), [real-data reports](real-data-showcase.md), and the [sample catalog](sample-gallery.md).

## 7. Output and embedded hosts

Use `PdfWriter.Write` for headless output, including its cancellation overload. Preview consumes the same immutable `ComposedReport`; embed a native [Avalonia](embedded-avalonia-preview.md) or [WinForms](embedded-winforms-preview.md) control. A host may choose a standalone wrapper; no separate process is necessary. Native [printing](physical-printing.md) is Windows-only. See [host lifecycle](host-lifecycle.md) for UI thread, ownership, cancellation and failure semantics.

## 8. Large reports, compatibility and deployment

For large reports pass an `IComposedPageSink` to `ReportExecution`; `CompleteStreaming()` forwards completed pages without retaining them all. `HybridPageStore` supports indexed disk-backed viewing; maintain exclusive/borrowed ownership as documented. Cache bounds do not bound total memory; use representative workloads. See [large-report output](large-report-output.md). The `.vr.json` schema is v1, distinct from original `.vrd`; public compatibility freeze is pending. Use exact SDK locks and qualified target platforms; see [release status](release-status.md) and [troubleshooting](troubleshooting.md).
