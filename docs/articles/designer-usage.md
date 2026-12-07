# Using the Avalonia designer

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

The Visual Reports designer authors reusable **named section definitions**. The application, not the designer, decides which sections are printed and supplies runtime field values. The **Layout preview** tab is explicitly sample-only; it prints each defined section once using default values so that layout can be reviewed without application data.

## Document lifecycle

- **New (Ctrl+N):** starts an untitled report with one empty Detail section; only available after resolving unsaved edits.
- **Open (Ctrl+O):** opens supported `.vr.json` reports using the provisional strict reader; unknown field types are rejected, not silently omitted.
- **Save (Ctrl+S):** validates and commits the currently focused Properties text editor before writing the current definition; a rejected property value blocks Save rather than writing a stale revision; successful completion resets the dirty marker. A dirty report displays an asterisk in the window title.
- **Close / New / Open with changes:** prompts Save / Discard / Cancel; cancel retains the current document. Save file dialogs and close behavior still require Windows-native QA.

## Design zoom

Choose **75%, 100%, 125% or 150%** beside the Design workspace or under View > Zoom. Zoom changes the editor view, not report geometry or field coordinates (all stored in 72-point-per-inch units). Review interaction targets and rulers at each zoom setting on Windows.

## Current scope limitations

The current editor supports text, line, rectangle, picture and chart fields, with limitations described in the field guides. See [release status](release-status.md) for the qualified baseline and remaining platform limitations.

## Selecting sections and using the Properties window

Select a section by clicking **its header or an empty point within its design canvas**. The selected section is outlined in blue, and the section's properties appear in the right-hand **Properties** pane. Clicking a field instead selects that field and displays its field properties; holding Ctrl while clicking fields supports multi-selection. Clicking a section clears field selection. A section-height divider is a drag target; a click without dragging only selects the section and does not round/change its height.

The Properties pane follows a conventional object/property grid model. The object selector at the top offers the report page, all sections, and fields. Only one property's object group is displayed at a time: **Page**, **Section**, or **Field**. Each row uses a property-name/value pair; edit text and numeric values in the right column. **Enter** or moving focus out of the editor (including **Tab**) commits a validated undoable change; **Esc** discards the pending value. Checkbox and list values commit on selection. Invalid edits are rejected with a status message and do not mutate the report definition. **Ctrl+Z** undoes a committed edit.

Section `(Name)` is a developer-facing identifier used by `PrintSection` in application code, so renaming a section requires a corresponding change to its callers. Page width and margin properties preserve physical page geometry; the unit selector changes how values are displayed, not the saved dimensions. Field and section position/height edits remain subject to the report validator.

### Delete fields or a section (November 17 keyboard-routing correction)

The Designer uses **one Delete action** for both report fields and sections, following the active selection **when the Report Structure, Fields list or Design canvas has keyboard focus**. Delete from the gallery, a Properties editor or Layout preview does not target report objects. There is no separate **Delete Section** button. Select one field (or Ctrl-select several fields) in the report canvas or **Fields / selected section**. Select a section instead by clicking its header or choosing it in **Report Structure**, which clears the field selection. Then press **Delete**, click the **Delete** toolbar button, or choose **Edit → Delete selected item…**.

**Deleting fields:** The confirmation names the selected field, or identifies how many selected fields will be removed. **Cancel** or **Esc** keeps the report unchanged; confirming removes the selected fields in one undoable edit. **Ctrl+Z** restores the fields; **Ctrl+Y** redoes the deletion. A multi-field operation is atomic. Report Undo/Redo shortcuts now work from the Inspector dropdown, toolbar, report outline and canvas, rather than only when the outline or canvas has focus.

**Deleting a section:** The *same* Delete command opens a confirmation naming the section and the number of associated fields to be removed; it also warns that application `PrintSection("SectionName")` callers may need to change. Cancel/Esc keeps the section intact. Confirming deletes the section and its fields together. **Ctrl+Z** restores them, and **Ctrl+Y** reapplies the removal. The final remaining report section cannot be deleted, and Delete is disabled when it is the only selected object.

**Keyboard focus:** The Delete key removes a report object only when focus is in Report Structure, the Fields list, or the design canvas. This avoids deleting an object accidentally while editing Properties or interacting with another control; the Edit menu and Delete toolbar remain available for the current report selection. Unlike Delete, report **Ctrl+Z / Ctrl+Y** are document-wide in non-text controls on the Design tab. With the caret inside a Properties text editor, Ctrl+Z remains that text editor's native Undo; click the report outline or use Edit → Undo to undo a committed report edit. Ctrl+Shift+Z also redoes a report edit from non-text controls. Prior standalone Windows acceptance is preserved; see current release status.

A section deletion never rewrites host application code automatically. Save/Save As persists the new definition. Field and section deletion are always confirmed in this build; a successful confirmation does not disable Undo/Redo. The prompts protect against accidental keystrokes and make the affected objects explicit.


