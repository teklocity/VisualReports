# Background fills and line colors

Visual Reports now exposes an initial output-neutral field color slice beyond text **ForeColor**. In **Properties → Appearance**, Text fields have **BackColor**, Rectangle fields have **BackColor**, and Line fields have **Line color**. A line has no enclosed area and therefore no background fill. The XML/JSON field model remains provisional; this increment does **not** establish exact Visual Reports VB6 color, transparent, border, or printer parity.

## Authoring and behavior

Select a Text or Rectangle field, choose **BackColor** and select a solid RGB swatch or type a six-digit `#RRGGBB` value. **×** clears the fill so it is transparent. Clearing an already transparent field makes no change. For Line fields, **Line color** changes the stroke; its default is black. Text **ForeColor** remains independent, so you can put colored text over a background fill. The rectangle border is now independently editable: visibility, color, weight, and style. See [Line and rectangle styles](line-and-rectangle-styles.md).

```csharp
using VisualReports.Core;

var title = new TextField("Title", new FieldBounds(0, 0, 260, 28),
    FontSize: 14, DefaultValue: "Status",
    ForeColor: new RgbColor(255, 255, 255), BackColor: new RgbColor(30, 58, 138));
var panel = new RectangleField("Panel", new FieldBounds(0, 34, 260, 18),
    BackColor: new RgbColor(219, 234, 254));
var rule = new LineField("Rule", new FieldBounds(0, 57, 260, 0),
    StrokeColor: new RgbColor(29, 78, 216));
```

Existing reports omit fills by default, and old lines remain black. The definition persists only the RGB value (no OS brush, file, printer or image dependency). The engine emits fill operations **before** text and rectangle outlines, and the PDF, Avalonia Preview and experimental Skia renderers consume the same operations. Color changes are validated document edits and support Undo/Redo. `SetValue()` and `PrintSection()` remain application-controlled.

## Limitations

Only opaque RGB and transparent/no fill are supported (no opacity blending, gradients, patterns, or legacy `OLE_COLOR`). Border on/off, weight, and basic stroke patterns are implemented; exact original VB6 property mapping and printer output parity remain unverified. PDF/preview/real printer color matching and Windows DPI/keyboard/mouse acceptance require native Windows QA, and no physical printer output support is claimed. A colored text or rectangle field must have positive height.

## Page-fragment images

Expandable sections now clip a picture at page boundaries using the **same original
image scaling and destination coordinates on both pages**. The engine carries a full
`DrawPicture` with optional `ClipY`/`ClipHeight` in page points. Both the direct PDF
backend and the Skia and Avalonia preview paths honor the viewport, so images are
not stretched to fit a smaller fragment. `samples/ClippedPicture` is the portable
regression tutorial. This does not imply full historical picture import or physical
printer support.
