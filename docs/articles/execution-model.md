# Developer-directed execution model

The source-derived Visual Reports contract is **Report -> Section -> Field**. Sections are named templates, not database bands. The host application determines execution sequence, repetition, conditions, data, and totals. The engine performs measurement, pagination and rendering. This architecture is corroborated by `projects/reportwriter/demo/vb/frmMain.frm` (`OrderHeader`, `OrderDetail`, `OrderFooter`) and `SmartReport.cls` (`PrintSection`, `PrintNewPage`, footer and new-page events).

The new engine's first working slice exposes:

```csharp
var engine = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
engine.SetPageFooter("Footer");
engine.NewPage += e => e.PrintSection("PageHeader");
engine.PrintFooter += e => e.PrintSection("Footer");
engine.PrintSection("PageHeader"); // first header is explicitly printed
foreach (var line in invoice.Lines)
{
    engine.ClearSection("Detail");
    engine.SetValue("Detail", "Description", line.Description);
    engine.PrintSection("Detail");
}
var result = engine.Finish();
```

This sequence is illustrative; refer to the runnable `samples/VisualReports.Sample/Program.cs` for actual section names and definitions.

## Lifecycle and invariants

1. Construct a validated definition; ensure every field type has a registered handler.
2. Optionally designate a footer **before** starting a page; the footer event must explicitly print the reserved section.
3. The first page opens on the first print; the first-page header is explicitly printed by the caller.
4. Each `PrintSection` captures the current runtime field values and produces a section's draw commands.
5. The engine decides whether to print now, begin a new page, or continue an expandable section across pages.
6. Subsequent page transitions invoke `PrintFooter` before closing the old page and `NewPage` after opening the new page.
7. `Finish` invokes the last footer and freezes the composed page list; further edits fail.

## Safety restrictions in foundation

Footer callbacks may print only the configured footer section; recursive transitions from footers are rejected. Header callbacks that cause recursive transitions are bounded. A non-expandable section taller than the body fails explicitly. `KeepTogether` sections that cannot fit on one page fail explicitly. These are intentional protective rules and do not yet constitute full equivalence with every historical behavior.

Runtime values are keyed to execution context, not stored inside definitions. One definition may be reused by separate report executions without leaking values. `ReportExecution` itself is intentionally not thread-safe.

## Optional output strategies for large reports

`Finish()` remains the backward-compatible in-memory path. The optional
`IComposedPageSink` / `ReportExecution.CompleteStreaming()` path instead forwards
completed pages immediately to a synchronous consumer. It does not retain all
pages. `HybridPageStore` implements the same sink for bounded-memory, indexed
Preview storage; direct Windows printing implements it for forward-only GDI
spooling. See [large-report output](large-report-output.md) for examples, quotas,
limitations, and the new Windows acceptance requirement.
