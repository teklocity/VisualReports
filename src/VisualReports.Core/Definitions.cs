namespace VisualReports.Core;

/// <summary>Physical page geometry expressed in PDF points (72 points per inch).</summary>
/// <param name="Width">Page width in points.</param>
/// <param name="Height">Page height in points.</param>
/// <param name="MarginLeft">Left page margin.</param>
/// <param name="MarginTop">Top page margin.</param>
/// <param name="MarginRight">Right page margin.</param>
/// <param name="MarginBottom">Bottom page margin.</param>
public sealed record PageSettings(double Width = 612, double Height = 792,
    double MarginLeft = 48, double MarginTop = 48,
    double MarginRight = 48, double MarginBottom = 48)
{
    /// <summary>Height available to the body, before an optional footer reservation; computed, not persisted.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double UsableHeight => Height - MarginTop - MarginBottom;
}

/// <summary>Field position relative to the section's origin, in points.</summary>
/// <param name="X">Distance from left section edge.</param>
/// <param name="Y">Distance from top section edge.</param>
/// <param name="Width">Field width in points.</param>
/// <param name="Height">Field height in points.</param>
public readonly record struct FieldBounds(double X, double Y, double Width, double Height);

/// <summary>Stable design-time contract for a report field, independent of rendering backends.</summary>
public interface IReportField
{
    /// <summary>Unique name within the containing section; used for developer value assignment.</summary>
    string Name { get; }
    /// <summary>Stable extensibility identifier; not a CLR type or assembly name.</summary>
    string TypeId { get; }
    /// <summary>Position and dimensions relative to its containing section.</summary>
    FieldBounds Bounds { get; }
}

/// <summary>Supported standard-font horizontal text justification; stable definition semantics.</summary>
public enum TextJustification
{
    /// <summary>Place text at the left field edge.</summary>
    Left = 0,
    /// <summary>Center each rendered line within the field bounds.</summary>
    Center = 1,
    /// <summary>Place each rendered line at the right field edge.</summary>
    Right = 2
}

/// <summary>Selectable families supported by the dependency-free PDF Standard 14 typeface renderer.</summary>
/// <remarks>These are exact PDF base-font contracts, not an enumeration of installed operating-system fonts.</remarks>
public enum StandardFontFamily
{
    /// <summary>Standard PDF sans-serif Helvetica family (default for historical definitions).</summary>
    Helvetica = 0,
    /// <summary>Standard PDF Times-Roman serif family.</summary>
    Times = 1,
    /// <summary>Standard PDF fixed-width Courier family.</summary>
    Courier = 2
}

/// <summary>Text field definition; runtime text values live only within a report execution.</summary>
/// <param name="Name">Name unique within the section.</param>
/// <param name="Bounds">Position and dimensions in points.</param>
/// <param name="FontSize">Font size in physical points.</param>
/// <param name="DefaultValue">Text used before the caller assigns a runtime value or after clearing.</param>
/// <param name="WordWrap">Whether to wrap within <paramref name="Bounds"/> width.</param>
/// <param name="Bold">Use the bold face of the selected supported standard family.</param>
/// <param name="Italic">Use the italic or oblique face of the selected supported standard family.</param>
/// <param name="Underline">Draw a line under each rendered text line.</param>
/// <param name="Justification">Align each rendered line within the field's width.</param>
/// <param name="FontFamily">Selected standard font family currently supported by the direct PDF writer.</param>
/// <param name="ForeColor">Text and underline foreground color, opaque RGB; defaults to black.</param>
/// <param name="FontName">Optional installed system font family, resolved by supporting renderers at execution time; no font file is embedded in the definition.</param>
/// <param name="BackColor">Optional opaque RGB background fill; null means transparent (legacy default).</param>
/// <param name="LimitSize">When WordWrap is disabled, truncate to the measured field width. When false,
/// permit non-wrapped overflow as in the original runtime.</param>
/// <param name="BorderVisible">Show the historical text-field outline; off by default.</param>
/// <param name="BorderWidth">Outline width in physical points. Also supplies a text inset.</param>
/// <param name="BorderStyle">Original VB6 text border style enumeration (not modern shape stroke numbering).</param>
/// <param name="BorderColor">Optional independent border color; null follows the original ForeColor behavior.</param>
public sealed record TextField(string Name, FieldBounds Bounds, double FontSize = 11,
    string DefaultValue = "", bool WordWrap = true, bool Bold = false, bool Italic = false,
    bool Underline = false, TextJustification Justification = TextJustification.Left,
    StandardFontFamily FontFamily = StandardFontFamily.Helvetica, RgbColor ForeColor = default,
    string? FontName = null, RgbColor? BackColor = null,
    bool LimitSize = false, bool BorderVisible = false, double BorderWidth = 1,
    TextBorderStyle BorderStyle = TextBorderStyle.Solid, RgbColor? BorderColor = null) : IReportField
{
    /// <inheritdoc />
    public string TypeId => "text";
}

