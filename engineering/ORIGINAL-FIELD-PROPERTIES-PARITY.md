# Historical Visual Reports Field Properties dialog — parity audit

**Source:** Historical user-supplied `sparrowtech.zip` → `tutorial/images/vrptp3.gif`. This is a visual reference from the original VB6 designer, not a third-party feature wishlist. The source screenshot shows a modal **Field Properties** dialog and the settings below.

| Original control | New designer | Notes |
| --- | --- | --- |
| Name | Available | `(Name)` in field property grid; persisted field key. |
| Default Value | Available for text | Text → Default value; app runtime can override. |
| Fore Color | **Implemented for text fields** | RGB hex/swatch + modal palette; persisted, validated, undoable, rendered in designer and print preview and direct PDF. Full legacy color range/policies still require review. |
| Back Color | **Initial slice implemented (text + rectangle)** | Nullable opaque RGB fill, transparent default, IDE editor, engine operations, PDF/preview/Skia, model+JSON tests. Full original VB6 semantics (including OLE colors/opacity) and native Windows approval remain open. Line uses stroke color, not fill. |
| Width | Available | Field Width with configurable measurement units. |
| Limit Size | **OPEN** | Requires original semantics/code verification before implementation. |
| Word Wrap | Available for text | Text → Word wrap. |
| Border | **OPEN** | Not yet a configurable text field property. |
| Border Width | **OPEN** | Not yet supported as text-specific style. |
| Border Style | **OPEN** | Must derive supported patterns from legacy implementation. |
| Justification | Available for text | Text → Justification: Left, Center, Right. |
| Font / family | **Partial** | Standard 14 Helvetica/Times/Courier remain the default. Unchecking the inline PDF compatibility constraint enables locally installed family selection, persisted per text field and rendered/exported through an opt-in Skia route for simple LTR text. Missing fonts, licensing, platform/preview fidelity and full legacy font semantics remain open. Original example shows Arial. |
| Font / size | Available for text | Font → Font size (pt), regardless of chosen page/unit system. |
| Font / Underline | Available for text | Immediate checkbox; PDF uses underline geometry. |
| Font / Bold | Available for text | Immediate checkbox; supported faces. |
| Font / Italic | Available for text | Immediate checkbox; supported faces. |

## Acceptance boundaries

The modern Properties pane is an IDE-style categorized/alphabetical property grid with expandable Font, inline validated editors, and property descriptions. It is not a replica of the legacy modal Field Properties dialog; its interaction pattern follows mainstream IDEs. No change to the developer-directed unbanded `SetValue`/`PrintSection` design. Standard family choices use persisted schema values and the unchanged direct-PDF path; explicitly selected installed families persist as text-field names and use opt-in Skia metrics and PDF rendering. Remaining historical controls must not be marked complete merely because the property editor looks more familiar. Native Windows acceptance of this increment is outstanding.

## November 9, 2026 — Original source recovered and behavior confirmed

The historical `projects.zip` and `sparrowtech.zip` have been independently SHA-256-verified against the original project handoff. The implementation of `LimitSize`, text field Border, Border Width, and Border Style has now been confirmed directly in `projects/reportwriter/Win32API.bas`, `SmartField.cls`, `Designer.frm`, `Field.cls` and `SmartReport.cls` rather than inferred from screenshots. `LimitSize` truncates non-wrapped text to an approximate character count based on field width; without it the original `TextOut` path does not impose that length limit. WordWrap takes precedence when enabled. The original text border is controlled by `FieldBox`, with `LineWidth` and `BorderStyle`; runtime border color derives from `ForeColor`. These features remain **unimplemented** in the modern `TextField` contract as of this audited baseline. See `VR012-HISTORICAL-PARITY-AUDIT-20261109.md` and `VR012-HISTORICAL-PARITY-REGISTER-20261109.csv` for source locations, acceptance criteria and other historical gaps.
