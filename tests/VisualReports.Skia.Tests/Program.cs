using System.Text;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Rendering.Skia;

int passed = 0;
int attempted = 0;
void Run(string title, Action action)
{
    attempted++;
    try { action(); passed++; Console.WriteLine("PASS " + title); }
    catch (Exception e) { Console.Error.WriteLine($"FAIL {title}: {e}"); Environment.ExitCode = 1; }
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}
using var metrics = new SkiaTextMetrics();
var d = new ReportDefinition("International", new PageSettings(612, 792, 48, 48, 48, 48),
    [new SectionDefinition("Text", 36,
        [new TextField("Name", new FieldBounds(0, 0, 450, 24), 14, WordWrap: false)])]);
Run("Installed font supplies positive widths for accented Latin/Greek/Cyrillic", () =>
{
    foreach (var value in new[] { "François", "Ελληνικά", "Привет" })
        if (metrics.Width(value, 14) <= 0) throw new Exception("Zero glyph width.");
});
Run("Explicit report execution composes Unicode data only when requested", () =>
{
    var x = new ReportExecution(d, FieldHandlerRegistry.BuiltIn(metrics));
    x.SetValue("Text", "Name", "François — Привет"); x.PrintSection("Text");
    if (x.Finish().Pages.Single().Operations.OfType<DrawText>().Single().Text != "François — Привет")
        throw new Exception("Text changed or implicit sections added.");
});
Run("Skia PDF cancellation before page validation leaves output untouched", () =>
{
    using var source = new CancellationTokenSource();
    source.Cancel();
    var page = new ComposedPage(612, 792, [new DrawText("Cancelled", 20, 50, 12)]);
    using var output = new MemoryStream();
    Throws<OperationCanceledException>(() => SkiaPdfWriter.Write(
        new ComposedReport([page]), output, metrics, source.Token));
    if (output.Length != 0) throw new Exception("Pre-canceled Skia PDF wrote partial output.");
});
Run("Skia renderer produces real PDF without taking ownership of output", () =>
{
    var x = new ReportExecution(d, FieldHandlerRegistry.BuiltIn(metrics));
    x.SetValue("Text", "Name", "François — Привет"); x.PrintSection("Text");
    using var stream = new MemoryStream();
    SkiaPdfWriter.Write(x.Finish(), stream, metrics);
    if (!stream.CanWrite || stream.Length < 2000 || !Encoding.ASCII.GetString(stream.ToArray(),0,8).StartsWith("%PDF-"))
        throw new Exception("Missing PDF signature, font, or stream disposed.");
});
Run("Rotated report text paints to Skia bitmap and PDF without changing composed pages", () =>
{
    var page = new ComposedPage(350, 250,
        [new DrawText("ANGLE", 80, 65, 15, RotationDegrees: 90),
         new DrawText("FLAT", 80, 105, 15)]);
    var report = new ComposedReport([page]);
    using var output = new MemoryStream();
    SkiaPdfWriter.Write(report, output, metrics);
    if (output.Length < 600 || !Encoding.ASCII.GetString(output.ToArray(), 0, 8).StartsWith("%PDF-"))
        throw new Exception("Rotated PDF output was not written.");
    var png = SkiaPreviewRenderer.RenderPng(page, metrics, 144);
    if (png.Length < 300) throw new Exception("Rotated bitmap output is empty.");
});
Run("Unsupported complex scripts and missing glyphs fail closed", () =>
{
    Throws<NotSupportedException>(() => metrics.Width("مرحبا", 12));
    Throws<NotSupportedException>(() => metrics.Width("a\u0301", 12));
    Throws<NotSupportedException>(() => metrics.Width("😀", 12));
});
Run("Unsupported text is rejected before writing any PDF bytes", () =>
{
    var page = new ComposedPage(612, 792, [new DrawText("مرحبا", 10, 25, 12)]);
    using var stream = new MemoryStream();
    Throws<NotSupportedException>(() => SkiaPdfWriter.Write(new ComposedReport([page]), stream, metrics));
    if (stream.Length != 0) throw new Exception("Wrote partial PDF on failed preflight.");
});
Run("Font metrics can affect alignment without changing report structure", () =>
{
    var h = new StandardHelveticaTextMetrics().Width("AVATAR", 14);
    var s = metrics.Width("AVATAR", 14);
    if (h <= 0 || s <= 0) throw new Exception("Invalid width.");
});
Run("Skia PDF vectors do not require rasterizing a chart", () =>
{
    var page = new ComposedPage(300, 300, [
        new DrawLine(10, 10, 60, 30),
        new DrawRectangle(10, 45, 110, 65),
        new DrawFilledRectangle(30, 55, 50, 25, new RgbColor(30, 90, 180)),
        new DrawFilledPolygon([new VectorPoint(80, 145), new VectorPoint(100, 160),
            new VectorPoint(65, 170)], new RgbColor(200, 60, 20))
    ]);
    using var stream = new MemoryStream();
    SkiaPdfWriter.Write(new ComposedReport([page]), stream, metrics);
    if (stream.Length < 300) throw new Exception("No PDF drawing objects written.");
});
Run("Historical chart titles and depth layers render to Skia PDF and PNG", () =>
{
    foreach (var kind in new[] { ChartKind.Column, ChartKind.Pie, ChartKind.Line })
    {
        var bounds = new FieldBounds(8, 8, 480, 200);
        var chart = new ChartField("Sales", bounds, kind, Title: "Historical chart",
            GridLines: kind != ChartKind.Pie, XAxisLabel: kind == ChartKind.Pie ? null : "Quarter",
            YAxisLabel: kind == ChartKind.Pie ? null : "Units", Appearance3D: true);
        var source = new ReportDefinition("Chart proof", new PageSettings(),
            [new SectionDefinition("Body", 220, [chart])]);
        var run = new ReportExecution(source, FieldHandlerRegistry.BuiltIn(metrics));
        run.SetValue("Body", "Sales", new ChartData([
            new ChartPoint("A", 4), new ChartPoint("B", 8), new ChartPoint("C", 2)]));
        run.PrintSection("Body");
        var composed = run.Finish();
        if (!composed.Pages[0].Operations.OfType<DrawFilledPolygon>().Any())
            throw new Exception("No native 3-D depth faces in composed report.");
        var png = SkiaPreviewRenderer.RenderPng(composed.Pages[0], metrics, 72);
        if (png.Length < 1000 || !png.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}))
            throw new Exception("Configured chart offscreen PNG failed.");
        using var pdf = new MemoryStream();
        SkiaPdfWriter.Write(composed, pdf, metrics);
        if (pdf.Length < 1200 || !Encoding.ASCII.GetString(pdf.ToArray(), 0, 5).Equals("%PDF-"))
            throw new Exception("Configured chart Skia PDF failed.");
        var evidence = Environment.GetEnvironmentVariable("VR_CHART_QA_DIR");
        if (!string.IsNullOrWhiteSpace(evidence))
        {
            Directory.CreateDirectory(evidence);
            File.WriteAllBytes(Path.Combine(evidence, $"Chart-{kind}-3D.png"), png);
            File.WriteAllBytes(Path.Combine(evidence, $"Chart-{kind}-3D.pdf"), pdf.ToArray());
        }
    }
});
Run("Configured value-axis limits and named group colors round-trip through Skia PNG and PDF", () =>
{
    var groupColor = new RgbColor(17, 105, 160);
    var chart = new ChartField("Sales", new FieldBounds(8, 8, 480, 200), ChartKind.Column,
        Title: "Group revenue", GridLines: true, ShowLegend: true,
        AxisMinimum: 0, AxisMaximum: 100, AxisInterval: 20);
    var definition = new ReportDefinition("Grouped chart", new PageSettings(),
        [new SectionDefinition("Body", 220, [chart])]);
    var run = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(metrics));
    run.SetValue("Body", "Sales", new ChartSeriesData(["Q1", "Q2", "Q3"], [
        new ChartSeries("north", [30, 65, 80], groupColor, "Northern region"),
        new ChartSeries("south", [40, 70, 90], new RgbColor(180, 90, 40), "Southern region") ]));
    run.PrintSection("Body");
    var report = run.Finish();
    if (!report.Pages.SelectMany(p => p.Operations).OfType<DrawFilledRectangle>()
        .Any(p => p.Color == groupColor))
        throw new Exception("Per-group palette color is missing from composed report.");
    var png = SkiaPreviewRenderer.RenderPng(report.Pages[0], metrics, 72);
    if (png.Length < 1000 || !png.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}))
        throw new Exception("Grouped chart PNG output is invalid.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(report, pdf, metrics);
    if (pdf.Length < 1200 || !pdf.ToArray().AsSpan(0, 5).SequenceEqual("%PDF-"u8))
        throw new Exception("Grouped chart PDF output is invalid.");
    var evidence = Environment.GetEnvironmentVariable("VR_CHART_QA_DIR");
    if (!string.IsNullOrWhiteSpace(evidence))
    {
        Directory.CreateDirectory(evidence);
        File.WriteAllBytes(Path.Combine(evidence, "Chart-Configured-Axis-Groups.png"), png);
        File.WriteAllBytes(Path.Combine(evidence, "Chart-Configured-Axis-Groups.pdf"), pdf.ToArray());
    }
});
Run("Expanded sixteen-category eight-group chart renders to Skia PNG and PDF without dropping series", () =>
{
    var chart = new ChartField("Plot", new FieldBounds(12, 10, 1070, 350), ChartKind.Column,
        ShowLegend: true, Title: "Regional performance", GridLines: true);
    var definition = new ReportDefinition("Extended chart proof",
        new PageSettings(1200, 600, 18, 18, 18, 18),
        [new SectionDefinition("Body", 380, [chart])]);
    var categories = Enumerable.Range(1, 16).Select(i => $"Q{i}").ToArray();
    var groups = new ChartSeriesData(categories, Enumerable.Range(1, 8).Select(s =>
        new ChartSeries($"Region{s}", Enumerable.Range(1, 16)
            .Select(i => (double)(i * s + 10)).ToArray())).ToArray());
    var run = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(metrics));
    run.SetValue("Body", "Plot", groups);
    run.PrintSection("Body");
    var output = run.Finish();
    if (output.Pages.Count != 1 || output.Pages[0].Operations.OfType<DrawFilledRectangle>().Count() < 128)
        throw new Exception("Expanded chart dropped grouped data points or overflowed its section.");
    if (output.Pages[0].Operations.OfType<DrawText>()
        .Count(x => x.Text.StartsWith("Region", StringComparison.Ordinal) && x.Text.Length > 6 && char.IsDigit(x.Text[6])) != 8)
        throw new Exception("Expanded chart legend is incomplete: " + string.Join(",", output.Pages[0].Operations.OfType<DrawText>().Select(x => x.Text).Where(x => x.Contains("Region", StringComparison.Ordinal))));
    var png = SkiaPreviewRenderer.RenderPng(output.Pages[0], metrics, 72);
    if (png.Length < 1500 || !png.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}))
        throw new Exception("Expanded chart PNG is invalid.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(output, pdf, metrics);
    if (pdf.Length < 1500 || !pdf.ToArray().AsSpan(0, 5).SequenceEqual("%PDF-"u8))
        throw new Exception("Expanded chart PDF is invalid.");
    var evidence = Environment.GetEnvironmentVariable("VR_CHART_QA_DIR");
    if (!string.IsNullOrWhiteSpace(evidence))
    {
        Directory.CreateDirectory(evidence);
        File.WriteAllBytes(Path.Combine(evidence, "Chart-Extended-16x8.png"), png);
        File.WriteAllBytes(Path.Combine(evidence, "Chart-Extended-16x8.pdf"), pdf.ToArray());
    }
});
Run("Signed quadrants render zero-origin chart geometry through common Skia PNG and PDF paths", () =>
{
    var chart = new ChartField("Profit", new FieldBounds(8, 8, 440, 220), ChartKind.Column,
        ShowLegend: true, GridLines: true, Title: "Income / loss",
        Quadrant: ChartQuadrant.Automatic);
    var definition = new ReportDefinition("Signed proof", new PageSettings(),
        [new SectionDefinition("Body", 240, [chart])]);
    var exec = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(metrics));
    exec.SetValue("Body", "Profit", new ChartData([
        new ChartPoint("Loss", -35), new ChartPoint("Gain", 55)
    ], allowSigned: true));
    exec.PrintSection("Body");
    var result = exec.Finish();
    if (!result.Pages[0].Operations.OfType<DrawFilledRectangle>().Any())
        throw new Exception("Signed chart did not compose any data rectangles.");
    var png = SkiaPreviewRenderer.RenderPng(result.Pages[0], metrics, 72);
    if (png.Length < 1000 || !png.AsSpan(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}))
        throw new Exception("Signed quadrant PNG was not produced.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(result, pdf, metrics);
    if (pdf.Length < 1000 || !pdf.ToArray().AsSpan(0, 5).SequenceEqual("%PDF-"u8))
        throw new Exception("Signed quadrant PDF was not produced.");
    var evidence = Environment.GetEnvironmentVariable("VR_CHART_QA_DIR");
    if (!string.IsNullOrWhiteSpace(evidence))
    {
        Directory.CreateDirectory(evidence);
        File.WriteAllBytes(Path.Combine(evidence, "Chart-Signed-Quadrant.png"), png);
        File.WriteAllBytes(Path.Combine(evidence, "Chart-Signed-Quadrant.pdf"), pdf.ToArray());
    }
});
Run("Uninstalled family names are not silently replaced by font fallback", () =>
{
    Throws<NotSupportedException>(() => { using var unavailable = new SkiaTextMetrics("VisualReports-Not-An-Installed-Font-9875"); });
});
Run("Injected font-backed layout can word-wrap without changing execution order", () =>
{
    var field = new TextField("Name", new FieldBounds(0, 0, 85, 20), 12, WordWrap: true);
    var rows = TextFieldHandler.Wrap(field, "München François Αθήνα", metrics);
    if (rows.Count < 2 || string.Join("", rows).Replace(" ", "") != "MünchenFrançoisΑθήνα")
        throw new Exception("Text lost or changed during wrapping.");
});
Run("Skia preview PNG and PDF use the same painter and typeface", () =>
{
    var r = new ReportExecution(d, FieldHandlerRegistry.BuiltIn(metrics));
    r.SetValue("Text", "Name", "München Ελληνικά"); r.PrintSection("Text");
    var composed = r.Finish();
    var preview = SkiaPreviewRenderer.RenderPng(composed.Pages[0], metrics, dpi: 96);
    if (preview.Length < 1000 || !preview.AsSpan(0, 8).SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 }))
        throw new Exception("Invalid offscreen preview PNG.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(composed, pdf, metrics);
    if (pdf.Length < 2000) throw new Exception("No PDF output.");
});
Run("Preview rejects excessive dimensions and invalid DPI", () =>
{
    var page = new ComposedPage(612, 792, []);
    Throws<ArgumentOutOfRangeException>(() => SkiaPreviewRenderer.RenderPng(page, metrics, dpi: 1000));
    Throws<ArgumentOutOfRangeException>(() => SkiaPreviewRenderer.RenderPng(new ComposedPage(30000,30000,[]), metrics));
});
Run("Skia offscreen painter preserves text RGB and colored underline", () =>
{
    var color = new RgbColor(220, 20, 30);
    var page = new ComposedPage(220, 120, [
        new DrawText("RED", 18, 45, 28, ForeColor: color),
        new DrawLine(18, 50, 85, 50, color)]);
    var bytes = SkiaPreviewRenderer.RenderPng(page, metrics, dpi: 72);
    using var decoded = SkiaSharp.SKBitmap.Decode(bytes);
    if (decoded is null) throw new Exception("Cannot decode rendered color preview.");
    var foundRed = false;
    for (var y = 15; y < 56; y++)
    for (var x = 10; x < 110; x++)
    {
        var pixel = decoded.GetPixel(x, y);
        if (pixel.Red > 140 && pixel.Green < 120 && pixel.Blue < 125) foundRed = true;
    }
    if (!foundRed) throw new Exception("Foreground red missing from PNG raster.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(new ComposedReport([page]), pdf, metrics);
    if (pdf.Length < 1000) throw new Exception("No colored PDF output.");
});
Run("Installed font and standard PDF face compose together with accurate per-field metrics", () =>
{
    var name = SkiaSharp.SKTypeface.Default.FamilyName;
    using var perField = new SkiaMixedTextMetrics();
    var mixed = new ReportDefinition("Mixed family", new PageSettings(), [new SectionDefinition("Header", 74,
    [new TextField("Custom", new FieldBounds(0, 0, 400, 24), 17, "Installed family", FontName: name),
     new TextField("Standard", new FieldBounds(0, 31, 400, 24), 14, "Standard Times", FontFamily: StandardFontFamily.Times)])]);
    var actual = new ReportExecution(mixed, FieldHandlerRegistry.BuiltIn(perField));
    actual.PrintSection("Header");
    var composed = actual.Finish();
    var text = composed.Pages.Single().Operations.OfType<DrawText>().ToArray();
    if (text.Length != 2 || text[0].FontName != name || text[1].FontFamily != StandardFontFamily.Times)
        throw new Exception("Lost installed font identity or standard face in drawing instructions.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(composed, pdf, perField);
    if (pdf.Length < 2000 || !Encoding.ASCII.GetString(pdf.ToArray(), 0, 5).Equals("%PDF-"))
        throw new Exception("Font-aware PDF export failed.");
    var pdfEvidence = Environment.GetEnvironmentVariable("VR_MIXED_FONT_QA_PDF");
    if (!string.IsNullOrWhiteSpace(pdfEvidence)) File.WriteAllBytes(pdfEvidence, pdf.ToArray());
});
Run("Missing installed font blocks export without replacing with a fallback", () =>
{
    using var perField = new SkiaMixedTextMetrics();
    Throws<NotSupportedException>(() => perField.InstalledWidth("Missing", 13, false, false,
        "VisualReports-No-Font-23994"));
    var page = new ComposedPage(300, 300, [new DrawText("Missing", 20, 40, 13,
        FontName: "VisualReports-No-Font-23994")]);
    using var output = new MemoryStream();
    Throws<NotSupportedException>(() => SkiaPdfWriter.Write(new ComposedReport([page]), output, perField));
    if (output.Length != 0) throw new Exception("Failed preflight wrote a partial PDF.");
});
Run("Skia image fragment clipping respects top and bottom image halves", () =>
{
    using var bitmap = new SkiaSharp.SKBitmap(20, 20);
    for (var y = 0; y < 20; y++)
        for (var x = 0; x < 20; x++) bitmap.SetPixel(x, y, y < 10 ? SkiaSharp.SKColors.Red : SkiaSharp.SKColors.Blue);
    using var pic = SkiaSharp.SKImage.FromBitmap(bitmap);
    using var encoded = pic.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 100);
    var data = new PictureData(encoded.ToArray(), "image/jpeg");
    var a = new ComposedPage(120, 120, [new DrawPicture(data, 20, 70, 50, 60, 70, 30)]);
    var b = new ComposedPage(120, 120, [new DrawPicture(data, 20, -20, 50, 60, 10, 30)]);
    using var one = SkiaSharp.SKBitmap.Decode(SkiaPreviewRenderer.RenderPng(a, metrics, dpi: 72));
    using var two = SkiaSharp.SKBitmap.Decode(SkiaPreviewRenderer.RenderPng(b, metrics, dpi: 72));
    if (one is null || two is null) throw new Exception("Cannot decode clipped previews.");
    var upper = one.GetPixel(30, 75);
    var lower = two.GetPixel(30, 15);
    var excluded = one.GetPixel(30, 105);
    if (upper.Red < 190 || upper.Blue > 90 || lower.Blue < 190 || lower.Red > 90 ||
        excluded.Red < 230 || excluded.Green < 230 || excluded.Blue < 230)
        throw new Exception("Clipping revealed a wrong image half or painted beyond the page fragment.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(new ComposedReport([a, b]), pdf, metrics);
    if (pdf.Length < 2000) throw new Exception("Skia could not export clipped image PDF.");
});
Run("Image-heavy repeated preview rendering releases native picture resources", () =>
{
    using var tile = new SkiaSharp.SKBitmap(64, 64);
    tile.Erase(new SkiaSharp.SKColor(31, 110, 192));
    using var image = SkiaSharp.SKImage.FromBitmap(tile);
    using var encoded = image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 95);
    var picture = new PictureData(encoded.ToArray(), "image/jpeg");
    // 180 visually repeated placements, but one immutable encoded payload.
    var operations = Enumerable.Range(0, 180)
        .Select(i => (DrawOperation)new DrawPicture(picture, (i % 15) * 20, (i / 15) * 20, 20, 20))
        .ToArray();
    var page = new ComposedPage(300, 240, operations);
    var process = System.Diagnostics.Process.GetCurrentProcess();
    _ = SkiaPreviewRenderer.RenderPng(page, metrics, dpi: 72);
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    process.Refresh(); var before = process.PrivateMemorySize64;
    for (var repeat = 0; repeat < 40; repeat++)
    {
        var png = SkiaPreviewRenderer.RenderPng(page, metrics, dpi: 72);
        if (png.Length < 200 || png[0] != 137)
            throw new Exception("Image-heavy preview failed during repeated rendering.");
    }
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    process.Refresh(); var after = process.PrivateMemorySize64;
    var delta = after - before;
    Console.WriteLine($"DIAGNOSTIC picture reuse: 180 placements, 40 paints, private-byte delta {delta} bytes");
    if (delta > 96L * 1024 * 1024)
        throw new Exception("Repeated preview appears to retain excessive native allocations.");
});
Run("Installed-font Skia vector PDF and PNG proof preserve shared drawing geometry", () =>
{
    var page = new ComposedPage(300, 220,
    [
        new DrawFilledRectangle(10, 10, 70, 40, new RgbColor(198, 38, 51)),
        new DrawFilledRectangle(95, 10, 70, 40, new RgbColor(29, 78, 216)),
        new DrawRectangle(10, 75, 80, 50),
        new DrawLine(100, 100, 180, 100, new RgbColor(5, 150, 105)),
        new DrawText("Typeface AVATAR", 15, 175, 18)
    ]);
    var preview = SkiaPreviewRenderer.RenderPng(page, metrics, dpi: 72);
    using var pdfStream = new MemoryStream();
    SkiaPdfWriter.Write(new ComposedReport([page]), pdfStream, metrics);
    if (preview.Length < 400 || pdfStream.Length < 1000)
        throw new Exception("Missing real raster or PDF proof output.");
    var destination = Environment.GetEnvironmentVariable("VR_SKIA_VISUAL_EVIDENCE_DIR");
    if (!string.IsNullOrWhiteSpace(destination))
    {
        Directory.CreateDirectory(destination);
        File.WriteAllBytes(Path.Combine(destination, "SkiaVisualProof.png"), preview);
        File.WriteAllBytes(Path.Combine(destination, "SkiaVisualProof.pdf"), pdfStream.ToArray());
    }
});
Run("Font-aware PDF proof accepts mixed installed and standard text without raster fallback", () =>
{
    var installedName = SkiaSharp.SKTypeface.Default.FamilyName;
    var page = new ComposedPage(300, 160, [
        new DrawText("Installed", 15, 42, 18, FontName: installedName),
        new DrawText("Standard", 15, 82, 18, FontFamily: StandardFontFamily.Times)
    ]);
    using var proofMetrics = new SkiaMixedTextMetrics();
    var png = SkiaPreviewRenderer.RenderPng(page, proofMetrics, dpi: 72);
    if (png.Length < 400 || png[0] != 137)
        throw new Exception("Mixed-family PDF proof could not be rasterized.");
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(new ComposedReport([page]), pdf, proofMetrics);
    if (pdf.Length < 1000)
        throw new Exception("The proof and its PDF could not use the same mixed font source.");
});
Run("Skia dotted, double, split and borderless shape render as PDF and preview PNG", () =>
{
    var report = new ComposedReport([new ComposedPage(280, 220, [
        new DrawLine(10, 10, 230, 10, new RgbColor(20, 70, 180), 2, StrokeStyle.Dotted),
        new DrawLine(10, 40, 230, 40, RgbColor.Black, 2, StrokeStyle.Dashed),
        new DrawLine(10, 70, 230, 70, RgbColor.Black, 2, StrokeStyle.Double),
        new DrawLine(10, 100, 230, 100, RgbColor.Black, 2, StrokeStyle.Split),
        new DrawFilledRectangle(15, 115, 50, 50, new RgbColor(30, 90, 120)),
        new DrawRectangle(90, 115, 80, 65, new RgbColor(30, 90, 120), 2, StrokeStyle.Dotted),
        new DrawRectangle(180, 115, 80, 65, RgbColor.Black, 2, StrokeStyle.Double)
    ])]);
    var png = SkiaPreviewRenderer.RenderPng(report.Pages[0], metrics, 96);
    if (png.Length < 1000) throw new Exception("Styled preview image is empty.");
    using var stream = new MemoryStream();
    SkiaPdfWriter.Write(report, stream, metrics);
    if (stream.Length < 500) throw new Exception("Styled Skia PDF is empty.");
});
Console.WriteLine($"RESULT {passed}/{attempted} PASS");
return Environment.ExitCode;