## Inserting fields by drag and drop

The **INSERT** toolbar offers Text, Line, Shape, Picture and Chart tools. **Click** a tool to add a field at the default position in the selected section (the earlier workflow remains available). Alternatively, **press the left mouse button on a tool, move the pointer at least a few pixels to start a drag, then release over the body of the section where you want the field**. A light-blue placement outline follows the pointer, with an appropriate Copy cursor over eligible section bodies; the field is selected after insertion. The field's top-left corner follows the drop position, with optional Snap and inward clamping to avoid exceeding the right or bottom edge. Insertions go through the normal validator and create **one Undo unit** (Ctrl+Z).

Dropping on a ruler, section header, section-resize divider, the gap between sections, another panel, or an undersized section rejects the drop without creating a field. For example, a Chart requires enough section height; increase the section's height before dropping one into a short section. A toolbox drag never moves an existing object. To reposition an **existing** field, press and drag the field on the canvas; use its handles to resize it. The Picture tool creates an image field *placeholder*, not a loaded image or automatic data binding: the calling application still supplies `PictureData` at execution time.

The source-to-canvas drag gesture and click-vs-drag behavior have been exercised on Linux Avalonia/X11; Standalone Windows DPI and accessibility evidence is recorded; touch-specific behavior is not separately certified.

## Keyboard navigation and scrollable report outline

The **Report structure** and **Fields / selected section** lists are native keyboard-aware lists: click or Tab to the list, then use **Up/Down** to change the selection. Their selected items and the Properties inspector stay synchronized. The outline panel has its own vertical scrollbar when the window is short; the field list is height-limited and also scrolls, so the last field is reachable without enlarging the window. Moving between selected entries must not destroy the focused list item.

On the **Design** canvas, report-section headers and individual report fields are keyboard focusable. **Tab** moves forward through the field/section controls, and **Shift+Tab** moves backward. A dark-blue border identifies keyboard focus, which is distinct from a selected field. Press **Space** or **Enter** on the focused item to perform the same selection as a click; **Ctrl+Space** toggles a field in a multiselection. Arrow keys nudge selected fields *only when the selected canvas field is focused*; arrows in lists and property editors remain normal control navigation. Changing the selected field within the same section now updates only its selection border, resize grips and inspector; the existing canvas controls and keyboard focus are preserved. Editing the geometry, colors, fonts or text of **existing** fields now uses a bounded incremental repaint when the page, section layout, field identifiers and drawing order remain unchanged. Only changed field frames and their selection grips are replaced; unrelated fields, pictures and their keyboard state remain live. The edited field regains focus when it held focus before the edit, and its original drawing-layer position is preserved. Structural changes (renaming/reordering/inserting/deleting fields, section size changes, page setup), edits while the Preview tab is active, and edits changing more than 32 fields still use a complete validated redraw. These optimizations do not alter undo units or the report execution contract. Tab navigation can therefore continue without recreating unaffected field controls on ordinary edits or selection changes.

Standalone Windows keyboard, Narrator, DPI and contrast acceptance was recorded; remaining SDK-specific accessibility is separate.

## Font selection and interactive executed-sample Print Preview

Click a text field, then use **Properties → Font → Family** to select **Helvetica, Times or Courier**, with font size in points, bold, italic and underline; the nearby Text group provides justification and Word wrap. These are portable standard PDF families, not the full operating-system font catalogue. The historical VB6 Field Properties dialog also included foreground/background color, border and limit-size controls; they are tracked for future parity.

To test the actual application report pipeline rather than the designer-only Layout preview tab, choose **Multi-page invoice** in the Sample Gallery and click **Run sample preview**. Its **Print Preview** window shows the pages generated by the sample's real `SetValue`/`PrintSection` calls, with Previous/Next navigation, zoom, and Save PDF. You can also use File → Run sample — Print Preview or run `dotnet run --project samples/PrintPreview -c Release -- invoice` from the solution root. The executed-report Preview now includes native Windows **Print…** (Ctrl+P) and **Current page only**, with prior small physical-print acceptance and native cancellation qualification; not every printer driver is certified. See [Direct Windows printing](physical-printing.md) and [Font properties and Print Preview](font-properties-and-print-preview.md).

## Properties window

The designer uses an [IDE-style Properties window](ide-property-grid.md) with categorized/alphabetical modes, compound Font/Margins, in-place value editors and a fixed property-description area. Section or field selection drives the active object. Editing a value goes through the validated document model and is undoable.


### Print Preview keyboard navigation

Print Preview supports **Ctrl+Page Up** and **Ctrl+Page Down** to move one report
page backward or forward. **Ctrl+Home** jumps to the first report page and
**Ctrl+End** jumps to the last. **Escape** closes Print Preview when no popup
control has handled the key. Ordinary Page Up and Page Down remain available
for scrolling within a zoomed page. The page indicator exposes the current
page number to Windows UI Automation; screen-reader acceptance requires a
separate native Windows test.
