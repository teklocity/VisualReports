using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Source-inspired example of developer-directed invoice printing: no database binding and no band scheduler.
var report = new ReportDefinition("Invoice / Developer-directed example", new PageSettings(),
[
    new SectionDefinition("PageHeader", 36,
    [new TextField("Title", new FieldBounds(0, 0, 430, 30), 18, "VISUAL REPORTS / INVOICE")]),
    new SectionDefinition("Header", 68,
    [new TextField("Customer", new FieldBounds(0, 2, 420, 20)),
     new TextField("Number", new FieldBounds(0, 26, 420, 20)),
     new LineField("Underline", new FieldBounds(0, 62, 510, 0))], KeepTogether: true),
    new SectionDefinition("Detail", 23,
    [new TextField("Item", new FieldBounds(6, 0, 410, 20)),
     new TextField("Amount", new FieldBounds(420, 0, 88, 20))], KeepTogether: true),
    new SectionDefinition("Total", 35,
    [new LineField("TopLine", new FieldBounds(0, 2, 510, 0)),
     new TextField("Label", new FieldBounds(250, 9, 120, 20), DefaultValue: "Invoice total:"),
     new TextField("GrandTotal", new FieldBounds(420, 9, 90, 20), DefaultValue: "$5,250.00")], KeepTogether: true),
    new SectionDefinition("Footer", 20,
    [new TextField("Page", new FieldBounds(0, 0, 250, 15), 9)])
]);
var engine = new ReportExecution(report, FieldHandlerRegistry.BuiltIn());
engine.SetPageFooter("Footer");
engine.NewPage += e => e.PrintSection("PageHeader");
engine.PrintFooter += e =>
{
    e.SetValue("Footer", "Page", $"Page {e.PageNumber} / TEKlocity open source");
    e.PrintSection("Footer");
};
engine.PrintSection("PageHeader"); // First page header is explicit, as in the historical samples.
engine.SetValue("Header", "Customer", "Customer: Example Enterprises");
engine.SetValue("Header", "Number", "Invoice: INV-2026-001");
engine.PrintSection("Header");
for (var i = 1; i <= 42; i++)
{
    engine.ClearSection("Detail");
    engine.SetValue("Detail", "Item", $"Software consulting service - line {i:00}");
    engine.SetValue("Detail", "Amount", "$125.00");
    engine.PrintSection("Detail");
}
engine.PrintSection("Total");
var pages = engine.Finish();
var target = args.Length > 0 ? args[0] : "invoice-sample.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
using (var stream = File.Create(target)) PdfWriter.Write(pages, stream);
var definitionPath = Path.ChangeExtension(target, ".vr.json");
File.WriteAllText(definitionPath, DefinitionJson.ToJson(report));
Console.WriteLine($"Created versioned definition {Path.GetFullPath(definitionPath)}");
Console.WriteLine($"Created {Path.GetFullPath(target)} with {pages.Pages.Count} pages and " +
    $"{pages.Pages.Sum(p => p.Operations.Count)} drawing operations.");
