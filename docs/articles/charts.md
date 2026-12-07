# Vector chart fields and the standalone Visual Charts library

Visual Reports retains the original product boundary: the report definition stores **where and how** a chart is drawn, and the caller supplies runtime `ChartData` or `ChartSeriesData`. `VisualReports.Charts` is a separate, UI-independent assembly. It references only `VisualReports.Core`; its layout is reused by the report engine and Designer, with no EMF, database, internal execution loop or automatic source access.

## Implemented chart kinds

| Enum | Meaning | Data rule |
| --- | --- | --- |
| `ChartKind.Bar` | Horizontal category bars | Categorical `Label`, `Value` |
| `ChartKind.Pie` | Filled proportional sectors | Nonnegative values, positive total |
| `ChartKind.Column` | Vertical category columns | Categorical `Label`, `Value` |
| `ChartKind.Line` | Connected category values | Input order is X order |
| `ChartKind.Area` | Filled category trend | Same as Line; background fill to zero |
| `ChartKind.Doughnut` | Annular proportional sectors | Same as Pie; central opening remains empty |
| `ChartKind.Scatter` | Actual numeric X/Y plot | **Explicit finite `ChartPoint.X` required** |
| `ChartKind.Radar` | Radial category polygon | At least three points |
| `ChartKind.StepLine` | Stepwise category trend | Input order is X order |

New chart styles use axis lines, captions, palette colors and filled vector shapes where appropriate. All share the same output-neutral chart geometry, report-composition path, direct PDF writer and Avalonia preview commands.

## Developer-directed example

```csharp
var chart = new ChartData([
    new("Engineering", 40, 1),
    new("Services", 30, 2),
    new("Support", 20, 3)
]);
var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
execution.SetValue("Sales", "Plot", chart);  // No SQL or binding engine.
execution.PrintSection("Sales");              // The application schedules the section.
var document = execution.Finish();
```

Use `new ChartField("Plot", bounds, ChartKind.Scatter)` for true X/Y. Values are never embedded in `.vr.json`. A chart with no runtime value paints nothing; incorrect runtime value types reject instead of guessing.

## Multiple named series (new)

An opt-in `ChartSeriesData` snapshot supports **1–8 aligned named series and 1–16 categories**.
Each series supplies exactly one finite, normally nonnegative value per category; optional
`FillColor` and `Caption` preserve the original Visual Charts named-group
presentation without storing business values in the definition. Series and
categories are copied into immutable read-only snapshots. Names must be unique ignoring
case. At least one value across the data must be nonzero. To supply negative values,
callers explicitly choose `allowSigned: true` and use a Cartesian chart. Runtime data does not appear
in the `.vr.json` definition.

```csharp
var data = new ChartSeriesData(["Q1", "Q2", "Q3"], [
    new ChartSeries("Software", [12, 18, 24]),
    new ChartSeries("Services", [16, 23, 26])
]);
execution.SetValue("Sales", "Plot", data);
execution.PrintSection("Sales");
```

- **Bar and Column:** grouped series, consistent color per series, category labels, and series legend.
- **Line and StepLine:** independently colored connected paths and point markers.
- **Area:** light vector fills behind colored series paths; overlapping areas are not stacked.
- **Radar:** separate colored series outlines and markers (no opaque overlapping fill).
- **Pie/Doughnut:** reject more than one series rather than display ambiguous proportions.
- **Scatter:** requires `ChartData` with actual numeric X values, not categorical series.
- **Legend toggle:** on multi-series plots, `ShowLegend = false` suppresses series-name/color key and gives the plotting area that space; category-axis captions remain visible. Radar category captions also remain visible. This avoids silently losing X-category semantics when hiding the series key.

Multi-series boxes need at least 255 × 140 points to keep axes and legend legible. Legends
and layout dimensions remain intentionally limited; this is not yet a high-density chart
engine. Run the independent six-style example:

