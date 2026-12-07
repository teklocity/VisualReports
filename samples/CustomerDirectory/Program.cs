using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
// Print repeated detail sections using application-controlled data. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
var definition = SampleCatalog.All.Single(s => s.Id == "customers").Definition;
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.PrintSection("Header");
var customers = new[]
{
    (Name: "Northwind Supply", City: "Chicago", Region: "IL"),
    (Name: "Bluewater Systems", City: "Denver", Region: "CO"),
    (Name: "Westhaven Foods", City: "Tampa", Region: "FL")
};
foreach (var customer in customers)
{
    engine.SetValue("Detail", "Customer", customer.Name);
    engine.SetValue("Detail", "City", customer.City);
    engine.SetValue("Detail", "Region", customer.Region);
    engine.PrintSection("Detail");
}
engine.SetValue("Footer", "Summary", $"Customers: {customers.Length}");
engine.PrintSection("Footer");

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "CustomerDirectory.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
