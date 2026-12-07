# Visual Reports SDK 1.0.0

The eight `TEKlocity.VisualReports.*` packages form a library-first .NET 10 SDK. All packages below are **1.0.0**. Product and SDK versions are aligned. The seven portable 1.0.0 candidates have passed offline Linux package and independent consumer checks. Native WinForms packaging and final eight-package qualification remain pending. The historical eight 1.1.0-preview.2 packages remain frozen. They are not published to NuGet.org, not signed for release, and not authorized for redistribution.

| Package suffix | Role |
|---|---|
| Core | Definitions, field values, serialization |
| Charts | Layout and data visualization |
| Engine | Developer-directed composition and page storage |
| Pdf | Portable Standard-14 vector PDF |
| Rendering.Skia | Rendering and installed-font path |
| Printing.Windows | Native Windows printing (runtime Windows only) |
| Preview.Avalonia | Native embedded UserControl and Window |
| Preview.WinForms | Native Windows Forms UserControl and Form (`net10.0-windows`) |

## Consume the exact private candidate binaries

Once all eight candidates are built and qualified, obtain the eight exact packages and their SHA-256 manifest through the private distribution channel. For portable private review, use the seven-package candidate feed and matching locks; do not mix it with the historical feed. Create a local feed outside the repository, verify all hashes and use an approved third-party feed. The examples below use placeholders for actual directories/feeds. Do not publish packages or replace an existing version with different bytes.

Copy `NuGet.Private.Config.example` from the repository to a local configuration file and replace the private feed placeholder with the verified local path. Adjust the third-party source only to an approved source. The mapping reserves private IDs for the local feed.

```powershell
dotnet restore samples/NuGetSdkHeadlessStable/NuGetSdkHeadless.csproj --locked-mode --configfile '<path-to-private-NuGet.Config>'
dotnet run --project samples/NuGetSdkHeadlessStable/NuGetSdkHeadless.csproj -c Release --no-restore -- artifacts/sdk.pdf
```

For Avalonia use the portable candidate feed. For WinForms wait for the eighth candidate and its matching generated lock. The corresponding sample directories are `samples/NuGetAvaloniaPreviewStable` and `samples/NuGetWinFormsStable` respectively; both pin the 1.0.0 candidate SDK and contain no Visual Reports source references. WinForms requires WindowsDesktop and an STA UI thread. Avalonia requires a compatible host and desktop theme. A standalone Designer installation is not required. See [SDK integration](docs/articles/private-nuget-sdk.md), [Avalonia](docs/articles/embedded-avalonia-preview.md), [WinForms](docs/articles/embedded-winforms-preview.md) and [resource ownership](docs/articles/host-lifecycle.md).

Old preview.1 samples are retained for historical compatibility reference, not the current SDK onboarding path. Current dependency locks must not be weakened or manually rewritten. Public API and full platform qualification boundaries are described in [release status](docs/articles/release-status.md). Package signing and public publication remain separate owner decisions.
