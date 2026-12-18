# TEKlocity Visual Reports

<img src="docs/assets/brand/visual-reports.png" alt="Visual Reports application icon" width="72">

**Developer-directed reporting for .NET 10**

Visual Reports is a developer-directed reporting engine for .NET 10. Your application supplies data, applies business rules, and explicitly selects which named sections to print. Visual Reports handles layout, pagination, charts, preview, PDF generation and Windows printing.

**Release Candidate — private production build qualified; release closure in progress. Not approved for public distribution.** Standalone product: **1.0.0**. SDK target: **1.0.0** (eight-package layout; native WinForms candidate pending). Historical SDK 1.1.0-preview.2 binaries remain privately qualified. The December 1 Windows installer was built and reviewed by the owner. The repository includes a subsequent attribution-only installer recipe correction; the updated installer has not yet been compiled. Enterprise reference integration, final distribution rights, signing, SDK accessibility and complete installation-lifecycle acceptance remain open. WebAssembly is a future enhancement, not part of this release.

## What you can build

- Application-controlled hierarchical reports, conditional sections and repeatable detail rows using `SetValue()` and `PrintSection()`.
- Reusable `.vr.json` report definitions, editable in the Avalonia Designer.
- Charts, pictures, formatted text and professional multi-page documents.
- In-process Avalonia and native WinForms preview controls; no reporting server or Designer installation required for SDK consumers.
- Headless PDF generation and direct Windows printing, with documented platform and rendering limitations.
- A Sample Dashboard with 17 demonstrations and a Designer Sample Gallery with 15, including Microsoft financial and U.S. economic reports based on frozen public JSON snapshots.

## Quick start from source

Install the .NET 10 SDK (see `global.json`), restore from an approved NuGet feed, and run these commands from the repository root:

```powershell
dotnet run --project samples/GettingStarted -c Release -- artifacts/examples/GettingStarted.pdf
dotnet run --project samples/PrintPreview -c Release
dotnet run --project src/VisualReports.Designer.Avalonia -c Release
```

The first example writes a PDF; the Dashboard and Designer open interactive applications. No print job is submitted merely by launching them. For native WinForms, use the Windows-only `VisualReports.WinForms.slnx` and `samples/EmbeddedWinFormsPreview`.

## Developer-directed execution

```csharp
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

var definition = new ReportDefinition("Greetings", new PageSettings(),
[
    new SectionDefinition("Detail", 30,
    [new TextField("Greeting", new FieldBounds(0, 2, 450, 24))])
]);
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
foreach (var person in new[] { "Ada", "Grace", "Barbara" })
{
    engine.SetValue("Detail", "Greeting", $"Hello, {person}!");
    engine.PrintSection("Detail");
}
using var output = File.Create("Greetings.pdf");
PdfWriter.Write(engine.Finish(), output);
```

See the complete [GettingStarted example](samples/GettingStarted/Program.cs) for the executable source. The application controls data and section order; the engine handles pagination.

## Repository guide

| Location | Purpose |
| --- | --- |
| `src/` | Core, Engine, Charts, PDF, Skia rendering, printing, Designer and native preview libraries |
| `samples/` | Executable tutorials, interactive Dashboard, independent SDK consumers and sample data |
| `tests/` | Executable regression harnesses |
| `docs/` | DocFX conceptual articles and API generation configuration |
| `installer/`, `windows/` | Windows setup and qualification/build tooling |
| `qualification/` | Selected private qualification source and instructions; not an end-user application |
| `engineering/` | Selected historical reference files, build-required legal inventories and verification scripts |

## Documentation and license

[Visual Reports documentation](https://teklocity.github.io/VisualReports/)

Start with [Getting Started](GETTING-STARTED.md), [execution model](docs/articles/execution-model.md), [sample gallery](docs/articles/sample-gallery.md), [documentation build](docs/articles/documentation-site.md) and [sample source](samples/README.md). The [SDK readme](README.SDK.md) describes the 1.0.0 SDK candidate and qualification status. Start with the [programming guide](docs/articles/programming-guide.md), [Designer manual](docs/articles/designer-manual.md) and [release status](docs/articles/release-status.md). Historical preview.1 examples are not the current onboarding path.

Apache License 2.0 has been selected for TEKlocity-authored code. See [LICENSE](LICENSE), [NOTICE](NOTICE) and [third-party notices](third_party/THIRD-PARTY-NOTICES.md). Raw public-data snapshots have separate attribution and reuse terms. See [data attribution](samples/data/real-world/ATTRIBUTION.md). See the [vendor notice supplement](third_party/VENDOR-NOTICE-SUPPLEMENT.md) for the next installer attribution delta. Brand rights, third-party redistribution and public release approval remain separate gates. Do not publish to GitHub Pages or NuGet.org from this private review candidate.

![Actual Sample Dashboard](docs/assets/dashboard.png)

[Financial example PDF](docs/assets/microsoft-financial.pdf) · [Economic example PDF](docs/assets/us-economic.pdf)
