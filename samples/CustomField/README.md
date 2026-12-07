# Custom field contract example

Shows a custom `IReportField` definition, separate `IFieldHandler` implementation and registration in `FieldHandlerRegistry` without modifying the Visual Reports engine.

```powershell
dotnet run --project samples/CustomField -c Release -- artifacts/examples/CustomField.pdf
```

This proof exercises only **in-memory** custom fields and output-neutral line rendering. The provisional `.vr.json` codec and visual designer do **not yet** support custom field serialization or designer editors; see the open ADR gaps. No unsupported capability is presented as working.
