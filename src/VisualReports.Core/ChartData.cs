namespace VisualReports.Core;

/// <summary>Chart presentation style; report definitions hold layout, never business data.</summary>
public enum ChartKind
{
    /// <summary>Horizontal categorical bars, relative to a zero baseline.</summary>
    Bar = 0,
    /// <summary>Positive-only proportional circular sectors.</summary>
    Pie = 1,
    /// <summary>Vertical categorical columns.</summary>
    Column = 2,
    /// <summary>Connected categorical data points.</summary>
    Line = 3,
    /// <summary>Filled categorical trend with an outlined top.</summary>
    Area = 4,
    /// <summary>Proportional circular ring segments.</summary>
    Doughnut = 5,
    /// <summary>Explicit numeric X/Y coordinates; X is required for every point.</summary>
    Scatter = 6,
    /// <summary>Radial categorical values.</summary>
    Radar = 7,
    /// <summary>Stepwise horizontal/vertical categorical trend.</summary>
    StepLine = 8
}

/// <summary>Original Visual Charts categorical orientation values: 0 horizontal, 1 vertical.</summary>
public enum ChartAlignment
{
    /// <summary>Bars extend horizontally across the chart.</summary>
    Horizontal = 0,
    /// <summary>Columns extend vertically from the category axis.</summary>
    Vertical = 1
}

/// <summary>Original Visual Charts signed-axis quadrants: 0 automatic, 1 (+X,+Y),
/// 2 (-X,+Y), 3 (+X,-Y), 4 (-X,-Y).</summary>
public enum ChartQuadrant
{
    /// <summary>Choose the quadrant from the signs of supplied X/Y data.</summary>
    Automatic = 0,
    /// <summary>Positive X, positive Y.</summary>
    First = 1,
    /// <summary>Negative X, positive Y.</summary>
    Second = 2,
    /// <summary>Positive X, negative Y.</summary>
    Third = 3,
    /// <summary>Negative X, negative Y.</summary>
    Fourth = 4
}

/// <summary>One category and its numeric value, supplied by the host application.</summary>
/// <param name="Label">A short printable-ASCII caption for the current standard-font renderer.</param>
/// <param name="Value">Finite numeric value; signed values require opt-in when constructing ChartData.</param>
/// <param name="X">Optional explicit finite horizontal coordinate, required for Scatter charts.</param>
public sealed record ChartPoint(string Label, double Value, double? X = null);

/// <summary>Immutable, per-execution categorical data; does not access files, SQL or external services.</summary>
/// <remarks>Supports 1–16 categorical or X/Y points, ASCII captions, and at least one nonzero Y value. Geometry validates high-density layouts before rendering; no implicit data fetching.</remarks>
public sealed class ChartData
{
    private readonly IReadOnlyList<ChartPoint> _points;
    /// <summary>Copy and validate caller-provided chart values to prevent subsequent mutation.</summary>
    public ChartData(IEnumerable<ChartPoint> points, bool allowSigned = false)
    {
        ArgumentNullException.ThrowIfNull(points);
        var copy = points.ToArray();
        if (copy.Length is < 1 or > 16 || copy.All(p => p is null || p.Value == 0))
            throw new ArgumentException("Chart requires 1–16 categories and at least one nonzero value.", nameof(points));
        foreach (var p in copy)
        {
            if (p is null || string.IsNullOrWhiteSpace(p.Label) || p.Label.Length > 30 ||
                p.Label.Any(c => c < 32 || c > 126) || !double.IsFinite(p.Value) || (p.Value < 0 && !allowSigned) || Math.Abs(p.Value) > 1e12 ||
                (p.X is { } x && (!double.IsFinite(x) || Math.Abs(x) > 1e12)))
                throw new ArgumentException("Invalid chart label or numeric value.", nameof(points));
        }
        _points = Array.AsReadOnly(copy);
        _allowSigned = allowSigned;
    }
    /// <summary>Validated, read-only series snapshot.</summary>
    public IReadOnlyList<ChartPoint> Points => _points;
    /// <summary>Explicit caller opt-in to signed numeric values; unchanged default is positive-only.</summary>
    public bool AllowSigned => _allowSigned;
    private readonly bool _allowSigned;
}

