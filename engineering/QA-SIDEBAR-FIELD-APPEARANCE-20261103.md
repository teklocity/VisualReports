# Visual Reports — sidebar scrolling and field appearance QA

**Engineering date:** 2026-11-03. **Status:** tested Linux engineering candidate; native Windows approval open. **Baseline:** latest cumulative `TEKlocity-VisualReports-Source-20261103-Toolbox-DragDrop.zip` (SHA-256 `fd9fb3fc24e10b93bd2dcbc6de501e2f2d49f06a0824e67325278fb9ea479b0b`). All prior toolbox drag/drop and keyboard functionality is retained.

## User-reported defects

1. **FIELDS / SELECTED SECTION scrollbar appeared chopped by the parent outline scrollbar.** Previously a scrollable `ListBox` was nested inside a second vertical-scrolling container. Restructured the sidebar into a grid with independent siblings: a scrollable Sample Gallery + Report Structure region, a fixed Fields heading, an independently scrolling Fields list that fills its row, and a keyboard help footer. No nested parent viewport can occlude the Fields scrollbar. The left column was widened 14 px to provide space for Windows scroll chrome.
2. **Text, Line, Shape / Rectangle had no background-color affordance.** INSERT icons now have a persistent subtle blue background/border rather than invisible hit zones. Field appearance was also genuinely missing: `TextField.BackColor` and `RectangleField.BackColor` are optional nullable RGB fills (null = transparent), while `LineField.StrokeColor` colors the line (a line has no interior to fill). These are output-neutral definition values with direct PDF/Avalonia/Skia drawing, strict type-specific JSON, IDE PropertyGrid color editors and undoable modifications. Existing definitions default to transparent fills and black strokes. The experimental JSON format is provisional; original VB6 Back Color semantics and `OLE_COLOR`, borders and printer support remain outstanding.

## Actual verification

| Gate | Result |
| --- | --- |
| Linux .NET SDK 10.0.402; Avalonia 12.1.2, Desktop Debug/Release | PASS, zero warnings/errors |
| Headless Debug/Release solutions | PASS, zero warnings/errors |
| Engine console regression cases | **53/53 PASS** each config (3 new) |
| Designer model regression cases | **104/104 PASS** each config (1 new) |
| Skia renderer console cases | **14/14 PASS** each config |
| **Total regression cases** | **171/171 PASS** Debug and Release |
| Twelve separate executable C# examples | 12/12 generated searchable, parseable PDFs; Invoice 3 pp., ExpandableMemo 4 pp. |
| Composite color PDF output | PASS: PyMuPDF shows text fill `#FFF5B4`, rectangle fill `#468CDC`, line stroke `#822473`; searchable text retained, vector shapes retained. |
| Live Avalonia GUI X11/Xvfb sidebar stress | PASS: 38 fields; list viewport 263 px; scroll extent 328 px; selected last field visible without parent scroll clipping. |
| Live Avalonia GUI background edit | PASS: selected ReportTitle, opened background color dialog, clicked palette amber, OK, verified property swatch `#B45309` and actual title background. |
| DocFX documentation source/TOC | Local path checks only; **full DocFX build not run** |
| **Native Windows at 100/125/150% DPI** | **NOT RUN — CTO acceptance required** |
| Original Visual Reports VB6 Back Color exact parity, printer-spool color | **NOT VERIFIED** |

The regression harnesses are executable console programs (not `dotnet test`). Color rendering checks were made against an actual built PDF using PyMuPDF. Screenshot evidence and the generated PDF are in `engineering/evidence/2026-11-03-sidebar-field-colors/`.

## Acceptance on the Windows workstation

Extract the cumulative ZIP and run `./windows/Build-And-Run.ps1` from the `VisualReports` root. At the normal window size and at a smaller height, select **Header** and use the Fields scrollbar to reach the final field while the upper Report Structure scrollbar remains separate. Create many fields by dragging or clicking INSERT Text and verify their scrollbar stays fully visible at 100%, 125% and 150% Windows display scaling. Inspect the light-blue INSERT tool tile surfaces and confirm Click-to-add, mouse drag/drop, Tab/Space, Undo/Redo remain correct. Select a Text field and use **Appearance → BackColor → color picker**, then **×** to return to Transparent; a rectangle should allow the same. Select a Line field and use **Appearance → Line color** (not BackColor). Export and inspect PDFs and compare Preview. Test Cancel, invalid hexadecimal, and Undo/Redo. Note any clipping or contrast problems with screenshot and scaling value.

This slice does **not** implement Border on/off/width/style, line fill, alpha, gradients, OLE colors, physical printing or complete historical property parity. The product remains private engineering source, not OSS release-approved.
