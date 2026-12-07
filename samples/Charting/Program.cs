using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;

// The host app owns the values and decides when each independent chart section is printed.
var definition = SampleCatalog.All.Single(s => s.Id == "charts").Definition;
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
execution.PrintSection("Header");
var revenue = new ChartData([
    new("Software", 420), new("Services", 310), new("Support", 180), new("Training", 90)
]);
execution.SetValue("Bars", "RevenueBars", revenue);
execution.PrintSection("Bars");
execution.SetValue("Pie", "RevenuePie", revenue);
execution.PrintSection("Pie");
var output = args.Length > 0 ? args[0] : "Charting.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var file = File.Create(output)) PdfWriter.Write(execution.Finish(), file);
Console.WriteLine($"Created {Path.GetFullPath(output)}");
