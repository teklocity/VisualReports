using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
// Control totals, page callbacks and line-item printing. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
var definition = SampleCatalog.All.Single(s => s.Id == "invoice").Definition;
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.SetPageFooter("Footer");
engine.PrintFooter += report =>
{
    report.SetValue("Footer", "Page", $"Invoice 10842 | Page {report.PageNumber}");
    report.PrintSection("Footer");
};
engine.PrintSection("Header");
decimal total = 0;
for (var line = 1; line <= 37; line++)
{
    decimal amount = 4.25m + line * 0.45m;
    engine.ClearSection("Detail");
    engine.SetValue("Detail", "LineNo", line.ToString("00"));
    engine.SetValue("Detail", "Description", $"Service item {line:00}");
    engine.SetValue("Detail", "Amount", amount.ToString("0.00"));
    engine.PrintSection("Detail");
    total += amount;
}
engine.SetValue("Totals", "Total", $"Total: ${total:0.00}");
engine.PrintSection("Totals");

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "Invoice.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