/// <summary>Chart layout field; its values are assigned with ReportExecution.SetValue at runtime.</summary>
/// <param name="Name">Field identifier in the containing section.</param>
/// <param name="Bounds">Chart box in section-local physical points.</param>
/// <param name="Kind">Vector chart style.</param>
/// <param name="ShowLegend">Include category labels; current renderer does not offer custom fonts.</param>
/// <param name="Title">Optional printable-ASCII title; stored as layout metadata, not a runtime value.</param>
/// <param name="XAxisLabel">Optional horizontal-axis caption.</param>
/// <param name="YAxisLabel">Optional value-axis caption (rendered horizontally above the axis in this phase).</param>
/// <param name="GridLines">Enable subdued quantitative grid lines for supported Cartesian plots.</param>
/// <param name="Appearance3D">Optional output-neutral, shaded depth appearance for supported legacy chart styles.</param>
/// <param name="DepthRatio">Relative depth ratio, between 0.02 and 0.30; used only when 3-D is enabled.</param>
/// <param name="AxisMinimum">Optional explicit value-axis minimum; set all three axis limits together.</param>
/// <param name="AxisMaximum">Optional explicit value-axis maximum, greater than the minimum.</param>
/// <param name="AxisInterval">Optional positive value-axis tick interval; at most 32 steps.</param>
/// <param name="Alignment">Optional historical orientation for Bar and Column; null preserves ChartKind geometry.</param>
/// <param name="Quadrant">Optional historical signed axis placement; null preserves existing positive-only drawing.</param>
/// <param name="XAxisAlignment">Original degree-based X-axis tick-label rotation, from 0 through 359; zero retains previous rendering.</param>
public sealed record ChartField(string Name, FieldBounds Bounds, ChartKind Kind = ChartKind.Bar,
    bool ShowLegend = true, string? Title = null, string? XAxisLabel = null,
    string? YAxisLabel = null, bool GridLines = false,
    bool Appearance3D = false, double DepthRatio = 0.10,
    double? AxisMinimum = null, double? AxisMaximum = null, double? AxisInterval = null,
    ChartAlignment? Alignment = null, ChartQuadrant? Quadrant = null, short XAxisAlignment = 0) : IReportField
{
    /// <inheritdoc />
    public string TypeId => "chart";
}

/// <summary>Normalized vector fill color shared by all renderers.</summary>
/// <param name="R">Red channel (0–255).</param>
/// <param name="G">Green channel (0–255).</param>
/// <param name="B">Blue channel (0–255).</param>
public readonly record struct RgbColor(byte R, byte G, byte B)
{
    /// <summary>Default text and stroke color.</summary>
    public static RgbColor Black => new(0, 0, 0);
    /// <summary>Uppercase six-digit CSS-style RGB representation; no transparency channel.</summary>
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
    /// <summary>Parse exactly #RRGGBB; culture-independent and safe for report metadata.</summary>
    public static bool TryParseHex(string? value, out RgbColor color)
    {
        color = Black;
        if (value is null || value.Length != 7 || value[0] != '#') return false;
        if (!byte.TryParse(value.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out var red) ||
            !byte.TryParse(value.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out var green) ||
            !byte.TryParse(value.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out var blue)) return false;
        color = new RgbColor(red, green, blue);
        return true;
    }
    /// <summary>Parse #RRGGBB or fail rather than silently substituting another color.</summary>
    public static RgbColor ParseHex(string? value) => TryParseHex(value, out var color)
        ? color : throw new FormatException("Color must use #RRGGBB (six hexadecimal digits).");
}

/// <summary>Section/page-local vertex expressed in physical points.</summary>
/// <param name="X">Horizontal coordinate.</param>
/// <param name="Y">Vertical coordinate.</param>
public readonly record struct VectorPoint(double X, double Y);
