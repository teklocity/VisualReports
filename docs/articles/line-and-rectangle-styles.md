# Line and rectangle stroke styles

Visual Reports supports output-neutral appearance properties for Line and Rectangle fields. In the Designer, select an inserted Line or Shape (rectangle), then open **Properties → Appearance**.

| Field | Appearance controls | Default |
|---|---|---|
| Line | Line color, Weight (pt), Line style | Black, 1 pt, Solid |
| Rectangle | BackColor (or Transparent), Show border, Border color, Weight (pt), Border style | Transparent, border shown, black 1 pt Solid |

Line styles: **Solid**, **Dashed**, **Dotted**, **Double**, **Split**. Dashed strokes use a repeatable dash-gap pattern; dotted strokes use round dots. Double lines use two parallel solid strokes; double rectangle borders use two concentric solid outlines. **Split** currently means one centered gap spanning 20% of a line, or a centered gap on each rectangle edge. This interpretation is provisional until historical product behavior is confirmed. Stroke widths must be finite, from 0.25 through 32 physical points, and do not change with the Designer's page-unit preference.

Both fields use the same stroke-property semantics in on-canvas previews, Avalonia Print Preview, Skia, and vector PDF output. The fill of a rectangle is independent of its border: `Show border = false` removes the real outline (the Designer still displays its selection adornment). Changing stroke properties is one undoable document edit and persists in the experimental JSON report definition. Existing definitions that lack these properties continue to use a visible 1 pt black solid rectangle outline and a 1 pt black solid line.

```csharp
using VisualReports.Core;

var dotted = new LineField("Rule", new FieldBounds(0, 8, 270, 0),
    StrokeColor: new RgbColor(20, 80, 160), StrokeWidth: 2.5, Style: StrokeStyle.Dotted);
var fillOnly = new RectangleField("Panel", new FieldBounds(0, 22, 270, 46),
    BackColor: new RgbColor(220, 235, 250), BorderVisible: false);
var doubleBox = new RectangleField("Emphasis", new FieldBounds(0, 80, 270, 48),
    BorderColor: new RgbColor(35, 87, 147), BorderWidth: 2, BorderStyle: StrokeStyle.Double);
```

## Visual acceptance

Open the **Line and shape styles** sample in the Designer gallery, inspect each field's properties, change its color/weight/style, undo and redo, save/reopen the report, then compare Designer, Print Preview, and generated PDF. Try a borderless filled rectangle and check it remains borderless in PDF. Native Windows testing at 100%, 125%, and 150% scaling remains a separate acceptance requirement.

## Limitations

The Shape tool still creates a rectangle only; other geometric primitives require separate requirements and implementation. This is modernized stroke behavior, not historical VB6 parity certification. PDF dash-phase continuity across page breaks and physical printing fidelity have not yet been certified. No printer integration or public release is implied by these properties.
