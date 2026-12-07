# Visual Reports — INSERT toolbox mouse drag-and-drop engineering QA

**Engineering date:** November 3, 2026 (America/Chicago). **Status:** Linux SDK / X11-tested engineering candidate, **not** native Windows accepted or production-approved.

## Why this correction was necessary

The previous November 3 outline/keyboard QA verified Tab/Shift+Tab, Space/Enter, field-list keyboard navigation, and scrolling. Earlier model tests exercised moving/resizing **existing** report fields and section/page drag handles. **They did not exercise dragging a new field from the INSERT toolbar onto a report section.** Toolbar commands were click-to-insert only, with no drag source or canvas drop target. The reported Picture icon failure was therefore a genuine missing interaction, not a Windows-only anomaly.

## Implemented behavior

- The INSERT **Text, Line, Shape, Picture and Chart** toolbar buttons are now native Avalonia 12.1.2 drag sources in addition to their existing click-to-add behavior. A left mouse press followed by ~8 logical pixels of movement starts a **Copy** drag, using a typed **in-process-only** `DataTransfer`. Pointer press is captured via the tunnel handler so a standard Button cannot swallow the gesture.
- The Design canvas now accepts this one internal payload. A semitransparent blue drop outline previews the new field footprint over an eligible section body. The planner rejects section headers, resize dividers/gaps, rulers, other panels, unknown tools, undersized sections, and out-of-content-area coordinates. Dropping near the section's right or bottom edge moves the insertion rectangle inward; Snap respects the current designer preference.
- A successful drop selects the target section, inserts exactly one named field at the planned section-local position via the existing validated `DesignerDocument.AddField`, selects it, updates Properties and creates one normal Undo/Redo unit. No report definition mutation occurs during the drag. An invalid or canceled drag does not create a field.
- **Click** without crossing the drag threshold still inserts in the selected section at the historic default position. The normal click behavior of Insert menu commands remains unchanged. Dragging/resizing **existing** fields remains a separate gesture.
- A newly dropped Picture is a field placeholder with no implicit image acquisition: runtime applications continue to supply `PictureData` explicitly. The application controls `SetValue` / `PrintSection` as before.

## Verification performed locally

| Gate | Result |
|---|---|
| Toolchain | Linux .NET SDK **10.0.402**, offline Avalonia **12.1.2** packages |
| Full Desktop solution Debug/Release | **PASS/PASS**, zero warnings/errors |
| Full headless solution Debug/Release | **PASS/PASS**, zero warnings/errors |
| Engine regression executable cases | **50/50 PASS**, Debug and Release |
| Designer model regression executable cases | **103/103 PASS**, Debug and Release (**7 new placement/Undo cases**) |
| Skia regression executable cases | **14/14 PASS**, Debug and Release |
| **Distinct regression cases** | **167/167 PASS in each configuration** |
| Real X11/XTest left mouse drag, INSERT Picture → Header body | **PASS**: Header count 8→9, `picture1` rendered, Properties selected, status confirms dropped into Header. |
| Real X11/XTest left mouse drag, INSERT Text → Detail body | **PASS**: Detail count 6→7, `text1` drawn at dropped point, selected; no unwanted second insertion. |
| Real X11/XTest press/drag Picture to Header title (invalid target) | **PASS**: the existing Header count remained unchanged; no new field created. |
| Real X11/XTest Ctrl+Z after Text drop | **PASS**: Detail text insertion removed, normal undo recovered previous definition. |
| Real X11/XTest single click INSERT Picture on selected Detail | **PASS**: Detail count 6→7; `picture1` inserted at default position and selected. |
| Real X11/XTest drag an **existing** Picture on Design canvas | **PASS**: selected Picture X moved from 0.167 to 0.5 inches (Y changed within section), status confirmed `Selected fields moved together`; no toolbox confusion. |
| Windows native mouse, precision touchpad, multi-DPI, accessible drag feedback | **NOT RUN / CTO acceptance outstanding** |
| Full DocFX site, physical printer integration, historical `.vrd` import | **NOT RUN / not in scope** |

GUI screenshots are in `engineering/evidence/2026-11-03-toolbox-drag/`. The six console-harness logs are retained there (they are not `dotnet test` test projects). No additional type-specific live pointer gestures beyond Picture/Text are claimed; Line/Shape/Chart use the shared drop controller and have model-placement coverage for the geometry cases.

The Linux environment was run with Xvfb and XTest **real OS pointer and keyboard events**, not only synthetic UI events or model unit tests. This is still **not** a substitute for Windows-native acceptance.

## Native Windows verification checklist

From the latest cumulative archive's `VisualReports` root:

```powershell
.\windows\Build-And-Run.ps1
```

1. Open **Customer directory**. From INSERT, **drag Picture onto the Header body**, not the header label. Check copy pointer, light-blue preview rectangle, selected `picture1`, Properties and Undo. Repeat with Text in **Detail**; dropping selects Detail.
2. Drag **Picture** onto the Header title, the divider between sections, a ruler and outside the report. Confirm no insertion and no dirty marker change for the invalid actions. Drag near the far right/bottom and check placement clamps inside the section.
3. Test **single clicks** on Picture/Text icons, ensuring each click adds just one field at the prior default. Press Ctrl+Z and Ctrl+Y for a successful drop. Ensure a canceled drag does not add a field when the pointer returns to the toolbar.
4. Drag an **existing field** by its body, and separately resize it by its handles; these must move/resize rather than insert. Check selection, field list synchronization, and Properties.
5. Test **Line, Shape, Chart**, including a Chart in a short section (rejected), at Windows display scaling 100%, 125%, 150%, with scroll/zoom, keyboard accessibility and touchpad where available. Record any visual or pointer offset.

## Architecture constraints and limits

- Source snapshot is a private engineering candidate, not OSS release authorization. Preserve product name **Visual Reports** and publisher **TEKlocity LLC**.
- No hidden data binding or automatic section execution has been introduced.
- Other outstanding parity items (BackColor, Border, Limit Size, output-neutral font resolution/embedding rights, full DocFX site build and physical printer support) are unchanged.
