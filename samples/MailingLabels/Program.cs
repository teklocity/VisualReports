using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
// Repeat the same layout section for each mailing label. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
var definition = SampleCatalog.All.Single(s => s.Id == "labels").Definition;
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
for (var index = 1; index <= 9; index++)
{
    engine.SetValue("Label", "Recipient", $"Recipient {index:00}");
    engine.SetValue("Label", "Address", $"{100 + index} Sample Road   Chicago IL");
    engine.PrintSection("Label");
}

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "MailingLabels.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