```powershell
dotnet run --project samples/MultiSeriesCharts -c Release -- artifacts/examples/MultiSeriesCharts.pdf
```

## Run the 9-type gallery

```powershell
dotnet run --project samples/ChartCatalog -c Release -- artifacts/examples/ChartCatalog.pdf
```

This creates a three-page PDF with one example of each chart kind. The output consists of searchable text and native vector paths, not raster chart screenshots or EMF. `samples/Charting` remains the original Bar/Pie developer-directed example.

## Chart text alignment in the Designer

The editable Designer chart placeholders show application-supplied sample values (not saved business data). Their labels use the **baseline coordinates** produced by the output-neutral chart planner. The Avalonia placeholder now measures the actual first-line font baseline before placing each caption instead of assuming that font ascent equals the selected point size. An isolated GUI regression covers captions across all nine styles. This resolves a coordinate-offset problem in the design canvas only; font substitution, PDF glyph-width parity, Windows scaling, historical chart APIs, and physical printer fidelity still require separate acceptance.

## Constraints and required historical verification

- By default `ChartData` accepts one series with 1–16 points, **nonnegative** finite Y values (maximum 1e12) and at least one nonzero value. To allow signed Y values callers must pass `allowSigned: true`; Pie/Doughnut/Radar still reject signed data. Scatter X is independently validated.
- Existing charts retain the first eight entries of the default palette; higher-density charts have eight additional fixed colors. Named multi-series groups can override color and display caption at runtime; the report definition does not store data-series color/presentation. Full native chart theming, fonts, accessibility metadata and interactive tooltips are not yet exposed.
- Grouped multi-series is implemented for six chart kinds. Axis limits and ticks are available on Bar, Column, Line, Area, StepLine, and Scatter. Historical signed quadrants (bounded 2-D Cartesian implementation; manual Windows acceptance open), stacked plots, secondary axes, legend positioning, multi-series Scatter, Chart COM collection mutation APIs and an independent chart-design surface remain open. 3-D visuals are an approximation, not accepted historical pixel parity.
- Charts must fit their section except vector geometry that may be clipped at legitimate page breaks. Encoded pictures can be clipped across page boundaries in expandable sections without changing their source scaling; see `samples/ClippedPicture`.
- The historical Visual Charts C++ source in the separately archived `projects.zip` has been inspected for `Limits`, group FillColor/Caption, and chart configuration. The original proprietary binaries are **not** included in this modern source distribution. The nine modern styles do **not** establish complete native historical parity.

Windows visual acceptance, fonts/licensing, printer integration and a historical `.vrd` importer remain open. See `engineering/CHART-INTEGRATION.md` and `engineering/IMPROVEMENT-GATE-20261103.md`.

## Historical Visual Charts presentation (engineering candidate)

The current `ChartField` model also supports optional `Title`, `XAxisLabel`,
`YAxisLabel`, `GridLines`, `Appearance3D`, and `DepthRatio` settings. The
application still supplies category/series data when it calls `SetValue`;
these design properties are serialized without the data. Existing definitions
retain their original flat rendering when these options are unset.

```csharp
var chart = new ChartField("QuarterlyRevenue", new FieldBounds(12, 8, 480, 200),
    ChartKind.Column, ShowLegend: true, Title: "Quarterly Revenue",
    XAxisLabel: "Quarter", YAxisLabel: "USD", GridLines: true,
    Appearance3D: true, DepthRatio: 0.10);
```

The shaded depth appearance is constructed from output-neutral polygons and
lines for Bar, Column, Line, and Pie; XY Scatter does not support 3-D. The
value-axis caption currently appears horizontally above the plot. The original
native Visual Charts rendering was platform-specific, so this presentation is
**not yet accepted as historically equivalent**. Historical *Bar/Column*
orientation is supported by the optional `ChartField.Alignment` property, with
`ChartAlignment.Horizontal` (original numeric value 0) and
`ChartAlignment.Vertical` (original numeric value 1). The property defaults
to null, preserving the chosen modern Bar/Column kind for existing reports;
it is not supported by the other chart kinds. The source-grounded original degree-based X-axis tick rotation is implemented as a private engineering candidate (`ChartField.XAxisAlignment` from 0 to 359); native Windows acceptance, full mutable group-collection APIs and deeper historical visual comparisons remain VR-012 release work. Captions currently accept
printable ASCII only; VR-007 covers advanced text.

