# Workspace, physical page setup and section editing

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

The original Visual Reports product is **developer directed**. A report definition contains a page and named sections; it does not schedule the sections. Host application code supplies values and calls `PrintSection` explicitly. None of the following editor operations changes that execution model.

## Fit and zoom

Select **Fit width** (default) in the designer's top-right zoom selector. The design surface uses the measured central viewport width and scales rulers, section titles, and fields together. Select 75%, 100%, 125%, 150%, or 200% for fixed zoom. The Preview tab shares the same zoom choice. Zoom is only a viewport transformation; it does not edit field coordinates, section sizes, or physical page dimensions.

## Resizable workspace panes

The Report Outline and Properties inspector have draggable dividers. Their preferred
widths are saved in a local **workspace-only** preference file; they are not stored
in a `.vr.json` report definition and do not affect coordinates or execution.

When the application is opened on a narrower display, the sidebars temporarily
compress **only their excess space above their minimum widths**. The editor reserves
at least 340 logical pixels for its central canvas at the supported 960-pixel
minimum window width, with both scrollable sidebars still visible. Widening the
window restores the user's preferred widths. Explicitly dragging a divider changes
that preference; merely making a window smaller does not. An inaccessible or
corrupt preference file falls back to safe defaults and never blocks startup.

**Acceptance boundary:** cross-process restart and 960/1550 logical-pixel sizing
have Linux GUI coverage. Native Windows DPI, mixed-monitor geometry, Narrator and
manual mouse/touch drag acceptance remain open.

## Physical page setup

Click **Page** in the File command group or choose File > Page setup. The Inspector immediately places **Page setup** first. You can select US Letter, US Legal, A4 or Custom; choose Portrait/Landscape; edit page width, height and four margins in the selected designer units (internally 72 pt per inch); and select **Apply page setup**. The operation is validated, single-step undoable, and retained in the versioned report definition JSON. It never silently scales existing fields. A page layout too narrow for existing field coordinates fails without committing a partial change. Orientation is determined by the persisted page width and height rather than a redundant flag.

## Section properties and height

Click a section header in the design canvas or select a section in the outline. With no field selected, Inspector displays **Section properties first**: name, height in points, Keep together, Expandable, and action buttons. Selecting a field brings Field properties to the top; Section and Page remain available lower in the scrollable inspector. Drag the horizontal divider below any section (selection is not required) and release to commit the validated height. See [Interactive sizing](interactive-sizing.md). Existing fields cannot be truncated in fixed-height sections; invalid edits report why they were rejected. All valid edits support undo/redo.

## Preview

Use the **Preview** tab; the redundant top-toolbar Preview button has been removed. This is still a sample preview that prints each section once with default field content. It is **not** a literal execution trace of a calling application's programmatic `PrintSection` sequence. PDF/preview typography parity remains a separate QA gate.

## QA and release restrictions

These controls were compiled and exercised in the Linux Avalonia environment, including a physical X11 section-height drag. Current standalone Windows acceptance and output limitations are summarized in [release status](release-status.md). The long-term definition format and API compatibility policy are not yet frozen.
