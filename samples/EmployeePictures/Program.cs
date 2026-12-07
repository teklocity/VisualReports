using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
// Inject application-owned JPEG and PNG image bytes into picture fields. This example deliberately shows the caller invoking PrintSection.
// It uses synthetic data and the first-party gallery definition (except GettingStarted).
// The shared Designer/Dashboard "picture" definition has one Photo field.
// This standalone tutorial also demonstrates caller-supplied JPEG bytes without
// changing the owner-accepted shared sample or engine's strict field validation.
var shared = SampleCatalog.All.Single(s => s.Id == "picture").Definition;
var definition = shared with
{
    Name = "Employee portrait with PNG and JPEG badge",
    Sections = shared.Sections.Select(section => section.Name == "Employee"
        ? section with { Fields = section.Fields.Append(
            new PictureField("Badge", new FieldBounds(427, 119, 78, 32), PictureFit.Contain)).ToArray() }
        : section).ToArray()
};
ReportDefinitionValidator.Validate(definition);
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.PrintSection("Header");
// Images are passed by the caller; the engine does not open files or URLs.
engine.SetValue("Employee", "Photo", SampleCatalog.GetSampleImage("demo-portrait"));
engine.SetValue("Employee", "Badge", SampleCatalog.GetSampleImage("demo-badge"));
engine.SetValue("Employee", "Name", "Morgan Lewis (sample)");
engine.SetValue("Employee", "Department", "Operations");
engine.PrintSection("Employee");

var composed = engine.Finish();
var output = args.Length > 0 ? args[0] : "EmployeePictures.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");
