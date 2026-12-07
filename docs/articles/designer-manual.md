# Designer user manual

Launch **Visual Reports Designer** from the Windows Start menu or run `dotnet run --project src/VisualReports.Designer.Avalonia -c Release`. Use the Designer for report layouts; the separate **Visual Reports Sample Dashboard** runs application examples.

![Actual Visual Reports Designer with the Microsoft sample layout open](../assets/designer.png)

## Create, open and save a report

Use File to create a definition or open a `.vr.json`. Report Structure shows sections; selecting a section displays its fields. Set page geometry, margins and units in Properties. Section names are application API identifiers; renaming/deleting a section requires adjusting callers. Use Save As when preserving an alternate layout. For local Save, an external file change blocks replacement. See [document lifecycle](designer-usage.md), [workspace](workspace-page-and-section.md) and [definition format](definition-format.md).

## Design and edit

Use the INSERT tools Text, Line, Shape, Picture and Chart. Click to insert at the default position or drag onto a valid section body. Select fields on the canvas or in the Fields list; Ctrl-select multiple fields. Drag handles to resize, use layout tools to align, size and move, and use Snap to align to the grid. Resize sections with their dividers. Invalid geometry is rejected; every accepted edit is undoable. See [layout tools](layout-editing.md), [interactive sizing](interactive-sizing.md), [measurement units](measurement-units.md) and [clipboard/section organization](clipboard-and-section-organization.md).

Properties is an IDE-style categorized/A–Z grid with compound Font and Margins, adjustable divider and property description. Edit a field name, geometry, style, color, alignment or font; use the font dialog for family and size. Text foreground and background, shape borders, chart labels and image fit have dedicated properties. The picture and chart fields receive their runtime values from the host. See [property grid](ide-property-grid.md), [field reference](field-reference.md), [font properties](font-properties-and-print-preview.md), [charts](charts.md) and [picture fields](picture-fields.md).

## Keyboard, editing and accessibility

Tab/Shift+Tab navigate focusable controls. Up/Down in lists selects entries; Space/Enter on canvas objects selects. Arrow keys nudge selected fields when focus is in the canvas. Use Edit → Delete selected item (or toolbar/Delete with appropriate focus); confirm to delete, Esc/Cancel to preserve the report. Ctrl+Z and Ctrl+Y undo and redo committed edits; text editors retain native text undo. System/Light/Dark affects UI chrome, not authored report colors. Prior standalone Windows accessibility checks are recorded; embedded SDK-specific accessibility remains pending. See [detailed Designer usage](designer-usage.md).

## Learn from the Sample Gallery

The gallery has 15 reports, including Microsoft annual financial review and U.S. economy GDP/Treasury rates. Select a card, then **Open sample** to inspect/edit the layout; **Run sample preview** executes the actual sample's C# data processing. Ordinary Design Preview on a directly opened `.vr.json` prints sections once with defaults. See [sample catalog](sample-gallery.md).

## Preview and output

Preview supports navigation and zoom; Ctrl+Page Up/Down moves between pages, Ctrl+Home/End jumps to the first/last page. Save PDF explicitly to export; Print opens Windows printer setup. Do not select a physical queue accidentally. Close Preview to return to Designer. The UI theme does not change printed colors. See [rendering fidelity](rendering.md), [printing](physical-printing.md) and [troubleshooting](troubleshooting.md).
