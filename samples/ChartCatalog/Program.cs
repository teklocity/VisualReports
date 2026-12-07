using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Standalone Visual Charts gallery. The host owns all data and explicitly orders sections.
// Nine vector chart styles are demonstrated. No SQL, file-based data binding, or automatic section runner.
var kinds = Enum.GetValues<ChartKind>();
var sections = kinds.Select(kind => new SectionDefinition(kind.ToString(), 190,
    [new TextField("Heading", new FieldBounds(0, 0, 480, 18), 12, Bold: true),
     new ChartField("Chart", new FieldBounds(3, 23, 485, 155), kind)])).ToArray();
var definition = new ReportDefinition("Visual Charts reference gallery",
    new PageSettings(612, 792, 46, 46, 46, 46), sections);
var data = new ChartData([new("Software", 420, 1), new("Services", 310, 2),
    new("Support", 180, 3), new("Training", 90, 4)]);
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
for (var i = 0; i < kinds.Length; i++)
{
    if (i > 0 && i % 3 == 0) execution.PrintNewPage();
    execution.SetValue(kinds[i].ToString(), "Heading", $"Visual Charts / {kinds[i]}");
    execution.SetValue(kinds[i].ToString(), "Chart", data);
    execution.PrintSection(kinds[i].ToString());
}
var result = execution.Finish();
var output = args.FirstOrDefault() ?? "ChartCatalog.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
await LocalAtomicFile.WriteAsync(output, stream => { PdfWriter.Write(result, stream); return Task.CompletedTask; });
Console.WriteLine($"Created {Path.GetFullPath(output)} ({kinds.Length} chart styles, {result.Pages.Count} pages)");
