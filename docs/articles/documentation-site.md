# Build and verify the documentation

DocFX 2.81.0, .NET 10 SDK and Python 3 are required. The complete API reference contains all eleven source projects, including the eight packaged SDK assemblies. Native WindowsDesktop references are required for a warning-free full WinForms metadata build. Build on Windows for the final documentation gate; Linux is explicitly a portable-only check.

## Full documentation on Windows

From a clean checkout, with DocFX installed as a local .NET tool or available on PATH:

```powershell
dotnet build VisualReports.Desktop.slnx -c Release --warnaserror
dotnet build VisualReports.WinForms.slnx -c Release --warnaserror
python tools/check_doc_links.py
python tools/test_check_docfx_site.py
# docs/api and docs/_site are generated, not source directories.
foreach ($dir in @('docs/api','docs/_site')) {
    if (Test-Path $dir) { Remove-Item -LiteralPath $dir -Recurse -Force }
}
docfx docs/docfx.json --warningsAsErrors
python tools/check_docfx_site.py docs/_site
python tools/check_api_coverage.py docs/_site
dotnet build tools/VisualReports.ApiInventory -c Release --warnaserror
python tools/test_declared_api.py
python tools/check_declared_api.py docs/_site --evidence artifacts/qa/declared-api.json
```

Stop on a failed command. For the supplied offline tool package, `windows/Build-DocFX.ps1 -DocfxNupkg '<path-to-docfx.2.81.0.nupkg>'` builds both solutions and verifies the full site. Do not reuse stale generated metadata to satisfy coverage. The API gate checks the known public/protected ID baseline plus current compiled XML documentation for every project; exact reviewed non-public exceptions are listed. It resolves member xrefs to real pages and anchors. It does not claim full binary compatibility or semantic accuracy of prose; new undocumented public APIs must also pass compiler XML-comment rules and API review.

## Portable Linux documentation check

In a fresh checkout (or after deleting generated `docs/api`):

```sh
dotnet build VisualReports.Desktop.slnx -c Release --warnaserror
python3 tools/configure_docfx.py
docfx docs/docfx.portable.generated.json --warningsAsErrors
python3 tools/check_docfx_site.py docs/_site-portable --portable
python3 tools/check_api_coverage.py docs/_site-portable --portable
dotnet build tools/VisualReports.ApiInventory -c Release --warnaserror
python3 tools/check_declared_api.py docs/_site-portable --portable --evidence artifacts/qa/declared-api-portable.json
```

The portable site omits WinForms metadata by design and cannot qualify the complete reference. The full Windows CI job is required. A binary-derived private review site generated without Windows framework references is likewise a draft, not final DocFX acceptance.

To review generated output without Python, run `dotnet run --project tools/VisualReports.DocFXPreview -c Release -- docs/_site` from the repository root, then open `http://127.0.0.1:8080`. The .NET 10 ASP.NET Core runtime is required. Ctrl+C stops the loopback-only server. For the private prebuilt review kit, use its included PowerShell launcher instead. No GitHub Pages or public upload is authorized.

## Declared API coverage

The second gate inspects CLR metadata with SDK Roslyn assemblies without loading the target runtime. The private review inventory accounts for 1,265 declared public/protected IDs: 869 have generated xrefs and 396 exact exceptions are recorded in `docs/declared-api-exceptions.json` (default/implicit constructors and generated record members). These do not represent 396 missing authored API pages. C# records expose ordinary equality, copying and positional deconstruction; use documented primary constructor/property signatures. Default constructors with no separate page are available where the declared type permits them. The exact exception list must be reviewed when an API changes; a new omitted ID fails qualification. This gate does not certify inherited framework APIs or native reference resolution.

## Brand and search gate

The shared TEKlocity theme is a proposed private visual identity. Run `python tools/check_docfx_brand.py docs/_site` after the normal documentation checks. The native WinForms metadata gate and final visual acceptance remain independent.
