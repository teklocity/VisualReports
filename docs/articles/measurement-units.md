# Measurement units

Visual Reports **stores all report dimensions in physical points** (72 points per inch). The designer exposes **Inches**, **Millimeters**, **Centimeters**, **Points**, and **Twips** as an explicitly selected **display preference**. Inches are the initial display unit. Switching the display unit **must not change the report's stored geometry**, layout, or PDF output.

- Rulers, section heights, field X/Y/width/height, page sizes, margins, and grid spacing are displayed using the selected unit. Font size is **always typography points**, not inches or millimeters.
- The top workspace **Units** picker changes the designer's display units, not the report definition. Page Setup contains a **Grid spacing** editor that controls the designer's grid and snapping increment. Default is **0.125 in = 9 pt**. This preference is intentionally not serialized into the report document.
- Page Setup distinguishes **paper size** from **margins** and **usable report width**. Letter portrait is 8.5 × 11 in = 612 × 792 pt.
- Unit conversion is handled by `VisualReports.Core.Measurements`; no renderer or field handler is required to understand user-facing units.
- Properties display rounded figures for readability. Reapplying an **unchanged** displayed value preserves its original physical point value exactly; editing a value converts the new number back to points. The default point storage uses doubles; no repeating imperial/metric round trips should be performed on persisted definition values.

**QA:** Test switching Inches → Millimeters → Centimeters → Twips → Points, inspect rulers and all inspector dimensions, then export PDF. Compare physical page geometry and field positions before/after. Verify 0.125 in grid spacing and custom spacing affect snapping without changing page dimensions.

**Scope gap:** No document-level unit preference, per-field overrides, or configurable DPI needed to represent physical geometry. No printer-specific nonprintable-area validation is claimed.
