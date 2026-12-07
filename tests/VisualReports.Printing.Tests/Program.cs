using SkiaSharp;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Printing.Windows;
using VisualReports.Rendering.Skia;
using VisualReports.Samples;

var total = 0;
void Test(string name, Action assertion)
{
    try { assertion(); total++; Console.WriteLine($"PASS {name}"); }
    catch (Exception e) { Console.Error.WriteLine($"FAIL {name}: {e}"); Environment.ExitCode = 1; }
}
void Check(bool result) { if (!result) throw new InvalidOperationException("Incorrect result."); }
void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
var page = new ComposedPage(612, 792, [
    new DrawText("Print directly from preview", 48, 70, 14),
    new DrawLine(48, 85, 500, 85, new RgbColor(20, 45, 100), 2, StrokeStyle.Dotted),
    new DrawRectangle(48, 100, 200, 60, new RgbColor(220, 45, 20), 2, StrokeStyle.Double),
    new DrawFilledRectangle(50, 175, 100, 35, new RgbColor(10, 120, 190))
]);
Test("Streaming printer API refuses non-Windows hosts without spooling", () =>
{
    if (!OperatingSystem.IsWindows())
        Reject<PlatformNotSupportedException>(() => WindowsPrinterService.CreateStreamingForPrinter(
            "A nonexistent printer", "No printer job"));
});
Test("Native CreateStreaming refuses known unsafe PDF queue before spooler lookup", () =>
{
    if (OperatingSystem.IsWindows())
        Reject<InvalidOperationException>(() => WindowsPrinterService.CreateStreamingForPrinter(
            "Microsoft Print to PDF", "Never spool unsafe report"));
});
Test("All pages plan uses each composed page once", () =>
    Check(PrintPagePlan.Create(5, false, 2, 2).PageIndices().SequenceEqual(new[] { 0, 1, 2, 3, 4 })));
Test("Current-page plan starts and ends on displayed page", () =>
    Check(PrintPagePlan.Create(5, true, 3, 3).PageIndices().SequenceEqual(new[] { 2 })));
Test("Inclusive page-range plan does not duplicate a page", () =>
    Check(PrintPagePlan.Create(5, true, 2, 4).PageIndices().SequenceEqual(new[] { 1, 2, 3 })));
Test("Invalid/out-of-bounds page selections are refused", () =>
{
    Reject<ArgumentOutOfRangeException>(() => PrintPagePlan.Create(5, true, 0, 3));
    Reject<ArgumentOutOfRangeException>(() => PrintPagePlan.Create(5, true, 4, 3));
    Reject<ArgumentOutOfRangeException>(() => PrintPagePlan.Create(5, true, 2, 6));
    Reject<ArgumentOutOfRangeException>(() => PrintPagePlan.Create(0, false, 1, 1));
    Reject<ArgumentOutOfRangeException>(() => PrintPagePlan.Create(65536, false, 1, 1));
});
Test("Letter physical page origin compensates for printer hard margins", () =>
{
    var layout = PrinterPageGeometry.Create(page, 600, 600, 5100, 6600, 150, 125);
    Check(layout == new PrinterPageGeometry(-150, -125, 5100, 6600));
});
Test("A4/landscape mismatch is refused before spool begins", () =>
{
    Reject<InvalidOperationException>(() => PrinterPageGeometry.Create(page, 600, 600, 4960, 7015, 0, 0));
    Reject<InvalidOperationException>(() => PrinterPageGeometry.Create(page, 600, 600, 6600, 5100, 0, 0));
});
Test("Driver paper measurement tolerates small rounding", () =>
    Check(PrinterPageGeometry.Create(page, 600, 600, 5098, 6595, 50, 50).DestinationWidth == 5100));
Test("Printer pixel surface is opaque BGRA with expected size", () =>
{
    using var bitmap = SkiaPrinterRasterizer.Render(page);
    Check(bitmap.Width == 2550 && bitmap.Height == 3300 && bitmap.ColorType == SKColorType.Bgra8888 &&
        bitmap.RowBytes == bitmap.Width * 4 && bitmap.GetPixels() != 0);
});
Test("Print raster preserves drawing colors and opaque background", () =>
{
    using var bitmap = SkiaPrinterRasterizer.Render(page);
    var blue = bitmap.GetPixel(checked((int)(60 * 300 / 72.0)), checked((int)(185 * 300 / 72.0)));
    var white = bitmap.GetPixel(20, 20);
    Check(blue.Red == 10 && blue.Green == 120 && blue.Blue == 190 && blue.Alpha == 255 &&
        white.Red == 255 && white.Green == 255 && white.Blue == 255 && white.Alpha == 255);
});
Test("Unsupported glyph fails printer preflight", () =>
{
    using var metrics = new SkiaMixedTextMetrics();
    var bad = page with { Operations = [new DrawText("مرحبا", 20, 40, 11)] };
    Reject<NotSupportedException>(() => SkiaPrinterRasterizer.Validate(bad, metrics));
});
Test("Oversized printer raster is rejected without allocation", () =>
    Reject<ArgumentOutOfRangeException>(() => SkiaPrinterRasterizer.Render(page with { Width = 2000, Height = 2000 })));
