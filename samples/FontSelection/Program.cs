using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Demonstrates the same reusable text field properties that the designer now exposes:
// font family, size, bold, italic, underline, justification and word wrap.
var document = new ReportDefinition("Portable font selection", new PageSettings(),
[
    new SectionDefinition("Body", 225,
    [
        new TextField("Title", new(8, 0, 470, 30), 21, Bold: true,
            FontFamily: StandardFontFamily.Helvetica),
        new TextField("Sans", new(8, 48, 470, 22), 13,
            FontFamily: StandardFontFamily.Helvetica),
        new TextField("Serif", new(8, 80, 470, 22), 13,
            FontFamily: StandardFontFamily.Times),
        new TextField("Mono", new(8, 112, 470, 22), 13,
            FontFamily: StandardFontFamily.Courier),
        new TextField("SerifItalic", new(8, 145, 470, 23), 13,
            Italic: true, FontFamily: StandardFontFamily.Times),
        new TextField("MonoBold", new(8, 178, 470, 22), 13,
            Bold: true, Underline: true, FontFamily: StandardFontFamily.Courier)
    ])
]);
var engine = new ReportExecution(document, FieldHandlerRegistry.BuiltIn());
engine.SetValue("Body", "Title", "Visual Reports - Standard PDF Fonts");
engine.SetValue("Body", "Sans", "Helvetica: clean sans-serif report text");
engine.SetValue("Body", "Serif", "Times: traditional serif report text");
engine.SetValue("Body", "Mono", "Courier: fixed-width report output");
engine.SetValue("Body", "SerifItalic", "Times Italic: style preserved");
engine.SetValue("Body", "MonoBold", "Courier Bold Underline: style preserved");
engine.PrintSection("Body"); // The caller, not the definition, determines what prints.
var report = engine.Finish();
var destination = args.FirstOrDefault() ?? "FontSelection.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
using var output = File.Create(destination);
PdfWriter.Write(report, output);
Console.WriteLine($"Wrote {report.Pages.Count} page(s) with three native Standard 14 font families: {destination}");
