namespace VisualReports.Designer.Avalonia.Properties;

/// <summary>
/// The designer's currently editable property inventory. Entries are explicit on purpose:
/// a property is not advertised until a validated document-model commit and render path exist.
/// The original field-property dialogs remain the parity reference for future properties.
/// </summary>
public static class PropertyCatalog
{
    private static DesignerProperty P(string key, string name, string category, PropertyValueKind kind,
        string description, string? parent = null) => new(key, name, category, kind, description, parent);

    /// <summary>Stable metadata for report page properties.</summary>
    public static IReadOnlyList<DesignerProperty> Page { get; } =
    [
        P("page.paper", "Paper size", "Page", PropertyValueKind.Choice, "Choose a standard paper size or Custom."),
        P("page.orientation", "Orientation", "Page", PropertyValueKind.Choice, "Set portrait or landscape orientation."),
        P("page.width", "Width", "Layout", PropertyValueKind.Number, "Physical page width in the designer's selected units."),
        P("page.height", "Height", "Layout", PropertyValueKind.Number, "Physical page height in the designer's selected units."),
        P("page.margins", "Margins", "Layout", PropertyValueKind.Compound, "Page margins control the printable region."),
        P("page.left", "Left", "Layout", PropertyValueKind.Number, "Space reserved at the left edge.", "page.margins"),
        P("page.right", "Right", "Layout", PropertyValueKind.Number, "Space reserved at the right edge.", "page.margins"),
        P("page.top", "Top", "Layout", PropertyValueKind.Number, "Space reserved at the top edge.", "page.margins"),
        P("page.bottom", "Bottom", "Layout", PropertyValueKind.Number, "Space reserved at the bottom edge.", "page.margins"),
        P("page.grid", "Grid spacing", "Designer", PropertyValueKind.Number, "Spacing used when Snap is enabled; this is a designer preference.")
    ];

    /// <summary>Stable metadata for reusable unbanded report sections.</summary>
    public static IReadOnlyList<DesignerProperty> Section { get; } =
    [
        P("section.name", "(Name)", "Design", PropertyValueKind.String, "Developer-facing section name used by PrintSection()."),
        P("section.height", "Height", "Layout", PropertyValueKind.Number, "Section height in the designer's selected units."),
        P("section.together", "Keep together", "Behavior", PropertyValueKind.Boolean, "Try to keep the entire section on a single page."),
        P("section.expandable", "Expandable", "Behavior", PropertyValueKind.Boolean, "Allow section content to expand as supported by the report engine.")
    ];

    /// <summary>Metadata shared by text, line, shape, picture, and chart fields.</summary>
    public static IReadOnlyList<DesignerProperty> Field { get; } =
    [
        P("field.name", "(Name)", "Design", PropertyValueKind.String, "Name used by an application to set this field's runtime value."),
        P("field.x", "X", "Layout", PropertyValueKind.Number, "Horizontal position in the section, in the selected unit."),
        P("field.y", "Y", "Layout", PropertyValueKind.Number, "Vertical position in the section, in the selected unit."),
        P("field.width", "Width", "Layout", PropertyValueKind.Number, "Field width in the selected measurement unit."),
        P("field.height", "Height", "Layout", PropertyValueKind.Number, "Field height in the selected measurement unit.")
    ];

