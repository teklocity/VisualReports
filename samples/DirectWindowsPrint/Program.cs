using VisualReports.Printing.Windows;
using VisualReports.Samples;

// A developer-hosted direct-print example. Unlike the Sample Dashboard, this does
// NOT open Preview, export a PDF, or execute the report a second time.
// Printing is deliberately opt-in: explicit printer, sample and --confirm required.
if (args.Length == 0 || args.SequenceEqual(["--help"]))
{
    Console.WriteLine("Visual Reports direct Windows print example");
    Console.WriteLine("  --list-printers");
    Console.WriteLine("  --print <exact-printer-name> <sample-id> --confirm");
    Console.WriteLine("Example: --print \"Office Printer\" overview --confirm");
    Console.WriteLine("The job goes directly to the named Windows queue; no Preview or PDF is opened.");
    return 0;
}
if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("Direct Windows printing requires Windows. No job was submitted.");
    return 2;
}
if (args.SequenceEqual(["--list-printers"]))
{
    foreach (var printer in InstalledPrinterCatalog.GetInstalledPrinters())
        Console.WriteLine(printer);
    return 0;
}
if (args.Length != 4 || args[0] != "--print" || args[3] != "--confirm")
{
    Console.Error.WriteLine("Expected --print <exact-printer-name> <sample-id> --confirm. No job was submitted.");
    return 2;
}
var printerName = args[1];
var sampleId = args[2];
var sample = SampleCatalog.All.FirstOrDefault(s =>
    s.Id.Equals(sampleId, StringComparison.OrdinalIgnoreCase));
if (sample is null)
{
    Console.Error.WriteLine($"Unknown sample '{sampleId}'. No job was submitted. IDs: " +
        string.Join(", ", SampleCatalog.All.Select(s => s.Id)));
    return 2;
}
var printers = InstalledPrinterCatalog.GetInstalledPrinters();
if (!printers.Any(p => p.Name.Equals(printerName, StringComparison.OrdinalIgnoreCase)))
{
    Console.Error.WriteLine($"Printer '{printerName}' is not installed. No job was submitted.");
    return 2;
}
// This path intentionally does not call SampleCase.Run() or materialize a ComposedReport.
// The host controls SetValue/PrintSection while each completed page is spooled
// synchronously, providing backpressure and avoiding a full-report memory cache.
Console.WriteLine($"Streaming '{sample.Title}' directly to '{printerName}' (one copy, all pages).");
try
{
    // The sample knows its runnable scenarios are short. Declare the 100-page
    // safety ceiling for the Microsoft virtual queue only; physical queues stay
    // unbounded by default. Renamed PDF queues safely refuse an unbounded job.
    using var job = WindowsPrinterService.CreateStreamingForPrinter(
        printerName, $"Visual Reports - {sample.Title}",
        maximumPages: string.Equals(printerName, "Microsoft Print to PDF",
            StringComparison.OrdinalIgnoreCase) ? 100 : null);
    var pages = sample.RunTo(job);
    job.Complete();
    Console.WriteLine($"Submitted {pages} page(s) without creating a full in-memory report or Preview.");
    Console.WriteLine("Inspect printed/PDF output before accepting.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Direct printing failed: " + ex.Message);
    return 1;
}
