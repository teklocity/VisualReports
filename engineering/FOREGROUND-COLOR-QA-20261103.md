# Visual Reports — Text ForeColor engineering QA

**Engineering date:** November 3, 2026. **Scope:** first original-designer foreground-color vertical slice. **Release status:** local engineering candidate, not production or native Windows accepted.

## Baseline and overnight-run recovery

The November 3 overnight automation generated an **uncompiled candidate** containing proposed output-independent font-compatibility metadata because its environment did not provide the .NET SDK. That separate proposal was **not used as an unverified code baseline** and was not merged into this source snapshot. This increment instead started from the final verified November 2 cumulative source and was independently compiled with the supplied .NET SDK 10.0.402 and offline Avalonia 12.1.2 NuGet packages. Prior verified regression baseline: 95 Designer + 44 Engine + 11 Skia = 150. Native Windows .NET 10.0.302 acceptance of the current change remains open.

## Implementation

- `TextField.ForeColor`: immutable, opaque RGB value (`RgbColor`), backward-compatible default black. Constructor, JSON roundtrip and legacy-default behavior covered. JSON `foreColor` applies to text fields only.
- Text and underline drawing operations preserve their RGB values through the engine, direct PDF writer, Skia prototype and Avalonia rendered preview. The direct PDF writer uses balanced graphics state to avoid color leaking into subsequent drawings.
- Reusable IDE PropertyGrid shows **Appearance → ForeColor**, color swatch and **…** editor for a selected text field. Cross-platform modal permits twelve palette entries or exact six-digit `#RRGGBB`, with live sample. OK is validated and undoable; Cancel or invalid hex must not change the report.
- Added independent `samples/ForegroundColors` executable source tutorial, using caller-owned `SetValue()` and `PrintSection()` for heading, caption and three colored detail lines. No engine-managed data fetching or section scheduling.

## Recorded local verification (Linux SDK 10.0.402)

| Gate | Result |
|---|---|
| Desktop solution, Debug and Release | PASS, zero warnings/errors |
| Headless solution, Debug and Release | PASS, zero warnings/errors |
| Engine regression harness, both configurations | 48/48 PASS (four added) |
| Designer-model regression harness, both configurations | 96/96 PASS (one added) |
| Skia experimental painter harness, both configurations | 12/12 PASS (one added) |
| **Total individual regression cases** | **156/156 PASS** in both configurations |
| All 12 independent C# PDF examples | Executed; 12 PDFs parsed with PyMuPDF (invoice 3 pages, memo 4 pages, all nonempty) |
| ForegroundColors direct PDF RGB text and underline | PASS; inspected rendered output and actual extracted RGB spans (#193653, #475569, #1D4ED8); text searchable |
| Avalonia GUI interactive smoke | PASS: launched on Linux Xvfb; clicked text field, Properties ForeColor ellipsis, selected palette red, OK, confirmed rendered title and property swatch (#B91C1C); Undo visibly enabled |
| Product naming and local DocFX TOC links | Stable product identity retained, 23/23 local TOC paths PASS |
| Full DocFX site build | NOT RUN, DocFX tool unavailable offline |
| Native Windows UI, printer and high-DPI acceptance | NOT RUN / OPEN |

Evidence screenshots and Release logs under `engineering/evidence/2026-11-03-foreground/`. Tests are executable console harnesses, not `dotnet test` projects.

## Precise limits

- Only text foreground and associated underline; **BackColor, Border, Border Width/Style and Limit Size remain open**, as do full legacy color semantics/transparency.
- Current default direct PDF backend still has Standard 14 font and ASCII restrictions. The optional Skia Unicode prototype is not the default PDF renderer. Font embedding licensing and physical printer support remain unverified/not implemented.
- Cross-platform Linux X11 input and sample-PDF tests do not establish Windows desktop acceptance or production-grade preview/print fidelity.
- The experimental report schema remains provisional, and font-selection checkbox remains exactly in the user-approved location beside Font family with the smaller **PDF compatibility fonts** label.

## Windows CTO acceptance checklist

1. `dotnet run --project src/VisualReports.Designer.Avalonia -c Debug` from solution root. Open **Customer directory** and select **ReportTitle** text field.
2. Click Appearance → **ForeColor** ellipsis. Check swatch, palette, exact `#RRGGBB`, and visible sample. Choose `#B91C1C` and OK; title and swatch should change immediately.
3. Undo/Redo; Cancel or X after editing should not change definition; reject invalid hexadecimal without committing.
4. Generate `dotnet run --project samples/ForegroundColors -c Release -- artifacts/examples/ForegroundColors.pdf` and verify colors in your PDF viewer.
5. Confirm standard Font dialog UI, especially inline **PDF compatibility fonts** checkbox, and sample-run Print Preview regressions are unchanged.
