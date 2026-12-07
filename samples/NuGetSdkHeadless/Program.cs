using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Printing.Windows;

// Independent compiled-NuGet-only demonstration: no source references, Designer,
// database access, preview window, Archy dependency or installation required.
if (args.SequenceEqual(["--list-printers"]))
{
    if (!OperatingSystem.IsWindows())
    {
        Console.WriteLine("Windows printing unavailable on this OS; no job submitted.");
        return;
    }
    foreach (var printer in InstalledPrinterCatalog.GetInstalledPrinters())
        Console.WriteLine(printer.Name);
    return;
}
var printRequested = args.Length == 3 && args[0] == "--print" && args[2] == "--confirm";
if (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal) && !printRequested)
{
    Console.Error.WriteLine("Unknown command. To print, specify --print <exact-printer-name> --confirm. No job submitted.");
    Environment.ExitCode = 2;
    return;
}
var output = args.Length > 0 && !printRequested ? args[0] : Path.Combine("artifacts", "sdk-consumer.pdf");
var definition = new ReportDefinition("SDK integration proof", new PageSettings(612, 792, 48, 48, 48, 48),
[
    new SectionDefinition("Heading", 45,
    [new TextField("Title", new FieldBounds(0, 2, 470, 30), 17, Bold: true)]),
    new SectionDefinition("Detail", 33,
    [new TextField("Name", new FieldBounds(0, 0, 470, 25), 11)]),
    new SectionDefinition("Chart", 214,
    [new ChartField("Progress", new FieldBounds(0, 0, 490, 200), ChartKind.Bar)])
]);
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
execution.SetValue("Heading", "Title", "TEKlocity Visual Reports SDK");
execution.PrintSection("Heading");
foreach (var name in new[] { "Ada", "Grace", "Barbara" })
{
    execution.SetValue("Detail", "Name", "Customer: " + name);
    execution.PrintSection("Detail");
}
execution.SetValue("Chart", "Progress", new ChartSeriesData(["Q1", "Q2", "Q3"],
    [new ChartSeries("Revenue", [12, 22, 35]), new ChartSeries("Retention", [30, 34, 42])]));
execution.PrintSection("Chart");
var composed = execution.Finish();
if (composed.Pages.Count == 0) throw new InvalidOperationException("SDK produced no report pages.");
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output)) PdfWriter.Write(composed, stream);
using (var stream = File.OpenRead(output))
{
    Span<byte> pdfHeader = stackalloc byte[5];
    if (stream.Read(pdfHeader) != 5 || !pdfHeader.SequenceEqual("%PDF-"u8))
        throw new InvalidDataException("NuGet consumer did not produce a PDF.");
}
Console.WriteLine($"PASS NuGet-only SetValue/PrintSection, charts and PDF; pages={composed.Pages.Count}; file={Path.GetFullPath(output)}");
if (printRequested)
{
    if (!OperatingSystem.IsWindows())
        throw new PlatformNotSupportedException("Printing requires native Windows. No job submitted.");
    var requested = args[1];
    if (!InstalledPrinterCatalog.GetInstalledPrinters().Any(p =>
            p.Name.Equals(requested, StringComparison.OrdinalIgnoreCase)))
        throw new InvalidOperationException($"Printer '{requested}' not found; no job submitted.");
    var pages = PrintPagePlan.Create(composed.Pages.Count, false, 1, composed.Pages.Count);
    using var job = WindowsPrinterService.CreateForPrinter(requested, pages,
        "Visual Reports private SDK sample");
    job.Print(composed, CancellationToken.None);
    Console.WriteLine("Submitted small sample to explicitly selected Windows queue; inspect output.");
}
