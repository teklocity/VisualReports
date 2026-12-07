# Visual Reports — VR-012 XAxisAlignment engineering qualification

**Date:** 2026-11-10 (America/Chicago)  
**Owner/publisher:** TEKlocity LLC. **Disposition:** private engineering candidate; native Windows acceptance and public release authorization OPEN.

## Original-source authority

- Original archive `projects.zip` (verified in preceding source audit), `projects/reportwriter/vchrts/Graph/Graph.cpp`: `xAxisAlign` defaults to 0 and is applied as `xAxisAlign * 10` tenths of a degree to native GDI text escapement; C++ rotates X-axis tick captions and reserves bottom space when nonzero.
- The original `BarChart_vchrts.cpp` and `LineChart_vchrts.cpp` expose `XAxisAlignment` separately from horizontal/vertical `Alignment`.
- The new implementation retains output-neutral rendering; does not use GDI/COM/EMF.

## Implementation

1. `ChartField.XAxisAlignment`: optional integer degrees 0–359, default 0. The model validator, strict v1 JSON codec and Designer PropertyGrid round-trip it. Existing JSON missing the member loads as 0 and serializes without adding a nonzero value.
2. X-axis tick captions are explicitly identified by `ChartCaption.IsXAxisTick`; chart titles, axis titles, y-axis minima, series legends, and point labels are not rotated.
3. Nonzero rotation allocates vertical caption space conservatively, rotates around physical baseline origins, and rejects an undersized chart rather than silently drawing over adjacent report content.
4. Bar/Column, Line/Area/StepLine and numeric Scatter, including signed Cartesian and grouped chart paths, keep chart geometry output-neutral. Bar numeric tick labels are introduced when nonzero angle requests them; zero-degree paths are unchanged.
5. `IFieldCanvas.RotatedText` is a default interface extension (existing custom canvases remain source compatible; nonzero rotation is explicitly unsupported if not implemented). Composed `DrawText.RotationDegrees` is shared by Skia image/PDF, Standard-14 PDF text matrix, Avalonia Preview, and Designer placeholder; Windows printing receives the same existing Skia page rasterization.
6. Renderer angle convention: **positive degrees clockwise in top-left-origin screen coordinates**, preserved across Skia/PDF/Avalonia.

## Fresh verification (Linux .NET 10.0.402)

| Check | Result |
| --- | --- |
| Clean offline dependency restore for Desktop solution | PASS |
| Desktop Release solution build | PASS; 0 warnings, 0 errors |
| Engine regression harness | 105/105 PASS |
| Designer Model regression harness | 117/117 PASS |
| Skia regression harness | 23/23 PASS |
| Windows Printing *logic* regression harness on Linux | 24/24 PASS |
| **Executed regressions** | **269/269 PASS** |
| Actual 45° multi-series chart PNG proof | Generated, visually inspected |
| Actual chart Skia PDF | Generated and rendered to PNG for visual inspection |
| Native Windows/installed Designer/Print Preview/physical output acceptance | PENDING |

Evidence files: `engineering/evidence/2026-11-10-vr012-x-axis-rotation/`, including tests, the chart PNG and PDF. Do not translate Linux printing-regression success into Windows physical-printing acceptance.

## Remaining risks and compatibility decisions

- The original native property is a signed short integer; this current model deliberately normalizes to **0–359 degrees**. Negative or larger legacy raw values are not accepted automatically and require an explicit compatibility policy.
- Layout relies on bounded approximate text measurement for tick reservation; dense categories, long labels, non-ASCII font behavior, 125–150% Windows scaling, printing and historical pixel comparison remain manually unqualified.
- Existing 1–8 category and 1–5 series limits, mutable COM chart group collection parity, 3-D historical visual equivalence and Windows acceptance stay open.
- No installer, print driver, proprietary historic binaries, historical `.vrd` converter, licensing or source-format authority changes in this increment.

## Windows qualification checkpoint

Keep the previous working Windows installation untouched. Extract this **complete cumulative source** separately, run the existing `windows/Build-And-Run.ps1 -NoLaunch` and `windows/Run-Release-Qualification.ps1 -IncludeGui`, then open an enlarged Column and Line chart in Designer. Set **X-axis tick rotation** to 45° and 90°, save and reopen, inspect the Designer canvas and executed Preview, export Skia and Standard-14 PDF where applicable, and compare printed output. Also reopen an unchanged chart (0°) to confirm no visual regression. Record native acceptance in the existing VR-012 matrix; no new harness is required.
