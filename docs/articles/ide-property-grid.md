# IDE-style Properties window

The Visual Reports designer uses a conventional IDE property-grid interaction model. It is not a collection of configuration forms and it does not require clicking Apply to change a property.

## Select an object

Click a section header or empty section body to inspect a **Section**; click a field on the report canvas or in the **Fields** list to inspect that **Field**. Use the object picker above the grid to navigate directly to a Page, Section or Field. Selecting an object does **not** print a section, change execution order, or modify the report definition.

## Navigate properties

- **Categorized (▤):** groups property rows under expandable Appearance, Behavior, Data, Design, Layout, etc. The grid remembers category expansion when inspecting different objects.
- **Alphabetical (A–Z):** removes category headers and alphabetizes top-level property names. Compound properties retain their children.
- **Compound properties:** select the arrow beside **Font** or **Margins** to collapse/expand subproperties. Font has Name, Size, Bold, Italic and Underline; Margins has Left, Right, Top and Bottom. Select the Font value’s **ellipsis (… )** to open the modal Font dialog; clicking the disclosure arrow still expands its individual subproperties.
- **Name/value divider:** drag the narrow vertical divider to allocate more room to names or values. The setting is preserved when switching modes or selected objects.
- **Description pane:** click a property name or focus its value editor to read the property description at the bottom of the window.

## Edit values

Edit text and number values in place, choosing **Enter** or **Tab** to commit; **Escape** restores the current saved value. Choices use dropdown lists, booleans use checkboxes, and compound properties expand to their component editors. Valid edits are immediately reflected in the definition, designer and Undo/Redo stack. Invalid changes are rejected by the validated document model and the editor is refreshed with the stored value.

The measurement-unit selector controls display of page and field lengths, not their physical geometry. Font **Size** remains in typographic points.

## Completeness boundary

The property grid is a reusable Avalonia view driven by `PropertyCatalog` metadata and composed `DesignerProperty` records. Metadata describes name, type, category, description and parent/child relationships; the existing `DesignerDocument` owns validation, persistent edits, and undo/redo. New property types should not appear in `PropertyCatalog` until an actual editor, model operation and rendering path exist.

The compact Font dialog offers **Helvetica**, **Times** and **Courier** as portable default choices, plus discovered installed system fonts. Its small, inline **PDF compatibility fonts** checkbox is on by default: checked limits selection to the three Standard-14 families; unchecked enables installed-family selection. The catalog is not an assurance of licensing or output portability. The dialog also offers an editable point-size dropdown, Bold, Italic, Underline and a live sample, without a permanent PDF explanation or empty filler area. **OK** commits the font properties together as one validated undo step; **Cancel**, closing, invalid size or an unresolved installed font must not change the report. Local installed-family names persist on the selected text field and opt into a bounded Skia-backed preview/PDF path; the ordinary direct PDF output path remains unchanged for default Standard-14 families. Unsupported shaping, missing installed fonts and unverified embedding rights remain limitations. This is an Avalonia modal dialog, not a WinForms dialog. The historical text-field **ForeColor** property is now available with an RGB swatch and **…** color dialog, including validated atomic undo/redo, persistent JSON, on-screen rendering, and direct PDF. See [Text foreground colors](text-foreground-color.md). **BackColor** is implemented for text and rectangle fields, with optional opaque RGB fill and transparent default. The original **Limit Size** and text-field-specific **Border**, **Border Width** and **Border Style** remain confirmed parity gaps; rectangle outline properties are not equivalent. See `engineering/VR012-HISTORICAL-PARITY-AUDIT-20261109.md` for source-level findings. Native Windows UX acceptance is still required.
