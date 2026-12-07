# Getting started with Visual Reports

Install the .NET 10 SDK specified in `global.json` and Git. From the repository root restore using approved NuGet sources. On Linux, GUI samples require a desktop/X11 session. Native WinForms and the installer require Windows. This repository is a private release review candidate; see [release status](docs/articles/release-status.md).

```powershell
dotnet build VisualReports.slnx -c Release --warnaserror
dotnet run --project samples/GettingStarted -c Release -- artifacts/examples/GettingStarted.pdf
dotnet run --project samples/PrintPreview -c Release
dotnet run --project src/VisualReports.Designer.Avalonia -c Release
```

The first example writes a PDF. The Sample Dashboard opens a report only when you run its card; export/printing requires explicit action. The Designer edits `.vr.json` layout definitions. Its Sample Gallery contains 15 editable demonstrations, including Microsoft financial and U.S. economic reports; the Dashboard contains 17 including two large-report fixtures. Choose **Open sample** to edit or **Run sample preview** to execute the original application logic. A generic layout preview does not execute the sample's data and business rules.

For package-only consumers see [SDK installation](README.SDK.md). For structured tutorials see [Developer programming guide](docs/articles/programming-guide.md), [Designer manual](docs/articles/designer-manual.md), [sample catalog](docs/articles/sample-gallery.md), and [troubleshooting](docs/articles/troubleshooting.md).

To build the full API documentation including WinForms, use a Windows .NET 10 environment with DocFX 2.81.0 and Python 3; follow [documentation build](docs/articles/documentation-site.md). Keep generated output outside source control. No public publishing is enabled by this repository.