/// <summary>Line field definition for line-based section decoration.</summary>
/// <param name="Name">Name unique within the section.</param>
/// <param name="Bounds">Line coordinates; X/Y origin and width/height delta in points.</param>
/// <param name="StrokeColor">Opaque RGB line stroke. Lines have no interior/background.</param>
/// <param name="StrokeWidth">Stroke weight in physical points; independent of the designer measurement unit.</param>
/// <param name="Style">Solid, dashed, dotted, double, or center-split line pattern.</param>
public sealed record LineField(string Name, FieldBounds Bounds, RgbColor StrokeColor = default,
    double StrokeWidth = 1, StrokeStyle Style = StrokeStyle.Solid) : IReportField
{
    /// <inheritdoc />
    public string TypeId => "line";
}

/// <summary>Rectangle field definition for visual decoration.</summary>
/// <param name="Name">Name unique within the section.</param>
/// <param name="Bounds">Rectangle geometry in points.</param>
/// <param name="BackColor">Optional opaque fill. Null preserves an unfilled rectangle.</param>
/// <param name="BorderVisible">Draw the rectangle outline when true (legacy default).</param>
/// <param name="BorderColor">Opaque RGB outline color.</param>
/// <param name="BorderWidth">Outline weight in typographic points.</param>
/// <param name="BorderStyle">Solid, dashed, dotted, double or split outline.</param>
public sealed record RectangleField(string Name, FieldBounds Bounds, RgbColor? BackColor = null,
    bool BorderVisible = true, RgbColor BorderColor = default, double BorderWidth = 1,
    StrokeStyle BorderStyle = StrokeStyle.Solid) : IReportField
{
    /// <inheritdoc />
    public string TypeId => "rectangle";
}

/// <summary>Picture placeholder; image bytes are supplied at execution time, not embedded in the definition.</summary>
/// <param name="Name">Developer-addressable field name.</param>
/// <param name="Bounds">Position and size in section-local physical points.</param>
/// <param name="Fit">Image fitting mode.</param>
/// <param name="AssetKey">Optional logical sample asset identifier (never a file or network path).</param>
/// <param name="AutoSizeImage">When true, draw the runtime image at its natural pixel size
/// using the legacy 96-DPI screen basis (0.75 points per pixel), and measure the actual
/// picture height for section expansion. An expandable section is required if the image
/// extends past the section's defined minimum height. False preserves the v1 fit behavior.</param>
public sealed record PictureField(string Name, FieldBounds Bounds, PictureFit Fit = PictureFit.Contain,
    string? AssetKey = null, bool AutoSizeImage = false) : IReportField
{
    /// <inheritdoc />
    public string TypeId => "picture";
}

/// <summary>Reusable, developer-addressable layout section; does not cause automatic scheduling.</summary>
/// <param name="Name">Section identifier.</param>
/// <param name="Height">Minimum height in points.</param>
/// <param name="Fields">Field definitions; each name must be unique within the section.</param>
/// <param name="KeepTogether">Move this section to a fresh page when it fits there but not on the current page.</param>
/// <param name="Expandable">Grow to fit multiline text and allow eligible content across pages.</param>
public sealed record SectionDefinition(string Name, double Height,
    IReadOnlyList<IReportField> Fields, bool KeepTogether = false, bool Expandable = false);

/// <summary>Reusable report design; it carries no runtime field values or data-provider dependency.</summary>
/// <param name="Name">Report identity.</param>
/// <param name="Page">Physical page configuration.</param>
/// <param name="Sections">Reusable sections explicitly printed by the calling application.</param>
public sealed record ReportDefinition(string Name, PageSettings Page,
    IReadOnlyList<SectionDefinition> Sections);

