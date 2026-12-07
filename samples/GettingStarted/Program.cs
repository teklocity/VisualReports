using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
// Create a definition and print sections manually. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
var definition = new ReportDefinition("Hello Visual Reports", new PageSettings(),
[
    new SectionDefinition("Header", 44,
    [new TextField("Title", new FieldBounds(0, 4, 480, 28), 18, "HELLO VISUAL REPORTS", Bold: true)]),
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

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "GettingStarted.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
