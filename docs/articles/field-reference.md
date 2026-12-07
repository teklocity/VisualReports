# Field and section reference

All fields have a unique `Name` within their section and `Bounds` (`X`, `Y`, `Width`, `Height`, physical points). The `TypeId` is a stable field kind, not a CLR name. Section settings: `Name`, `Height`, `Fields`, `KeepTogether`, `Expandable`. Report settings: `Name`, `Page`, `Sections`. Page settings: `Width`, `Height`, `MarginLeft`, `MarginTop`, `MarginRight`, `MarginBottom`; computed `UsableHeight` is not persisted.

| Field type | Properties and semantics |
|---|---|
| TextField | `FontSize`, `DefaultValue`, `WordWrap`, `Bold`, `Italic`, `Underline`, `Justification`, `FontFamily`, `ForeColor`, optional `FontName`, nullable `BackColor`, `LimitSize`, `BorderVisible`, `BorderWidth`, `BorderStyle`, nullable `BorderColor`. Border color defaults to foreground when unspecified; `LimitSize` affects nonwrapped text. |
| LineField | `StrokeColor`, `StrokeWidth`, `Style`; line bounds represent origin and delta, not a fill rectangle. |
| RectangleField | Nullable `BackColor`, `BorderVisible`, `BorderColor`, `BorderWidth`, `BorderStyle`. |
| PictureField | `Fit`, optional `AssetKey`, `AutoSizeImage`; host supplies runtime `PictureData`. Natural pixel sizing uses 0.75 points per pixel and needs suitable section expansion. |
| ChartField | Chart kind and display/layout options; see detailed [chart reference](charts.md) and the generated Core API for exact properties/defaults. Host assigns chart data at runtime. |

For exact enum values, signatures, defaults and additional chart properties consult the API Reference for `VisualReports.Core` (including `Definitions.cs` and chart definitions). See [text formatting](text-formatting.md), [line/rectangle styles](line-and-rectangle-styles.md), [picture fields](picture-fields.md), [field extensions](field-extensions.md), [measurement](measurement-units.md) and [definition format](definition-format.md). Designer editing is subject to the same report validator.
