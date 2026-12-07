# Independent C# application examples

Visual Reports is a developer-directed report writer: the application supplies data, decides which sections execute, and invokes `PrintSection`. The engine performs layout, pagination and output composition.

The `samples/README.md` project index lists fifteen portable headless PDF examples and a separate interactive GUI sample. Each application has a `.csproj`, source `Program.cs`, and `README.md`. The fifteen portable tutorials are included in the headless solution and built in CI; GUI applications are built separately. Start with `samples/GettingStarted/Program.cs`, then `samples/Invoice/Program.cs` and `samples/EmployeePictures/Program.cs`. The `samples/Charting/Program.cs` tutorial demonstrates vector charts, and `samples/MultiSeriesCharts/Program.cs` demonstrates multiple named series, and the `samples/CustomField/Program.cs` tutorial shows registering your own implementation of `IReportField` and `IFieldHandler`.

## Run from the repository root

```powershell
dotnet restore VisualReports.slnx
dotnet build VisualReports.slnx -c Release --no-restore
dotnet run --project samples/GettingStarted -c Release -- artifacts/examples/GettingStarted.pdf
dotnet run --project samples/Invoice -c Release -- artifacts/examples/Invoice.pdf
dotnet run --project samples/EmployeePictures -c Release -- artifacts/examples/EmployeePictures.pdf
dotnet run --project samples/Charting -c Release -- artifacts/examples/Charting.pdf
dotnet run --project samples/FontSelection -c Release -- artifacts/examples/FontSelection.pdf
dotnet run --project samples/PrintPreview -c Release -- invoice
```

The examples execute the **real engine** and generate PDF files directly, with no EMF intermediate. Use the designer's sample gallery for interactive report layouts and its **Run sample preview** command for an application-executed, paginated preview. The standalone `PrintPreview` GUI is in the **desktop** solution and is not a headless PDF sample. The underlying gallery layout `SampleCatalog` is distinct from the example applications' caller-directed execution code, which makes the source easy to study independently.

## Limits

The current extension demonstration does not imply that arbitrary custom fields can be serialized into the provisional `.vr.json` format or edited through the designer. See [release status](release-status.md) for tested printing scope, typography limits and explicitly excluded legacy binary compatibility.
