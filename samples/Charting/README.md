# Charting — runtime Bar and Pie fields

Run `dotnet run --project samples/Charting -- <output.pdf>`.

The reusable report definition defines two named chart fields. The application supplies immutable `ChartData` snapshots with `SetValue`, and explicitly prints `Bars` and `Pie` sections through `PrintSection`. There is no hidden data binding or database access. The separate `VisualReports.Charts` project computes output-neutral vector chart geometry; the engine composes it, and the PDF adapter emits filled RGB vector paths with no bitmap/EMF conversion. The designer presents these fields through the Chart toolbar button and allows switching Bar/Pie kind.

Current subset: up to eight nonnegative finite categories, printable ASCII labels, horizontal bar and pie styles, simple caption/legend, solid RGB palette. This is an initial integration of the standalone Visual Charts *architecture*, not parity with the historical Visual Charts component. Advanced axes, multiple series, 3-D, typography and chart-data schema are future work.
