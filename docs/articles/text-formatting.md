# Text fields, formatting and PDF behavior

> Current baseline: [release status](release-status.md). Dated development evidence and earlier pending statements below describe their historical checkpoints; they do not override the current qualification ledger.

> **Status:** Engineering subset, not the approved permanent typography architecture.

Visual Reports remains a **developer-directed, unbanded engine**. Formatting describes *how* an application-supplied value appears. Report definitions do not retrieve records or schedule sections.

## Format fields in the Avalonia designer

Select a text field in the unified design workspace or field list. Use the **TEXT** command group for **B**, *I*, underline and horizontal alignment. Multiple selected text fields can be formatted in one undoable operation. A mixed text-and-shape selection disables text formatting rather than silently ignoring objects. The Properties window also provides the **Font** category with a family dropdown (Helvetica, Times, Courier), font size in **points**, Bold, Italic and Underline; the **Text** category provides Word wrap and Justification. Choose a text field before editing these rows. The inline PropertyGrid dropdown offers the three portable Standard-14 families; the modal Font **…** editor also enables installed system families when its small PDF compatibility filter is unchecked. A selected local face opts into experimental Skia PDF/preview support with limited script coverage.

Toolbar state reflects selection: a command is disabled when no eligible text field is selected. A pressed style button means all selected text fields share that enabled style. Mixed selection is deliberately displayed as not all-on; clicking applies the style to all selected text fields.

## Source-level contracts

`TextField` includes `Bold`, `Italic`, `Underline`, `Justification`, and optional `FontFamily` (default Helvetica) after its existing optional constructor parameters. Built-in `TextJustification` values are Left, Center and Right. `DesignerDocument.FormatSelectedText(...)` applies validated, transactional changes to selected fields without changing their geometry or execution data.

The experimental `.vr.json` **version 1** writer emits the four new text style properties. The reader treats absent properties in older v1 definitions as plain left-justified text; unknown fields and unexpected properties still fail closed. **The schema is not approved for long-term persistence or external extension.**

`TextFieldHandler` measures each line against the selected PDF Standard 14 family (Helvetica, Times, Courier) and style (regular, bold, oblique or bold-oblique), calculates horizontal alignment from measured width, and emits ordered output-neutral `DrawText` and optional underline `DrawLine` operations. `PdfWriter` chooses the corresponding portable standard PDF font resource (twelve face combinations total), retaining searchable ASCII text. The Avalonia preview uses its system font approximation and must not be taken as pixel parity evidence.

## Restored historical text field settings (VR-012)

The text field Inspector exposes the original **Limit Size** and **Border / Border Width / Border Style** controls. These are text-field attributes, not independent rectangle fields.

- **Word wrap on:** text wraps to the measured available width; Limit Size has no effect.
- **Word wrap off, Limit Size off:** draws the entire run even when it extends past the text field. This matches the original developer-directed runtime; the page boundary still limits output.
- **Word wrap off, Limit Size on:** truncates at a measured text-element boundary to fit the available width. It does **not** shrink fonts, expand the box, or add ellipses.
- **Border off (default):** no border and no text inset. With Border on, the weight supplies a text inset and controls the pen thickness; Border Color defaults to ForeColor unless chosen separately.
- **Border Style:** a text-specific, seven-value historical enumeration (Solid=0, Dash=1, Dot=2, DashDot=3, DashDotDot=4, Transparent=5, InsideSolid=6). Transparent draws no line, but the active Border setting still reserves the text inset. InsideSolid places its complete pen within field bounds.

The output-neutral engine composes the original border geometry as vector drawing operations. PDF, Avalonia Preview, and Skia share that output model; however, appearance across installed fonts, print drivers, and DPI settings needs native Windows acceptance. The JSON `version: 1` format retains old files without these optional fields and supplies the historical defaults. These changes do not claim raw binary `.vrd` import or complete historical parity.

## Supported in this increment

- Regular, bold, italic and bold+italic basic ASCII text, backed by corresponding Helvetica, Times or Courier standard PDF faces.
- Underlining and left, center and right line placement within the field.
- Word-wrap measurement using the selected font variant.
- Undo, redo, multi-selection edits, schema round-trip, PDF inspection and GUI smoke validation.

## Explicit non-goals and open gates

- The **default direct PDF writer** does not embed installed/custom fonts and remains ASCII-only; selected installed fonts use a separate experimental Skia path. Advanced shaping, complex scripts, bidirectional text, kerning, rich-text runs, licensed portability and full cross-output parity remain **open**.
- A reusable Avalonia **Print Preview** renders application-executed pages with next/previous page, zoom, PDF export and Windows physical-print support. Installation and one physical-printer test were user-confirmed for a prior November candidate; current release qualification is summarized in [release status](release-status.md). No commercial PDF/A/conformance claims.
- Linux Avalonia preview currently uses a host font, not the engine's exact font measurement/glyph layout. Native Windows and high-DPI review is **OPEN**.
- Advanced multi-page pagination, clipping and layout behavior from the original designer remain partially reconstructed.
- DocFX 2.81.0 site generation and API reference were validated with the supplied package on Linux on November 4, 2026; the documentation site is not a product-release authorization.
- Current standalone Windows UX evidence is preserved; remaining SDK-specific acceptance and historical exclusions are summarized in [release status](release-status.md).

## Validation

Run both `.slnx` files in Debug and Release. Run `VisualReports.SelfTests` and `VisualReports.Designer.Tests`. For GUI smoke under Linux X11, set `VR_DESIGNER_SMOKE_OUTPUT` to a writable path; the application tests toolbar state, text style application/undo, section/field editing and composed preview. The resulting PDF fixture is independently inspectable with a PDF parser. See the engineering/STATUS.md file in the source distribution for outstanding validation gates; it is intentionally outside the published documentation site.
