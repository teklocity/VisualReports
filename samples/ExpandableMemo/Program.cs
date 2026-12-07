using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
// Show expandable text continuing across multiple pages. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
var definition = SampleCatalog.All.Single(s => s.Id == "memo").Definition;
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.PrintSection("Header");
engine.SetValue("Memo", "MemoText", string.Join(" ", Enumerable.Repeat(
    "The application owns the report sequence, and sections can continue across pages.", 95)));
engine.PrintSection("Memo");

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "ExpandableMemo.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
