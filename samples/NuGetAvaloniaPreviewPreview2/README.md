> **Historical preview.2 qualification record only.** The current SDK target is 1.0.0. Do not use these package references or locks with the new candidate. See [SDK guide](../../README.SDK.md).

# Independent NuGetAvaloniaPreviewPreview2 consumer — private preview.2

This example references compiled SDK packages only. Restore using the exact eight-package feed (only required dependencies are loaded), verified SHA-256 fingerprints and approved third-party feeds. The committed lock belongs to the qualified package bytes.

```powershell
dotnet restore samples/NuGetAvaloniaPreviewPreview2/VisualReports.Example.NuGetAvaloniaPreview.csproj --locked-mode --configfile '<path-to-private-NuGet.Config>'
dotnet run --project samples/NuGetAvaloniaPreviewPreview2/VisualReports.Example.NuGetAvaloniaPreview.csproj -c Release --no-restore
```

See [SDK guide](../../README.SDK.md) for platform and release boundaries. The GUI sample requires a desktop session. No public publication or automatic physical printing is authorized.
