# Visual Charts — nine-style vector gallery

```
dotnet run --project samples/ChartCatalog -c Release -- artifacts/examples/ChartCatalog.pdf
```

Shows Bar, Pie, Column, Line, Area, Doughnut, Scatter, Radar and StepLine with
app-owned `ChartData` values and explicit `PrintSection` calls. Scatter uses
`ChartPoint.X`, not an ordinal category pretending to be a numeric x-axis.
The chart model is currently **single-series**, printable ASCII labels, up to
8 points, nonnegative finite Y and an RGB palette. This sample does **not**
certify parity with the original Visual Charts DLL: original source is not
contained in this source archive.
