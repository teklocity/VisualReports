# Interactive section height and page width

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

The original Visual Reports product uses **developer-directed, unbanded** section execution. The following design-time controls alter physical report geometry, **not** which sections the calling application prints, nor their execution sequence.

## Section dividers

A full-width, 28-point-tall labeled resize divider is visible below **every** section on the unified canvas. Its instruction is left-aligned and vertically centered, avoiding clipping at the right edge or on narrow workspaces. Hover the divider, then drag vertically to resize that section, including sections that were not selected first. The designer computes a provisional dimension while dragging, then submits **one validated, undoable model edit** on release. Sections below it reflow. Shrinking a fixed-height section below an existing field is rejected, and its divider returns to the last valid height.

The Inspector continues to provide an exact section-height editor. `DesignerDocument.ResizeSectionHeight(sectionName, heightPoints)` performs the model change independent of Avalonia, preserving the `KeepTogether` and `Expandable` flags. The public method's XML comments document its contract.

## Physical page width

Drag the blue **↔ WIDTH** handle at the right end of the horizontal ruler to adjust **physical paper width**, not zoom. The page's height and all four margins are preserved. All section and field positions remain unchanged. The paper preset updates to **Custom** when the new dimensions no longer match a standard preset. The operation is undoable, persisted in `.vr.json` and subject to the same report-definition validation as Page Setup. When a shrink would clip a field, the edit fails with the field and section named; the temporary grip returns to the actual stored width.

If **Snap** is enabled, both gestures use the configured physical grid interval (default **0.125 inches**); uncheck it for freeform dragging. The ruler, Inspector and status messages reflect the selected Units: inches, millimeters, centimeters, points or twips. Internally, physical coordinates remain in points (72 points/inch). In addition to drag gestures, direct numeric entries in the Inspector permit exact dimensions.

## Toolbar organization

**ALIGN** and **ARRANGE** are neighboring toolbar groups. **Grid** and **Snap** are pinned at the right of the TOP toolbar in a **VIEW** group; they remain visible even if other toolbar commands need horizontal scrolling. Units/Zoom remain in the workspace header, which no longer has a second row of grid controls. The Snap label is compact; its tooltip and the Page Setup inspector show the exact grid spacing. **Page Setup** is in the File command group and File menu.

## QA and constraints

This version has tested geometry updates and undo/redo in a UI-independent C# model, plus Linux X11 physical drag runs and visual screenshots. Prior standalone Windows DPI checks are recorded; consult [release status](release-status.md) for the qualified scope and open requirements.