    /// <summary>Text-specific properties, including a compound expandable Font property.</summary>
    public static IReadOnlyList<DesignerProperty> Text { get; } =
    [
        P("text.value", "Default value", "Data", PropertyValueKind.String, "Default content displayed before the application overrides this field."),
        P("text.wrap", "Word wrap", "Behavior", PropertyValueKind.Boolean, "Wrap text within the field's bounds."),
        P("text.limitSize", "Limit Size", "Behavior", PropertyValueKind.Boolean,
            "When Word wrap is off, truncate the text to the measured field width; when off, allow overflow."),
        P("text.borderVisible", "Border", "Appearance", PropertyValueKind.Boolean,
            "Show the original text-field border (defaults off)."),
        P("text.borderWidth", "Border Width (pt)", "Appearance", PropertyValueKind.Number,
            "Text border weight and text inset in points (0.25–32)."),
        P("text.borderStyle", "Border Style", "Appearance", PropertyValueKind.Choice,
            "Original text pen style: solid, dash, dot, dash-dot, dash-dot-dot, transparent, inside-solid."),
        P("text.borderColor", "Border Color", "Appearance", PropertyValueKind.Color,
            "Optional outline color; otherwise follows ForeColor."),
        P("text.foreColor", "ForeColor", "Appearance", PropertyValueKind.Color,
            "Opaque foreground color for text and underline. Select a swatch or enter #RRGGBB in the dialog."),
        P("text.backColor", "BackColor", "Appearance", PropertyValueKind.Color,
            "Background fill: transparent by default, or an opaque RGB color. Clear removes the fill."),
        P("text.justification", "Justification", "Appearance", PropertyValueKind.Choice, "Align text to the left, center, or right of its bounds."),
        P("text.font", "Font", "Appearance", PropertyValueKind.Compound, "Expand Font to edit individual attributes, or choose the ellipsis (...) for a modal Font dialog with live preview. The portable PDF renderer supports Helvetica, Times and Courier."),
        P("text.family", "Name", "Appearance", PropertyValueKind.Choice, "Font family. Only three portable PDF standard families are currently supported.", "text.font"),
        P("text.size", "Size", "Appearance", PropertyValueKind.Number, "Font size in typographic points, independent of page measurement units.", "text.font"),
        P("text.bold", "Bold", "Appearance", PropertyValueKind.Boolean, "Render the text with the bold font face.", "text.font"),
        P("text.italic", "Italic", "Appearance", PropertyValueKind.Boolean, "Render the text with the italic font face.", "text.font"),
        P("text.underline", "Underline", "Appearance", PropertyValueKind.Boolean, "Underline the rendered text.", "text.font")
    ];

    /// <summary>Line stroke appearance; line styles are output-neutral.</summary>
    public static IReadOnlyList<DesignerProperty> Line { get; } =
    [
        P("line.strokeColor", "Line color", "Appearance", PropertyValueKind.Color,
            "Opaque RGB stroke color. A line has no background fill."),
        P("line.strokeWidth", "Weight (pt)", "Appearance", PropertyValueKind.Number,
            "Stroke weight in physical points (0.25–32), regardless of the report's measurement units."),
        P("line.style", "Line style", "Appearance", PropertyValueKind.Choice,
            "Solid, dashed, dotted, double, or split (20% centered gap).")
    ];

    /// <summary>Rectangle fill and outline appearance, including borderless rectangles.</summary>
    public static IReadOnlyList<DesignerProperty> Rectangle { get; } =
    [
        P("rectangle.backColor", "BackColor", "Appearance", PropertyValueKind.Color,
            "Optional rectangle fill; transparent by default. Clear removes the fill."),
        P("rectangle.borderVisible", "Show border", "Appearance", PropertyValueKind.Boolean,
            "Hide the rectangle outline without removing its background fill."),
        P("rectangle.borderColor", "Border color", "Appearance", PropertyValueKind.Color,
            "Opaque RGB outline color."),
        P("rectangle.borderWidth", "Weight (pt)", "Appearance", PropertyValueKind.Number,
            "Border weight in physical points (0.25–32)."),
        P("rectangle.borderStyle", "Border style", "Appearance", PropertyValueKind.Choice,
            "Solid, dashed, dotted, double, or split (center gap on each side).")
    ];

