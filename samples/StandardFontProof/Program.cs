using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Proof for all twelve Helvetica/Times/Courier Standard-14 faces.
// Host code owns every section print; this is not a data-bound report runner.
var faces = new (string Name, StandardFontFamily Family, bool Bold, bool Italic)[]
{
    ("Helvetica", StandardFontFamily.Helvetica, false, false),
    ("Helvetica-Bold", StandardFontFamily.Helvetica, true, false),
    ("Helvetica-Oblique", StandardFontFamily.Helvetica, false, true),
    ("Helvetica-BoldOblique", StandardFontFamily.Helvetica, true, true),
    ("Times-Roman", StandardFontFamily.Times, false, false),
    ("Times-Bold", StandardFontFamily.Times, true, false),
    ("Times-Italic", StandardFontFamily.Times, false, true),
    ("Times-BoldItalic", StandardFontFamily.Times, true, true),
    ("Courier", StandardFontFamily.Courier, false, false),
    ("Courier-Bold", StandardFontFamily.Courier, true, false),
    ("Courier-Oblique", StandardFontFamily.Courier, false, true),
    ("Courier-BoldOblique", StandardFontFamily.Courier, true, true)
};
var sections = faces.Select((face, index) =>
    new SectionDefinition("Face" + index, 90,
    [
        new TextField("Label", new(8, 0, 510, 18), 11, Bold: true),
        new TextField("Glyphs1", new(8, 23, 510, 20), 14,
            Bold: face.Bold, Italic: face.Italic, FontFamily: face.Family),
        new TextField("Glyphs2", new(8, 52, 510, 20), 14,
            Bold: face.Bold, Italic: face.Italic, FontFamily: face.Family)
    ])).ToArray();
var definition = new ReportDefinition("Standard 14 Typeface Proof",
    new PageSettings(612, 792, 46, 46, 46, 46), sections);
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
const string glyphs1 = "AVATAR WIMi []{} 0123456789 -+()\\/";
const string glyphs2 = "the quick brown fox: .,;!?@#$%&*";
for (var index = 0; index < faces.Length; index++)
{
    if (index == 6) engine.PrintNewPage();
    var section = "Face" + index;
    engine.SetValue(section, "Label", faces[index].Name);
    engine.SetValue(section, "Glyphs1", glyphs1);
    engine.SetValue(section, "Glyphs2", glyphs2);
    engine.PrintSection(section);
}
var composed = engine.Finish();
var output = args.FirstOrDefault() ?? "StandardFontProof.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
await LocalAtomicFile.WriteAsync(output, stream =>
{
    PdfWriter.Write(composed, stream);
    return Task.CompletedTask;
});
Console.WriteLine($"Created {Path.GetFullPath(output)} ({faces.Length} Standard-14 faces, {composed.Pages.Count} pages)");
