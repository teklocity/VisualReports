using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
// Decide which group headers, details and subtotals to print. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
var definition = SampleCatalog.All.Single(s => s.Id == "sales").Definition;
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.PrintSection("Header");
foreach (var (name, rows) in new[]
{
    (Name: "Equipment", Rows: new[] { (Item: "Adapters", Amount: 120m), (Item: "Displays", Amount: 220m) }),
    (Name: "Services", Rows: new[] { (Item: "Consulting", Amount: 540m), (Item: "Training", Amount: 130m) })
})
{
    engine.SetValue("Group", "GroupName", name);
    engine.PrintSection("Group");
    decimal subtotal = 0;
    foreach (var (product, amount) in rows)
    {
        engine.SetValue("Detail", "Product", product);
        engine.SetValue("Detail", "Revenue", amount.ToString("0.00"));
        engine.PrintSection("Detail");
        subtotal += amount;
    }
    engine.SetValue("Subtotal", "GroupTotal", $"Subtotal: {subtotal:0.00}");
    engine.PrintSection("Subtotal");
    if (subtotal > 600)
    {
        engine.SetValue("Note", "Warning", "Review: this category exceeded the reporting threshold.");
        engine.PrintSection("Note");
    }
}

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "ConditionalReporting.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
