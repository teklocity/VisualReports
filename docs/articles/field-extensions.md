# Field extensibility

The original VB.NET engine introduced `IItem.vb` and an `Item` base class, but field dispatch still depended on a concrete `Select Case` in `Items.vb`. The new architecture removes concrete field type dispatch from the execution kernel.

- `IReportField` is a durable **definition descriptor**, not a graphics object or DI service instance.
- `IFieldHandler` is an **injected behavior provider**: it measures and generates section-local drawing commands for an assigned field type.
- `IFieldCanvas` is an output-neutral command surface consumed by the engine. Custom fields can draw without referencing a PDF or GUI toolkit.
- `FieldHandlerRegistry` resolves handlers by a stable case-insensitive `TypeId` string and rejects missing or duplicate registrations.
- Runtime field values are held separately by `ReportExecution` and can be changed between successive `PrintSection` calls.

## Custom field example

See `tests/VisualReports.SelfTests/Program.cs` classes `CustomField` and `CustomHandler`: a third-party rectangle field is printed successfully without modifying engine dispatch. A future extension will add stateful layout fragments, image/vector representations, plugin metadata/versioning, and safe design-time property editors.

**Dependency injection clarification:** In this first increment, `FieldHandlerRegistry` accepts constructor-injected `IEnumerable<IFieldHandler>`, compatible with a host's chosen DI container but not coupled to Microsoft.Extensions.DependencyInjection. Plugin lifetime, versioning and sandboxing are pending ADRs. No reflection-based arbitrary assembly loading occurs.


## Executable custom-field example

Read `samples/CustomField/Program.cs` for a fully compilable C# example of an application-owned `IReportField` implementation, a stateless `IFieldHandler`, and construction-time handler registration through `FieldHandlerRegistry`. Run it with `dotnet run --project samples/CustomField -c Release -- artifacts/examples/CustomField.pdf`.

This example exercises **runtime layout and PDF rendering only**. Custom field schema registration, arbitrary plugin discovery, design-time property editors, and production-grade dependency injection lifetimes remain subject to separate architecture decisions. The example does not silently extend the experimental JSON codec.
