> **Historical engineering record only.** Do not use its version, commands or pending qualification statements as current instructions. See the repository `README.SDK.md` and `docs/articles/release-status.md` for the current eight-package preview.2 baseline.

# Independent NuGet SDK consumer (.NET 10, no Visual Reports source project references)

This source-only example references **private `.nupkg` files** for `TEKlocity.VisualReports.Engine`, `Pdf`, `Rendering.Skia`, and `Printing.Windows`. It explicitly uses `SetValue()` and `PrintSection()`, creates a multi-series chart, and exports/validates a PDF. It does not need Visual Reports Designer, its installer, or any TEKlocity host application.

After the six private packages are produced, place them in a local feed. Using the .NET 10 SDK:

```bash
dotnet restore NuGetSdkHeadless.csproj --source /path/to/private-feed
dotnet run --project NuGetSdkHeadless.csproj -c Release --no-restore -- /path/to/sdk-consumer.pdf
```

The private feed needs access to transitive external dependencies (e.g., an additional pinned trusted feed/cached packages for SkiaSharp). For an **offline** validation use a NuGet.config listing both the private SDK feed and the provided third-party package cache. Never add project references to make the consumer build pass. The Skia backend reference demonstrates dependency resolution; this sample uses the existing standard-font `PdfWriter` for deterministic output. Experimental Skia-PDF requires installed fonts and separate fidelity qualification.

For optional native Windows printing only, use `dotnet run -- --list-printers`; then `dotnet run -- --print "Exact Printer Name" --confirm` to submit the **small** report to the explicitly named queue. Never run this on a production printer without reviewing the destination. These commands are *not yet Windows accepted*. This sample has no printer dialog and prints only with the explicit confirmation switch.

Windows-only **interactive Preview** examples are separate, **unqualified** SDK increments. Do not claim this headless example proves Windows printing, native UI, or Skia GPU backends.