Test("Explicit printer DEVNAMES initializes UTF-16 offsets", () =>
{
    var data = WindowsPrinterService.BuildDeviceNamesData("Office \u00c9tage Printer", "WSD-0099");
    int word(int index) => BitConverter.ToUInt16(data.AsSpan(index * 2, 2));
    string at(int offset) => System.Text.Encoding.Unicode.GetString(data, offset * 2, data.Length - offset * 2).Split('\0')[0];
    Check(word(0) == 4 && word(1) == 13 && word(2) == 13 + "Office \u00c9tage Printer".Length + 1 && word(3) == 0);
    Check(at(word(0)) == "winspool" && at(word(1)) == "Office \u00c9tage Printer" && at(word(2)) == "WSD-0099");
});
Test("Explicit printer DEVNAMES rejects invalid input", () =>
{
    Reject<ArgumentException>(() => WindowsPrinterService.BuildDeviceNamesData("", "WSD"));
    Reject<ArgumentOutOfRangeException>(() => WindowsPrinterService.BuildDeviceNamesData(new string('X', 65535), "WSD"));
});
Test("Installed printer catalog doesn't invent printers", () =>
{
    Check(new InstalledPrinter("Office Printer", true).ToString() == "Office Printer (default)");
    if (!OperatingSystem.IsWindows())
        Reject<PlatformNotSupportedException>(() => InstalledPrinterCatalog.GetInstalledPrinters());
});
Test("Print settings validate copies independently of Windows drivers", () =>
{
    WindowsPrinterService.ValidateCopies(1);
    WindowsPrinterService.ValidateCopies(99);
    Reject<ArgumentOutOfRangeException>(() => WindowsPrinterService.ValidateCopies(0));
    Reject<ArgumentOutOfRangeException>(() => WindowsPrinterService.ValidateCopies(100));
});
Test("Large Microsoft Print to PDF raster jobs fail before opening the spooler", () =>
{
    var thousands = PrintPagePlan.Create(5_000, false, 1, 5_000);
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidatePrintDestinationWorkload(
        "Microsoft Print to PDF", thousands, 1));
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidatePrintDestinationWorkload(
        "microsoft print to pdf", PrintPagePlan.Create(500, false, 1, 500), 1));
    // A short page range from a large disk-backed report remains printable.
    WindowsPrinterService.ValidatePrintDestinationWorkload("Microsoft Print to PDF",
        PrintPagePlan.Create(5_000, true, 5, 10), 1);
    WindowsPrinterService.ValidatePrintDestinationWorkload("Microsoft Print to PDF",
        PrintPagePlan.Create(100, false, 1, 100), 1);
});
Test("PDF raster workload limit accounts for copies but never restricts physical queues", () =>
{
    var selected = PrintPagePlan.Create(5_000, true, 1, 60);
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidatePrintDestinationWorkload(
        "Microsoft Print to PDF", selected, 2));
    WindowsPrinterService.ValidatePrintDestinationWorkload("Physical LaserJet", selected, 2);
    WindowsPrinterService.ValidatePrintDestinationWorkload("Physical LaserJet",
        PrintPagePlan.Create(5_000, false, 1, 5_000), 1);
});
Test("PDF raster workload guard rejects invalid selection before driver calls", () =>
{
    var pages = PrintPagePlan.Create(5, false, 1, 5);
    Reject<ArgumentException>(() => WindowsPrinterService.ValidatePrintDestinationWorkload("", pages, 1));
    Reject<ArgumentOutOfRangeException>(() => WindowsPrinterService.ValidatePrintDestinationWorkload(
        "Microsoft Print to PDF", pages, 0));
});
Test("Direct streaming refuses unbounded Microsoft Print to PDF before device creation", () =>
{
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload(
        "Microsoft Print to PDF", null));
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload(
        "microsoft print to pdf", 101));
    WindowsPrinterService.ValidateStreamingDestinationWorkload("Microsoft Print to PDF", 1);
    WindowsPrinterService.ValidateStreamingDestinationWorkload("Microsoft Print to PDF", 100);
});
Test("Renamed Microsoft PDF printer driver cannot bypass direct or replayable guard", () =>
{
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload(
        "Renamed virtual office queue", null, "Microsoft Print To PDF"));
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload(
        "Renamed virtual office queue", 5000, "Microsoft Print To PDF"));
    WindowsPrinterService.ValidateStreamingDestinationWorkload("Renamed virtual office queue", 100, "Microsoft Print To PDF");
    Reject<InvalidOperationException>(() => WindowsPrinterService.ValidatePrintDestinationWorkload(
        "Renamed virtual office queue", PrintPagePlan.Create(5000, false, 1, 5000), 1, "Microsoft Print To PDF"));
});
Test("Direct physical printing has no global page-count ceiling", () =>
{
    WindowsPrinterService.ValidateStreamingDestinationWorkload("Physical Office LaserJet", null, "Generic PCL Driver");
    WindowsPrinterService.ValidateStreamingDestinationWorkload("Physical Office LaserJet", 15000, "Generic PCL Driver");
    WindowsPrinterService.ValidatePrintDestinationWorkload("Physical Office LaserJet",
        PrintPagePlan.Create(5000, false, 1, 5000), 1, "Generic PCL Driver");
});
Test("Direct stream bounds reject invalid maximum before printer work", () =>
{
    Reject<ArgumentException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload("", null));
    Reject<ArgumentOutOfRangeException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload(
        "Physical Office LaserJet", 0));
    Reject<ArgumentOutOfRangeException>(() => WindowsPrinterService.ValidateStreamingDestinationWorkload(
        "Microsoft Print to PDF", -1));
});
Test("Driver DEVMODE preferences are queue-bound and defensively copied", () =>
{
    var mode = new byte[96];
    BitConverter.TryWriteBytes(mode.AsSpan(68, 2), (ushort)96); // dmSize
    BitConverter.TryWriteBytes(mode.AsSpan(70, 2), (ushort)0);  // dmDriverExtra
    BitConverter.TryWriteBytes(mode.AsSpan(72, 4), 0x1003u);   // orientation, paper, duplex
    BitConverter.TryWriteBytes(mode.AsSpan(76, 2), (short)2);  // landscape
    BitConverter.TryWriteBytes(mode.AsSpan(78, 2), (short)9);  // A4
    BitConverter.TryWriteBytes(mode.AsSpan(94, 2), (short)2);  // long-edge duplex
    var choice = new WindowsPrinterPreferences("Physical Queue", mode);
    mode[76] = 1; // caller cannot mutate selected job after construction
    Check(choice.Summary.Contains("Landscape", StringComparison.Ordinal) &&
          choice.Summary.Contains("A4", StringComparison.Ordinal) &&
          choice.Summary.Contains("Duplex", StringComparison.Ordinal));
    var clone = choice.CopyDeviceModeForPrinter("Physical Queue");
    clone[76] = 0;
    Check(choice.CopyDeviceModeForPrinter("Physical Queue")[76] == 2);
    Reject<ArgumentException>(() => choice.CopyDeviceModeForPrinter("Other Queue"));
    var modeWithDriverCopies = choice.CopyDeviceModeForPrinter("Physical Queue");
    BitConverter.TryWriteBytes(modeWithDriverCopies.AsSpan(72, 4), 0x1103u); // dmCopies
    BitConverter.TryWriteBytes(modeWithDriverCopies.AsSpan(86, 2), (short)3);
    WindowsPrinterPreferencesService.NormalizeDriverCopies(modeWithDriverCopies);
    Check(BitConverter.ToInt16(modeWithDriverCopies, 86) == 1);
});
Test("Malformed per-job driver mode fails validation", () =>
{
    Reject<ArgumentException>(() => WindowsPrinterPreferencesService.ValidateDeviceMode(new byte[80]));
    var tooShort = new byte[96];
    BitConverter.TryWriteBytes(tooShort.AsSpan(68, 2), (ushort)96);
    BitConverter.TryWriteBytes(tooShort.AsSpan(70, 2), (ushort)3); // totals do not match
    Reject<ArgumentException>(() => WindowsPrinterPreferencesService.ValidateDeviceMode(tooShort));
});
Test("Native printer preferences refuse non-Windows without invoking driver UI", () =>
{
    if (!OperatingSystem.IsWindows())
        Reject<PlatformNotSupportedException>(() =>
            WindowsPrinterPreferencesService.ShowPreferencesAsync("Printer"));
});
Test("Selected-queue printing rejects unsupported platform without opening UI", () =>
{
    if (!OperatingSystem.IsWindows())
        Reject<PlatformNotSupportedException>(() => WindowsPrinterService.CreateForPrinter(
            "Microsoft Print to PDF", PrintPagePlan.Create(1, false, 1, 1), "Probe"));
});
Test("Physical printing never claims to run on Linux", () =>
{
    if (!OperatingSystem.IsWindows())
        Reject<PlatformNotSupportedException>(() => WindowsPrinterService.ShowDialog(0, 1, 1, false, "Test"));
});

