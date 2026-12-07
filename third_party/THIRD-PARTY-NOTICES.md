# Third-party notices — Visual Reports v1.0

This notice accompanies the **private release candidate**. It is based on the package metadata of the supplied November 19, 2026 NuGet offline package cache, checked against the existing November 17 package metadata inventory. It **does not** establish that this is the complete final Windows publish directory, that every embedded native component has been legally reviewed, or that a release is authorized.

The Visual Reports code written by TEKlocity is distributed under the project’s separate Apache-2.0 `LICENSE` when and if the owner authorizes distribution. Independent package licenses continue to apply. The MIT text is bundled under `Legal/MIT-LICENSE.txt`; ANGLE’s package-provided license text is bundled under `Legal/ANGLE-LICENSE.txt`. Embedded native libraries and transitive/runtime dependencies must be reconciled against **both actual win-x64 publish directories** before shipping.

| NuGet package | Version | Declared license | Package authors / copyright declaration |
|---|---|---|---|
| Avalonia | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.Angle.Windows.Natives | 2.1.27548.20260419 | ANGLE packaged LICENSE (see Legal/ANGLE-LICENSE.txt) | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.BuildServices | 11.3.2 | MIT | Copyright 2023-2025 © The AvaloniaUI Project |
| Avalonia.Desktop | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.FreeDesktop | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.FreeDesktop.AtSpi | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.HarfBuzz | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.Native | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.Remote.Protocol | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.Skia | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.Themes.Fluent | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.Win32 | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| Avalonia.X11 | 12.1.2 | MIT | Copyright 2013-2026 © The AvaloniaUI Project |
| HarfBuzzSharp | 8.3.1.3 | MIT | © Microsoft Corporation. All rights reserved. |
| HarfBuzzSharp.NativeAssets.Linux | 8.3.1.3 | MIT | © Microsoft Corporation. All rights reserved. |
| HarfBuzzSharp.NativeAssets.macOS | 8.3.1.3 | MIT | © Microsoft Corporation. All rights reserved. |
| HarfBuzzSharp.NativeAssets.WebAssembly | 8.3.1.3 | MIT | © Microsoft Corporation. All rights reserved. |
| HarfBuzzSharp.NativeAssets.Win32 | 8.3.1.3 | MIT | © Microsoft Corporation. All rights reserved. |
| MicroCom.Runtime | 0.11.6 | MIT | Copyright 2021 © Nikita Tsukanov |
| Microsoft.OpenApi | 3.10.2 | MIT | © Microsoft Corporation. All rights reserved. |
| Microsoft.OpenApi.YamlReader | 3.10.2 | MIT | © Microsoft Corporation. All rights reserved. |
| SharpYaml | 2.1.5 | MIT | Alexandre Mutel |
| SkiaSharp | 3.119.4 | MIT | © Microsoft Corporation. All rights reserved. |
| SkiaSharp.NativeAssets.Linux | 3.119.4 | MIT | © Microsoft Corporation. All rights reserved. |
| SkiaSharp.NativeAssets.macOS | 3.119.4 | MIT | © Microsoft Corporation. All rights reserved. |
| SkiaSharp.NativeAssets.WebAssembly | 3.119.4 | MIT | © Microsoft Corporation. All rights reserved. |
| SkiaSharp.NativeAssets.Win32 | 3.119.4 | MIT | © Microsoft Corporation. All rights reserved. |
| Tmds.DBus.Protocol | 0.94.1 | MIT | Tom Deseyn |

## Distribution and attribution boundaries

- The declared MIT metadata for SkiaSharp and HarfBuzzSharp packages does not independently prove rights for every embedded Skia/HarfBuzz/native codec/font/image component. Retain package-provided copyright and redistribution notices when inspecting the final win-x64 closure.
- The package-specific ANGLE attribution is in `Legal/ANGLE-LICENSE.txt`; do not replace that file with a generic MIT license.
- The synthetic image fixtures are checked against `engineering/RELEASE-SAFE-ASSET-SHA256-20261117.csv`. This protects against accidental return of known historical portraits; it is **not** a legal clearance of their replacements or TEKlocity logo art.
- `third_party/NORTHWIND-NOTICE.md` and `third_party/NORTHWIND-LEGACY-PORTRAITS-NOTICE.md` describe the historical data / art provenance boundaries.
- Before any distribution, perform and retain a current live NuGet advisory audit (direct/transitive plus both win-x64 targets), legal approval for all third-party assets/branding, runtime DLL attribution reconciliation and owner authorization. An offline build or prior candidate’s PASS is not sufficient.