Example: a historical horizontal/vertical setting uses the same portable
Bar/Column geometry for single- and multi-series reports, without changing
report-data or rendering backends:

```csharp
var oriented = new ChartField("BarSales", new FieldBounds(8, 8, 480, 200),
    ChartKind.Bar, Alignment: ChartAlignment.Vertical); // renders vertical columns
// Alignment: null (the default) keeps the Bar chart horizontal.
```

## Historical chart limits and named group presentation (engineering candidate)

The original Bar/Line/XY chart controls expose `Limits(minimum, maximum, interval)`.
To preserve automatic behavior, `ChartField` defaults these settings to **null**.
The Designer's **Custom axis scale** checkbox activates all three settings; uncheck
it to restore automatic scaling. A configured scale must be finite, nonnegative,
with `maximum > minimum`, a positive interval and no more than 32 tick intervals.
Runtime values outside that range cause a controlled exception rather than
silently clipping data or presenting misleading graphics. The scale applies to
value/Y axes, not the categorical or numeric X axis.

```csharp
var chart = new ChartField("Revenue", new FieldBounds(8, 8, 480, 200),
    ChartKind.Column, Title: "Revenue by quarter", GridLines: true,
    AxisMinimum: 0, AxisMaximum: 100, AxisInterval: 20);
var groups = new ChartSeriesData(["Q1", "Q2", "Q3"], [
    new ChartSeries("north", [30, 65, 80], new RgbColor(17, 105, 160), "Northern region"),
    new ChartSeries("south", [40, 70, 90], new RgbColor(180, 90, 40), "Southern region")
]);
execution.SetValue("Body", "Revenue", groups);
execution.PrintSection("Body");
```

The historical named `Add/Remove/Item` COM group APIs are **not** replicated:
modern callers provide immutable, deep-snapshotted named groups through
`ChartSeriesData`. Colors and captions apply to Bar/Column/Line/Area/StepLine/Radar
multi-series layouts; one styled group also uses the series layout. Pie/Doughnut
with a styled single group currently fail explicitly to avoid losing its metadata.
Current category and series caps remain 8 and 5, respectively, pending an
approved legibility/compatibility policy. This is compatibility progress,
**not full historical Visual Charts acceptance**.




## Historical signed quadrants (current private engineering candidate)

The original `vchrts/Graph/Graph.cpp` selects quadrant 1 for (+X,+Y), 2 for (-X,+Y),
3 for (+X,-Y), and 4 for (-X,-Y). The current **opt-in 2-D Cartesian** implementation
represents those signs using true zero-origin axes. `ChartField.Quadrant` is nullable:
`null` preserves unchanged positive-only layout, `ChartQuadrant.Automatic` selects from
runtime data, or values 1–4 explicitly specify the expected signed quadrant. An
explicit quadrant that conflicts with data fails rather than hiding negative values.

```csharp
var signed = new ChartData([
    new("Loss", -40), new("Profit", 60)
], allowSigned: true);
var layout = new ChartField("Net", new FieldBounds(10, 10, 440, 200),
    ChartKind.Column, Quadrant: ChartQuadrant.Automatic);
execution.SetValue("Results", "Net", signed);
execution.PrintSection("Results");
```

`ChartSeriesData` also supports explicit `allowSigned: true`. Values remain caller-owned
and are immutable after composition. The Designer provides a Quadrant selector and
signed demo values for configured signed plots. Explicit value-axis min/max/interval
may cross zero only when Quadrant is configured; all three values must be specified.

