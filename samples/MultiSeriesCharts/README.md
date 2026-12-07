# Multiple named chart series

This executable tutorial shows how a caller supplies independent named data series to
`VisualReports.Charts` through `ReportExecution.SetValue()` and controls printing via
`ReportExecution.PrintSection()`.

Run:

```powershell
dotnet run --project samples/MultiSeriesCharts -c Release -- artifacts/examples/MultiSeriesCharts.pdf
```

The six layouts are grouped Bar, grouped Column, Line, Area, StepLine and Radar.
Pie/Doughnut remain proportional one-series charts. Scatter retains explicit numeric X/Y
coordinates through `ChartData`. This sample does not establish historical Visual Charts parity.
