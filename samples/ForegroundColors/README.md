# ForegroundColors — field RGB in a real report execution

From the solution root:

```powershell
dotnet run --project samples/ForegroundColors -c Release -- artifacts/examples/ForegroundColors.pdf
```

This executable example demonstrates a distinct, persistent `ForeColor` on each `TextField`,
including colored underlining. The application supplies strings at runtime with `SetValue`
and calls `PrintSection` in its chosen order. Both the interactive Print Preview's shared
`ComposedPage` painter and the direct PDF writer consume the same RGB draw operations.

Currently this milestone supports **opaque foreground color for text**, not `BackColor`,
border configuration, physical printing, or nonstandard font embedding. Report JSON without
`foreColor` continues to mean black.
