using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;

// Intentionally split a single image over two pages by expanding a developer-directed section.
// The entire picture destination stays at one physical scale, with cropped page viewports.
var definition = new ReportDefinition("Picture page fragments",
    new PageSettings(300, 128, 10, 10, 10, 10),
    [new SectionDefinition("Detail", 143,
        [new TextField("Caption", new FieldBounds(0, 0, 260, 19), 12,
            "Original image scaled consistently across page fragments"),
         new PictureField("Photo", new FieldBounds(10, 57, 135, 80), PictureFit.Stretch)],
        Expandable: true)]);
var sample = SampleCatalog.GetSampleImage("demo-portrait")
    ?? throw new InvalidOperationException("Bundled reference picture was not found.");
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
execution.SetValue("Detail", "Photo", sample);
execution.PrintSection("Detail");
var result = execution.Finish();
var output = args.FirstOrDefault() ?? "ClippedPicture.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
await LocalAtomicFile.WriteAsync(output, stream => { PdfWriter.Write(result, stream); return Task.CompletedTask; });
Console.WriteLine($"Created {Path.GetFullPath(output)} ({result.Pages.Count} clipped picture pages)");
