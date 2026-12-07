using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Rendering.Skia;

// Provisional typography example, intentionally not the default PDF backend.
// The font must exist on the user's machine and be suitable for PDF embedding.
var output = args.Length > 0 ? args[0] : Path.Combine("artifacts", "examples", "UnicodeTypography.pdf");
var family = args.Length > 1 ? args[1] : null;
using var textMetrics = new SkiaTextMetrics(family);
var definition = new ReportDefinition("International text experiment",
    new PageSettings(612, 792, 48, 48, 48, 48),
    [new SectionDefinition("Heading", 42,
        [new TextField("Title", new FieldBounds(0, 4, 480, 25), 18, Bold: true, WordWrap: false)]),
     new SectionDefinition("Entry", 32,
        [new TextField("Label", new FieldBounds(0, 2, 480, 22), 13, WordWrap: false)])]);
var report = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(textMetrics));
report.SetValue("Heading", "Title", "International customer names");
report.PrintSection("Heading");
foreach (var name in new[] { "François et Chloé — Paris", "Jürgen Müller — München",
                             "Αλέξανδρος — Αθήνα", "Мария Иванова — Москва", "Résumé: €1,250.00" })
{
    report.SetValue("Entry", "Label", name);
    report.PrintSection("Entry");
}
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
var composed = report.Finish();
using (var stream = File.Create(output)) SkiaPdfWriter.Write(composed, stream, textMetrics);
var png = Path.ChangeExtension(output, ".png");
File.WriteAllBytes(png, SkiaPreviewRenderer.RenderPng(composed.Pages[0], textMetrics, dpi: 96));
Console.WriteLine($"Generated {output} and {png} using installed font '{textMetrics.FamilyName}'.");