// Production qualification: verify the exact composed pages (not separately executed
// sample logic) are accepted by Preview, the Windows printer raster path and vector PDF.
// This is intentionally a *virtual* printer-raster test; it cannot validate a Windows
// driver's selection, scaling, hard margins, spooler, or physical paper output.
Test("Northwind management page combines aggregates and charts for output qualification", () =>
{
    var sample = SampleCatalog.All.Single(s => s.Id == "overview");
    var report = sample.Run();
    Check(report.Pages.Count == 1);
    var ops = report.Pages[0].Operations;
    Check(ops.OfType<DrawText>().Any(t => t.Text.Contains("SALES", StringComparison.OrdinalIgnoreCase)));
    Check(ops.OfType<DrawFilledRectangle>().Any());
    Check(ops.OfType<DrawFilledPolygon>().Any());
});
Test("Northwind portrait sample includes real image drawing operations", () =>
{
    var report = SampleCatalog.All.Single(s => s.Id == "picture").Run();
    Check(report.Pages.Count > 0 && report.Pages.SelectMany(p => p.Operations).OfType<DrawPicture>().Count() >= 5);
});
Test("Northwind report composition is not repeated for different output destinations", () =>
{
    var report = SampleCatalog.All.Single(s => s.Id == "overview").Run();
    var ops = report.Pages.Select(p => p.Operations.Count).ToArray();
    using var mixed = new SkiaMixedTextMetrics();
    using var pdf = new MemoryStream();
    SkiaPdfWriter.Write(report, pdf, mixed);
    foreach (var p in report.Pages)
    {
        _ = SkiaPreviewRenderer.RenderPng(p, mixed, 72);
        using var bitmap = SkiaPrinterRasterizer.Render(p, 72);
        Check(bitmap.GetPixels() != 0);
    }
    Check(pdf.Length > 1000);
    Check(report.Pages.Select(p => p.Operations.Count).SequenceEqual(ops));
});
Test("Preview PNG and printer raster agree for composed Northwind pages at 72 DPI", () =>
{
    var suite = new[] { "overview", "picture", "strokes", "invoice" };
    var evidenceRoot = Environment.GetEnvironmentVariable("VR_PRINT_PARITY_EVIDENCE_DIR");
    using var mixed = new SkiaMixedTextMetrics();
    foreach (var id in suite)
    {
        var report = SampleCatalog.All.Single(s => s.Id == id).Run();
        if (!string.IsNullOrWhiteSpace(evidenceRoot))
        {
            Directory.CreateDirectory(evidenceRoot);
            using var pdf = new MemoryStream();
            SkiaPdfWriter.Write(report, pdf, mixed);
            File.WriteAllBytes(Path.Combine(evidenceRoot, id + ".pdf"), pdf.ToArray());
        }
        foreach (var (composed, pageIndex) in report.Pages.Select((p, i) => (p, i)))
        {
            var previewBytes = SkiaPreviewRenderer.RenderPng(composed, mixed, 72);
            using var preview = SKBitmap.Decode(previewBytes)
                ?? throw new InvalidOperationException("Unable to decode Preview PNG");
            using var printer = SkiaPrinterRasterizer.Render(composed, 72);
            Check(preview.Width == printer.Width && preview.Height == printer.Height);
            var sampled = 0;
            var mismatched = 0;
            var visible = 0;
            // Compare RGB channels, not pixel format/alpha; printer BGRA and Preview
            // PNG use different Skia surface formats. Strided probes reduce test cost.
            for (var y = 0; y < preview.Height; y += 3)
            for (var x = 0; x < preview.Width; x += 3)
            {
                var a = preview.GetPixel(x, y);
                var b = printer.GetPixel(x, y);
                sampled++;
                if (a.Red < 240 || a.Green < 240 || a.Blue < 240) visible++;
                if (Math.Max(Math.Max(Math.Abs(a.Red - b.Red), Math.Abs(a.Green - b.Green)),
                    Math.Abs(a.Blue - b.Blue)) > 4) mismatched++;
            }
            if (visible < 25 || mismatched > Math.Max(12, sampled / 200))
                throw new InvalidOperationException($"{id} page {pageIndex + 1}: " +
                    $"nonwhite={visible}, mismatches={mismatched}/{sampled} " +
                    "between Preview and printer raster.");
            Console.WriteLine($"PARITY {id} page {pageIndex + 1}: " +
                $"{mismatched}/{sampled} sampled pixels differ beyond tolerance");
            if (!string.IsNullOrWhiteSpace(evidenceRoot))
            {
                File.WriteAllBytes(Path.Combine(evidenceRoot, $"{id}-p{pageIndex+1}-preview.png"), previewBytes);
                using var encoded = printer.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(Path.Combine(evidenceRoot, $"{id}-p{pageIndex+1}-printer-raster.png"), encoded.ToArray());
            }
        }
    }
});

Console.WriteLine($"Printer tests passed: {total}");
