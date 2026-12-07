# Visual Charts integration — engineering architecture and status

**Date:** November 3, 2026. **Status:** Implemented nine-style vector feature set; not a complete original Visual Charts reconstruction.

## Boundaries

1. `VisualReports.Core` — `ChartKind` (Bar, Pie, Column, Line, Area, Doughnut, Scatter, Radar, StepLine), `ChartPoint(Label, Value, X?)`, immutable `ChartData` and `ChartField` definition.
2. `VisualReports.Charts` — deterministic vector layout primitives (`ChartBar`, `ChartSector`, `ChartStroke`, `ChartCaption`), no renderer or database dependency.
3. `VisualReports.Engine` — `ChartFieldHandler` passes runtime data through the existing `IFieldCanvas`, fills/lines/polygons are clipped to page fragments where geometry permits.
4. `VisualReports.Pdf` and preview — both consume composed drawing operations with the same absolute physical coordinates; visual glyph fidelity remains a separate test gate.
5. `VisualReports.Designer.Avalonia` — Enum-driven chart style choice, design-time synthetic preview only. Real chart values come from caller-provided `SetValue`.

## QA evidence

- All nine chart types round-trip through the report-definition JSON, without persisting runtime data.
- Scatter refuses missing X, non-finite X, or incorrect runtime data type.
- Nine native-vector chart styles generated as a three-page independent PDF example; PyMuPDF parsing found 3 pages and native drawing objects without chart images.
- Engine regression `ExpandedChartTypes` checks composition and PDF output for all enum values.
- Original Bar/Pie tests remain; no lifecycle/data authority changes.

## Remaining chart parity work

The original legacy source and chart property inventory must be supplied/recovered to establish exact API parity. The current bounded model still lacks multiple series, grouped/stacked layouts, arbitrary stroke/fill palettes, font/theme configuration, custom legend positions, secondary axes, 3D, advanced financial/scientific charts, and WYSIWYG font metrics. These are **open**, not implied by the nine-style implementation.
