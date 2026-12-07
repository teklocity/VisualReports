# Install and integrate the private SDK

The eight SDK components target version **1.0.0**. Seven portable candidates passed offline Linux package/consumer qualification; native WinForms packaging and final eight-package qualification are pending. The historical eight-package 1.1.0-preview.2 feed remains unchanged. Choose the smallest dependency set for your application; the NuGet graph supplies shared components. No source checkout or standalone application installation is required by a binary consumer.

| Package (prefix `TEKlocity.VisualReports.`) | Target | Purpose |
|---|---|---|
| Core | net10.0 | Definitions and field values |
| Charts | net10.0 | Chart layouts |
| Engine | net10.0 | Composition and page storage |
| Pdf | net10.0 | Direct PDF writer |
| Rendering.Skia | net10.0 | Skia rendering and optional installed fonts |
| Printing.Windows | net10.0 | Windows-only runtime printer services |
| Preview.Avalonia | net10.0 | Native Avalonia control and standalone window |
| Preview.WinForms | net10.0-windows | Native Windows Forms control and standalone form |

The seven-package portable candidate feed is available for private review with exact NuGet-generated locks. The complete eight-package 1.0.0 feed is not yet available. Verify the eight package hashes with the supplied manifest. Do not source private package IDs from a public feed; use package source mapping or an approved isolated feed configuration. Restore exact package versions and keep the generated lock. `NU1403` indicates a package content mismatch; investigate rather than editing hashes. Private packages are unsigned by design; verify their exact manifest, not by relaxing third-party signature requirements. See [troubleshooting](troubleshooting.md).

```xml
<ItemGroup>
  <PackageReference Include="TEKlocity.VisualReports.Engine" Version="[1.0.0]" />
  <PackageReference Include="TEKlocity.VisualReports.Pdf" Version="[1.0.0]" />
</ItemGroup>
```

From the repository root, with the approved feeds supplied:

Copy `NuGet.Private.Config.example` from the repository to a local configuration file and replace the private feed placeholder with the verified local path. Adjust the third-party source only to an approved source. The mapping reserves private IDs for the local feed.

```powershell
dotnet restore samples/NuGetSdkHeadlessStable/NuGetSdkHeadless.csproj --locked-mode --configfile '<path-to-private-NuGet.Config>'
dotnet run --project samples/NuGetSdkHeadlessStable/NuGetSdkHeadless.csproj -c Release --no-restore -- artifacts/sdk.pdf
```

For GUI hosts use (native WinForms requires the eighth candidate and its matching lock first) `samples/NuGetAvaloniaPreviewStable` or `samples/NuGetWinFormsStable`. Both have exact 1.0.0 references and no `ProjectReference`. Restore the relevant project with its matching candidate lock (not the historical graph baseline); on Windows use the WinForms consumer. Run on a desktop session. See [Avalonia integration](embedded-avalonia-preview.md), [WinForms integration](embedded-winforms-preview.md), and [ownership contracts](host-lifecycle.md).

The Skia package declares Windows/Linux/macOS native assets at 3.119.4; the declaration is not proof of macOS runtime support. Package restore is not the same as release clearance. Build and verify fresh CI packages only in a disposable private feed; never overwrite the qualified package files under the same version. See [release status](release-status.md).