**Boundaries:** negative X coordinates require `ChartKind.Scatter`; category-based
charts cannot express a negative X coordinate. Signed plotting currently rejects 3-D
appearance, Pie, Doughnut, and Radar (it never silently renders inaccurate geometry).
Category/count caps, historical COM collection mutability, rotated X-axis captions,
3-D signed projections, visual pixel parity, cross-renderer/native Windows acceptance,
and final public JSON/API approval remain unresolved. This limited implementation is
not a claim of complete historical quadrant parity.

## Historical XAxisAlignment: degree-based tick-label rotation (engineering candidate)

`XAxisAlignment` is distinct from `ChartField.Alignment` (which selects horizontal Bar versus vertical Column). The original graph used degrees for its tick text. Modern `ChartField.XAxisAlignment` is an integer from 0 to 359, with **0 as the backward-compatible default**. For example:

```csharp
var rotated = new ChartField("Revenue", new FieldBounds(12, 8, 480, 250),
    ChartKind.Column, ShowLegend: true, XAxisAlignment: 45);
```

The field stores the angle, not runtime values. The Presenter/Printer share the same output-neutral rotated `DrawText` geometry; the direct Standard-14 PDF backend encodes rotation using the PDF text matrix. Only x-axis tick annotations rotate, not the chart title, X-axis caption, Y-axis values, legend or scatter point labels. For nonzero angles, chart layout reserves extra bottom space; charts too short to show the angled text fail rather than drawing off their page. X-axis numeric ticks are available on horizontal Bar and Scatter. A zero-degree report follows the original chart path.

**Limitations:** the native C++ setter accepted a signed `short`, whereas this implementation accepts normalized angles 0–359 only. Complex font shaping, dense labels and Windows printed equivalence remain separately unqualified. This source-level implementation does **not** imply historical pixel parity or production release approval. See `engineering/QA-VR012-XAXIS-ROTATION-20261110.md`.


## Historical named-group collection authoring (release engineering candidate)

The original Visual Charts COM controls exposed mutable, named collections with
`Add`, `Remove`, `RemoveAll`, `Count` and `Item` (including **one-based** indices).
For modern .NET applications, `ChartSeriesDataBuilder` and `ChartGroupBuilder`
provide that source-level authoring workflow without introducing a COM runtime
or changing the immutable execution contract:

```csharp
var groups = new ChartSeriesDataBuilder();
var north = groups.Add("North");
north.Caption = "Northern region";
north.FillColor = new RgbColor(30, 100, 170);
north.Add("Jan", 20);
north.Add("Feb", 35);
var south = groups.Add("South");
south.Add("Jan", 15);
south.Add("Feb", 41);

var january = groups.Item(1).Item("Jan"); // key/value pair
var data = groups.Build(); // deep-snapshotted, immutable
execution.SetValue("Sales", "Plot", data);
execution.PrintSection("Sales");
```

Remove by key or one-based index; `RemoveAll()` clears groups or items. Every
group must provide category items in the same order. Mismatched names/order
fail rather than silently plotting a value beneath the wrong label. Calling
`Build()` after edits creates a new immutable snapshot: a previously composed
report never changes behind the caller's back. This is **not** a binary-compatible
COM object and does not expose the original `IDispatch` interfaces.

### Larger chart collections

The v1 engine accepts up to **16 categories** and **8 series**; this raises the
previous 8/5 limit, but does not claim unlimited historical collection parity.
Existing ≤8-category/≤5-series geometry is unchanged. Larger inputs require a
suitably sized chart field: a cramped plot or insufficient legend space throws
an explicit argument error rather than truncating the data. For example, a
16-category, 8-series Column chart needs a significantly wider, taller field.
Beyond these bounds, split the visualization across several charts or make a
later capacity-policy decision. Chart labels and fonts remain subject to the
VR-007 typography acceptance requirements.

[Download the chart catalog PDF](../assets/chart-catalog.pdf) generated by the current tutorial qualification.
