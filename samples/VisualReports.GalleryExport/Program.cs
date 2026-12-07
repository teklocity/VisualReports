using VisualReports.Core;
using VisualReports.Pdf;
using VisualReports.Samples;

// Explicit new mode only: no implicit export on Dashboard/Preview launch.
if (args.Length > 0 && args[0] == "--public-data")
{
    if (args.Length != 3) throw new ArgumentException("--public-data <public-microsoft|public-economy> <new-output-folder>");
    var sample = PublicDataShowcase.All.Single(s => s.Id == args[1]);
    var output = Path.GetFullPath(args[2]);
    if (Directory.Exists(output)) throw new IOException("Choose a new output folder to preserve previous evidence.");
    var json = DefinitionJson.ToJson(sample.Definition);
    VisualReports.Engine.ComposedReport report;
    try { report = sample.Run(DefinitionJson.FromJson(json)); } // validate data before creating any output
    catch (Exception ex) when (ex is InvalidDataException or IOException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException)
    {
        Console.Error.WriteLine($"Public-data export blocked: {ex.Message}");
        Environment.ExitCode = 2;
        return;
    }
    var bytes = PdfWriter.ToBytes(report);
    Directory.CreateDirectory(output);
    File.WriteAllText(Path.Combine(output, sample.Id + ".vr.json"), json);
    File.WriteAllBytes(Path.Combine(output, sample.Id + ".pdf"), bytes);
    Console.WriteLine($"{sample.Id}: {report.Pages.Count} page(s), {bytes.Length} PDF bytes");
    return;
}

// These reports are executable examples of application-directed section orchestration,
// not copies or automatic conversions of original VB6 .vrd definitions.
var destination = args.Length == 1 ? args[0] : "gallery-output";
Directory.CreateDirectory(destination);
foreach (var example in SampleCatalog.All)
{
    var definitionJson = DefinitionJson.ToJson(example.Definition);
    var recovered = DefinitionJson.FromJson(definitionJson);
    File.WriteAllText(Path.Combine(destination, example.Id + ".vr.json"), definitionJson);
    var composed = example.Run(recovered);
    var pdf = PdfWriter.ToBytes(composed);
    File.WriteAllBytes(Path.Combine(destination, example.Id + ".pdf"), pdf);
    Console.WriteLine($"{example.Id}: {composed.Pages.Count} page(s), {pdf.Length} PDF bytes");
}
