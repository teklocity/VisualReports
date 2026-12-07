using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Multi-series Visual Charts tutorial: the host owns the data and explicitly prints sections.
// Six vector chart layouts in two pages; no report-managed SQL, scheduling, or EMF.
var kinds = new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
    ChartKind.Area, ChartKind.StepLine, ChartKind.Radar };
var definition = new ReportDefinition("Multi-series Visual Charts",
    new PageSettings(612, 792, 46, 46, 46, 46), kinds.Select(kind =>
        new SectionDefinition(kind.ToString(), 202,
        [new TextField("Heading", new FieldBounds(0, 0, 480, 18), 12, Bold: true),
         new ChartField("Plot", new FieldBounds(0, 23, 500, 170), kind)])).ToArray());
var values = new ChartSeriesData(["Q1", "Q2", "Q3", "Q4"],
    [new ChartSeries("Software", [22, 29, 35, 45]),
     new ChartSeries("Services", [28, 34, 42, 50]),
     new ChartSeries("Support", [14, 18, 21, 26])]);
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
for (var index = 0; index < kinds.Length; index++)
{
    if (index > 0 && index % 3 == 0) execution.PrintNewPage();
    var name = kinds[index].ToString();
    execution.SetValue(name, "Heading", "Multiple Series / " + name);
    execution.SetValue(name, "Plot", values);
    execution.PrintSection(name);
}
var report = execution.Finish();
var output = args.FirstOrDefault() ?? "MultiSeriesCharts.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
await LocalAtomicFile.WriteAsync(output, stream => { PdfWriter.Write(report, stream); return Task.CompletedTask; });
Console.WriteLine($"Created {Path.GetFullPath(output)} ({kinds.Length} multi-series styles, {report.Pages.Count} pages)");