/// <summary>Rejects invalid definitions at the boundary before any pages are emitted.</summary>
public static class ReportDefinitionValidator
{
    /// <summary>Validates physical geometry, section names, field names and field bounding boxes.</summary>
    /// <exception cref="ArgumentException">The definition violates a required invariant.</exception>
    public static void Validate(ReportDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (string.IsNullOrWhiteSpace(definition.Name)) throw new ArgumentException("Report name is required.");
        var p = definition.Page;
        if (p is null || !ValidPositive(p.Width) || !ValidPositive(p.Height) ||
            !ValidNonnegative(p.MarginLeft) || !ValidNonnegative(p.MarginRight) ||
            !ValidNonnegative(p.MarginTop) || !ValidNonnegative(p.MarginBottom) ||
            p.Width <= p.MarginLeft + p.MarginRight || p.UsableHeight <= 0)
            throw new ArgumentException("Invalid page dimensions or margins.");
        if (definition.Sections is null || definition.Sections.Count == 0)
            throw new ArgumentException("At least one section is required.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in definition.Sections)
        {
            if (section is null || string.IsNullOrWhiteSpace(section.Name) || !names.Add(section.Name) ||
                !ValidPositive(section.Height) || section.Fields is null)
                throw new ArgumentException("Invalid section geometry or duplicate/blank section name.");
            var fieldNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in section.Fields)
            {
                if (f is null || string.IsNullOrWhiteSpace(f.Name) || string.IsNullOrWhiteSpace(f.TypeId) ||
                    !fieldNames.Add(f.Name) || !ValidNonnegative(f.Bounds.X) ||
                    !ValidNonnegative(f.Bounds.Y) || !ValidNonnegative(f.Bounds.Height) ||
                    !ValidPositive(f.Bounds.Width) || f.Bounds.X + f.Bounds.Width > p.Width - p.MarginLeft - p.MarginRight + 0.001)
                    throw new ArgumentException("Invalid field bounds, type or duplicate/blank field name.");
                if (f is TextField { BackColor: not null } or RectangleField { BackColor: not null } &&
                    !ValidPositive(f.Bounds.Height))
                    throw new ArgumentException("A filled field must have positive height.");
                if (f is LineField line && (!ValidStroke(line.StrokeWidth) || !Enum.IsDefined(line.Style)))
                    throw new ArgumentException("Invalid line width or style.");
                if (f is RectangleField rectangle && (!ValidStroke(rectangle.BorderWidth) || !Enum.IsDefined(rectangle.BorderStyle)))
                    throw new ArgumentException("Invalid rectangle border width or style.");
                if (f is PictureField pic && (!ValidPositive(pic.Bounds.Height) || !Enum.IsDefined(pic.Fit) ||
                    (pic.AssetKey is not null && (pic.AssetKey.Length > 160 || pic.AssetKey.Length == 0 ||
                    pic.AssetKey.Any(c => !(char.IsLetterOrDigit(c) || c is '.' or '_' or '-'))))))
                    throw new ArgumentException("Invalid picture fit or asset identifier.");
                if (f is ChartField ch && (!Enum.IsDefined(ch.Kind) || ch.Bounds.Width < 120 || ch.Bounds.Height < 85 ||
                    !ValidChartCaption(ch.Title, 80) || !ValidChartCaption(ch.XAxisLabel, 48) ||
                    !ValidChartCaption(ch.YAxisLabel, 48) ||
                    ch.XAxisAlignment < 0 || ch.XAxisAlignment > 359 ||
                    (ch.Kind is ChartKind.Pie or ChartKind.Doughnut or ChartKind.Radar &&
                     (ch.GridLines || !string.IsNullOrEmpty(ch.XAxisLabel) || !string.IsNullOrEmpty(ch.YAxisLabel))) ||
                    !ValidChartAxis(ch) ||
                    (ch.Quadrant is not null && ch.Appearance3D) ||
                    (ch.Quadrant is { } quadrant && (!Enum.IsDefined(quadrant) ||
                        ch.Kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or ChartKind.Area or ChartKind.StepLine or ChartKind.Scatter) ||
                        (quadrant is ChartQuadrant.Second or ChartQuadrant.Fourth && ch.Kind != ChartKind.Scatter))) ||
                    (ch.Alignment is not null && (!Enum.IsDefined(ch.Alignment.Value) ||
                     ch.Kind is not (ChartKind.Bar or ChartKind.Column))) ||
                    !double.IsFinite(ch.DepthRatio) || ch.DepthRatio < .02 || ch.DepthRatio > .30 ||
                    (ch.Appearance3D && ch.Kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or ChartKind.Pie))))
                    throw new ArgumentException("Invalid chart kind, bounds, captions, depth or unsupported style options.");
                if (f is TextField t && (!ValidPositive(t.FontSize) || t.FontSize > 200 ||
                    !ValidStroke(t.BorderWidth) || !Enum.IsDefined(t.BorderStyle) ||
                    (t.BorderVisible && !ValidPositive(t.Bounds.Height)) ||
                    !Enum.IsDefined(t.Justification) || !Enum.IsDefined(t.FontFamily) ||
                    (t.FontName is not null && (t.FontName.Length > 128 ||
                     t.FontName.Length == 0 || t.FontName != t.FontName.Trim() ||
                     t.FontName.Any(char.IsControl)))))
                    throw new ArgumentException("Invalid text font size or justification.");
            }
        }
    }
    private static bool ValidChartAxis(ChartField chart)
    {
        var configured = chart.AxisMinimum is not null || chart.AxisMaximum is not null || chart.AxisInterval is not null;
        if (!configured) return true; // preserves automatic scaling for existing reports
        if (chart.Kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or ChartKind.Area or ChartKind.StepLine or ChartKind.Scatter))
            return false;
        if (chart.AxisMinimum is not { } min || chart.AxisMaximum is not { } max ||
            chart.AxisInterval is not { } interval || !double.IsFinite(min) || !double.IsFinite(max) ||
            !double.IsFinite(interval) || min < -1e12 || max > 1e12 || max <= min || interval <= 0 ||
            (min < 0 && chart.Quadrant is null))
            return false;
        var steps = (max - min) / interval;
        return double.IsFinite(steps) && steps >= 1 && steps <= 32;
    }
    private static bool ValidChartCaption(string? caption, int maxLength)
        => caption is null || (caption.Length <= maxLength && caption.All(c => c >= 32 && c <= 126));
    private static bool ValidStroke(double v) => double.IsFinite(v) && v >= .25 && v <= 32;
    private static bool ValidPositive(double v) => double.IsFinite(v) && v > 0;
    private static bool ValidNonnegative(double v) => double.IsFinite(v) && v >= 0;
}