    /// <summary>Runtime picture field properties.</summary>
    public static IReadOnlyList<DesignerProperty> Picture { get; } =
    [
        P("picture.asset", "Sample asset key", "Data", PropertyValueKind.String, "Optional design-time picture asset key; application runtime image data is supplied separately."),
        P("picture.fit", "Image scaling", "Appearance", PropertyValueKind.Choice,
            "Used only when Auto Size Image is off: contain (keep aspect) or stretch."),
        P("picture.autoSizeImage", "Auto Size Image", "Behavior", PropertyValueKind.Boolean,
            "Draw a runtime image at its natural 96-DPI screen size and expand the section if Expandable is enabled.")
    ];

    /// <summary>Vector chart properties currently supported by the renderers.</summary>
    public static IReadOnlyList<DesignerProperty> Chart { get; } =
    [
        P("chart.kind", "Chart type", "Appearance", PropertyValueKind.Choice, "Select a vector chart type (bar, column, line, area, step, pie, doughnut, scatter, or radar)."),
        P("chart.alignment", "Legacy alignment", "Appearance", PropertyValueKind.Choice,
            "Optional original 0=Horizontal, 1=Vertical for Bar/Column. Automatic preserves chart-type orientation."),
        P("chart.xAxisAlignment", "X-axis tick rotation (°)", "Appearance", PropertyValueKind.Number,
            "Original XAxisAlignment: clockwise tick-label rotation in degrees (0–359); zero preserves old layout."),
        P("chart.quadrant", "Quadrant", "Scale", PropertyValueKind.Choice,
            "Original 0=Automatic, 1=+X/+Y, 2=-X/+Y, 3=+X/-Y, 4=-X/-Y; signed values require runtime opt-in. 2/4 require Scatter."),
        P("chart.labels", "Show labels", "Appearance", PropertyValueKind.Boolean, "Display category labels when drawing the chart."),
        P("chart.title", "Title", "Appearance", PropertyValueKind.String, "Optional chart title, 80 printable ASCII characters maximum."),
        P("chart.xAxis", "X axis label", "Appearance", PropertyValueKind.String, "Optional horizontal-axis caption."),
        P("chart.yAxis", "Y axis label", "Appearance", PropertyValueKind.String, "Value-axis caption; displayed above the plot in the initial compatibility increment."),
        P("chart.grid", "Grid lines", "Appearance", PropertyValueKind.Boolean, "Add quantitative grid lines to supported Cartesian charts."),
        P("chart.appearance3D", "3-D appearance", "Appearance", PropertyValueKind.Boolean, "Shade depth faces for Bar, Column, Line, and Pie; no 3-D for XY Scatter."),
        P("chart.depthRatio", "Depth ratio", "Appearance", PropertyValueKind.Number, "Relative chart depth from 0.02 to 0.30 (default 0.10)."),
        P("chart.customAxis", "Custom axis scale", "Scale", PropertyValueKind.Boolean,
            "Enable explicit value-axis limits; clear to restore automatic scaling for existing reports."),
        P("chart.axisMinimum", "Axis minimum", "Scale", PropertyValueKind.Number,
            "Optional signed minimum when Quadrant is configured; otherwise 0 or greater. Enter all three limits together."),
        P("chart.axisMaximum", "Axis maximum", "Scale", PropertyValueKind.Number,
            "Optional value-axis maximum, greater than minimum. Data must fit inside the explicit range."),
        P("chart.axisInterval", "Axis interval", "Scale", PropertyValueKind.Number,
            "Optional positive interval between value-axis tick marks. Set all three or leave all blank.")
    ];

    /// <summary>Validate property identity and the parent-child hierarchy without a UI host.</summary>
    public static void Validate(IReadOnlyList<DesignerProperty> definitions)
    {
        if (definitions.GroupBy(d => d.Key, StringComparer.Ordinal).Any(g => g.Count() != 1))
            throw new ArgumentException("Duplicate property key in the descriptor list.");
        foreach (var definition in definitions.Where(d => d.ParentKey is not null))
            if (!definitions.Any(p => p.Key == definition.ParentKey && p.Kind == PropertyValueKind.Compound))
                throw new ArgumentException($"Missing compound parent for '{definition.Key}'.");
    }
}
