using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Demonstrates opaque RGB ForeColor for developer-directed text fields.
// The sample deliberately does not claim background fills, borders or arbitrary system font support.
var report = new ReportDefinition("Text foreground colors", new PageSettings(),
[
    new SectionDefinition("Header", 58,
    [
        new TextField("Title", new(0, 0, 500, 28), 20, Bold: true,
            ForeColor: RgbColor.ParseHex("#193653")),
        new TextField("Caption", new(0, 32, 500, 17), 11,
            ForeColor: RgbColor.ParseHex("#475569"))
    ]),
    new SectionDefinition("Detail", 35,
    [
        new TextField("Label", new(8, 3, 500, 24), 15,
            Underline: true, ForeColor: RgbColor.ParseHex("#1D4ED8"))
    ])
]);
var engine = new ReportExecution(report, FieldHandlerRegistry.BuiltIn());
engine.SetValue("Header", "Title", "Visual Reports - RGB ForeColor");
engine.SetValue("Header", "Caption", "The application decides which sections to print.");
engine.PrintSection("Header");
foreach (var line in new[] { "A text field can have its own color.", "Underline uses the same field color.",
             "The color is preserved in direct PDF output." })
{
    engine.SetValue("Detail", "Label", line);
    engine.PrintSection("Detail");
}
var output = args.FirstOrDefault() ?? "ForegroundColors.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using var stream = File.Create(output);
PdfWriter.Write(engine.Finish(), stream);
Console.WriteLine($"Wrote RGB foreground demonstration to {output}");
