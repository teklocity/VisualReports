using System.Text.Json;
using System.Text.Json.Serialization;

namespace VisualReports.Core;

/// <summary>Experimental versioned JSON report-definition codec for the built-in field types.</summary>
/// <remarks>
/// This is a new report format, not the legacy binary .vrd format. Unknown field types,
/// unexpected properties and unsupported versions are rejected rather than silently discarded.
/// The v1 format has not been approved for long-term compatibility or third-party field codecs.
/// </remarks>
public static class DefinitionJson
{
    /// <summary>Current experimental schema version.</summary>
    public const int CurrentVersion = 1;
    /// <summary>Stable document kind marker (independent of C# assembly or class names).</summary>
    public const string Format = "visualreports.definition";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow
    };

    /// <summary>Serialize a validated report definition with an explicit format and version marker.</summary>
    /// <exception cref="NotSupportedException">The report contains an unsupported field definition type.</exception>
    public static string ToJson(ReportDefinition definition)
    {
        ReportDefinitionValidator.Validate(definition);
        var dto = new DocumentDto(Format, CurrentVersion, definition.Name, definition.Page,
            definition.Sections.Select(s => new SectionDto(s.Name, s.Height, s.KeepTogether, s.Expandable,
                s.Fields.Select(ToFieldDto).ToList())).ToList());
        return JsonSerializer.Serialize(dto, Options);
    }

    /// <summary>Read and strictly validate a versioned report definition without executing runtime code.</summary>
    /// <exception cref="NotSupportedException">Unsupported format version or field type.</exception>
    public static ReportDefinition FromJson(string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        var dto = JsonSerializer.Deserialize<DocumentDto>(content, Options)
            ?? throw new JsonException("Definition document cannot be null.");
        if (dto.Format != Format || dto.Version != CurrentVersion)
            throw new NotSupportedException($"Unsupported report definition format/version: {dto.Format}/{dto.Version}.");
        if (dto.Page is null || dto.Sections is null) throw new JsonException("Missing report page or sections.");
        var definition = new ReportDefinition(dto.Name, dto.Page,
            dto.Sections.Select(s => new SectionDefinition(s.Name, s.Height,
                (s.Fields ?? throw new JsonException("Missing fields.")).Select(FromFieldDto).ToList(),
                s.KeepTogether, s.Expandable)).ToList());
        ReportDefinitionValidator.Validate(definition);
        return definition;
    }

    private static FieldDto ToFieldDto(IReportField field) => field switch
    {
        TextField t => new(t.TypeId, t.Name, t.Bounds, t.FontSize, t.DefaultValue, t.WordWrap, t.Bold, t.Italic, t.Underline, t.Justification, FontFamily: t.FontFamily, ForeColor: t.ForeColor, FontName: t.FontName, BackColor: t.BackColor,
            BorderVisible: t.BorderVisible, BorderColor: t.BorderColor, BorderWidth: t.BorderWidth,
            LimitSize: t.LimitSize, TextBorderStyle: t.BorderStyle),
        LineField l => new(l.TypeId, l.Name, l.Bounds, null, null, null, null, null, null, null,
            StrokeColor: l.StrokeColor, StrokeWidth: l.StrokeWidth, StrokeStyle: l.Style),
        RectangleField r => new(r.TypeId, r.Name, r.Bounds, null, null, null, null, null, null, null,
            BackColor: r.BackColor, BorderVisible: r.BorderVisible, BorderColor: r.BorderColor,
            BorderWidth: r.BorderWidth, BorderStyle: r.BorderStyle),
        PictureField p => new(p.TypeId, p.Name, p.Bounds, null, null, null, null, null, null, null,
            p.Fit, p.AssetKey, AutoSizeImage: p.AutoSizeImage),
        ChartField ch => new(ch.TypeId, ch.Name, ch.Bounds, null, null, null, null, null, null, null,
            null, null, ch.Kind, ch.ShowLegend, ChartTitle: ch.Title,
            ChartXAxisLabel: ch.XAxisLabel, ChartYAxisLabel: ch.YAxisLabel, ChartGridLines: ch.GridLines,
            ChartAppearance3D: ch.Appearance3D, ChartDepthRatio: ch.DepthRatio,
            ChartAxisMinimum: ch.AxisMinimum, ChartAxisMaximum: ch.AxisMaximum,
            ChartAxisInterval: ch.AxisInterval, ChartAlignment: ch.Alignment, ChartQuadrant: ch.Quadrant,
            ChartXAxisAlignment: ch.XAxisAlignment == 0 ? null : ch.XAxisAlignment),
        _ => throw new NotSupportedException($"No approved JSON codec for field type '{field.TypeId}'.")
    };

    private static IReportField FromFieldDto(FieldDto f) => f.TypeId switch
    {
        "text" when f.FontSize is not null && f.DefaultValue is not null && f.WordWrap is not null &&
            f.Fit is null && f.AssetKey is null && f.AutoSizeImage is null && f.Kind is null && f.ShowLegend is null &&
            f.StrokeColor is null && f.StrokeWidth is null && f.StrokeStyle is null && f.BorderStyle is null
 && f.ChartTitle is null && f.ChartXAxisLabel is null &&
            f.ChartYAxisLabel is null && f.ChartGridLines is null && f.ChartAppearance3D is null && f.ChartDepthRatio is null &&
            f.ChartAxisMinimum is null && f.ChartAxisMaximum is null && f.ChartAxisInterval is null && f.ChartAlignment is null && f.ChartQuadrant is null && f.ChartXAxisAlignment is null            => new TextField(f.Name, f.Bounds, f.FontSize.Value, f.DefaultValue, f.WordWrap.Value,
                f.Bold ?? false, f.Italic ?? false, f.Underline ?? false, f.Justification ?? TextJustification.Left,
                f.FontFamily ?? StandardFontFamily.Helvetica, f.ForeColor ?? RgbColor.Black, f.FontName, f.BackColor,
                f.LimitSize ?? false, f.BorderVisible ?? false, f.BorderWidth ?? 1,
                f.TextBorderStyle ?? TextBorderStyle.Solid, f.BorderColor),
        "line" when f.FontSize is null && f.DefaultValue is null && f.WordWrap is null &&
            f.Fit is null && f.AssetKey is null && f.AutoSizeImage is null && f.Kind is null && f.ShowLegend is null && f.Bold is null && f.Italic is null && f.Underline is null && f.Justification is null && f.FontFamily is null && f.ForeColor is null && f.FontName is null && f.BackColor is null && f.BorderVisible is null &&
            f.BorderColor is null && f.BorderWidth is null && f.BorderStyle is null && f.LimitSize is null && f.TextBorderStyle is null
 && f.ChartTitle is null && f.ChartXAxisLabel is null &&
            f.ChartYAxisLabel is null && f.ChartGridLines is null && f.ChartAppearance3D is null && f.ChartDepthRatio is null &&
            f.ChartAxisMinimum is null && f.ChartAxisMaximum is null && f.ChartAxisInterval is null && f.ChartAlignment is null && f.ChartQuadrant is null && f.ChartXAxisAlignment is null            => new LineField(f.Name, f.Bounds, f.StrokeColor ?? RgbColor.Black,
                f.StrokeWidth ?? 1, f.StrokeStyle ?? StrokeStyle.Solid),
        "picture" when f.FontSize is null && f.DefaultValue is null && f.WordWrap is null &&
            f.Bold is null && f.Italic is null && f.Underline is null && f.Justification is null && f.FontFamily is null && f.ForeColor is null && f.FontName is null && f.Kind is null && f.ShowLegend is null && f.BackColor is null && f.StrokeColor is null &&
            f.StrokeWidth is null && f.StrokeStyle is null && f.BorderVisible is null && f.BorderColor is null &&
            f.BorderWidth is null && f.BorderStyle is null && f.LimitSize is null && f.TextBorderStyle is null
 && f.ChartTitle is null && f.ChartXAxisLabel is null &&
            f.ChartYAxisLabel is null && f.ChartGridLines is null && f.ChartAppearance3D is null && f.ChartDepthRatio is null &&
            f.ChartAxisMinimum is null && f.ChartAxisMaximum is null && f.ChartAxisInterval is null && f.ChartAlignment is null && f.ChartQuadrant is null && f.ChartXAxisAlignment is null            => new PictureField(f.Name, f.Bounds, f.Fit ?? PictureFit.Contain, f.AssetKey, f.AutoSizeImage ?? false),
        "chart" when f.FontSize is null && f.DefaultValue is null && f.WordWrap is null &&
            f.Bold is null && f.Italic is null && f.Underline is null && f.Justification is null && f.FontFamily is null && f.ForeColor is null && f.FontName is null && f.BackColor is null && f.StrokeColor is null &&
            f.Fit is null && f.AssetKey is null && f.AutoSizeImage is null && f.StrokeWidth is null && f.StrokeStyle is null &&
            f.BorderVisible is null && f.BorderColor is null && f.BorderWidth is null && f.BorderStyle is null &&
            f.LimitSize is null && f.TextBorderStyle is null =>
            new ChartField(f.Name, f.Bounds, f.Kind ?? ChartKind.Bar, f.ShowLegend ?? true,
                f.ChartTitle, f.ChartXAxisLabel, f.ChartYAxisLabel, f.ChartGridLines ?? false,
                f.ChartAppearance3D ?? false, f.ChartDepthRatio ?? 0.10,
                f.ChartAxisMinimum, f.ChartAxisMaximum, f.ChartAxisInterval, f.ChartAlignment, f.ChartQuadrant, f.ChartXAxisAlignment ?? 0),
        "rectangle" when f.FontSize is null && f.DefaultValue is null && f.WordWrap is null &&
            f.Fit is null && f.AssetKey is null && f.AutoSizeImage is null && f.Kind is null && f.ShowLegend is null && f.Bold is null && f.Italic is null && f.Underline is null && f.Justification is null && f.FontFamily is null && f.ForeColor is null && f.FontName is null && f.StrokeColor is null && f.StrokeWidth is null && f.StrokeStyle is null &&
            f.LimitSize is null && f.TextBorderStyle is null
 && f.ChartTitle is null && f.ChartXAxisLabel is null &&
            f.ChartYAxisLabel is null && f.ChartGridLines is null && f.ChartAppearance3D is null && f.ChartDepthRatio is null &&
            f.ChartAxisMinimum is null && f.ChartAxisMaximum is null && f.ChartAxisInterval is null && f.ChartAlignment is null && f.ChartQuadrant is null && f.ChartXAxisAlignment is null            => new RectangleField(f.Name, f.Bounds, f.BackColor, f.BorderVisible ?? true,
                f.BorderColor ?? RgbColor.Black, f.BorderWidth ?? 1, f.BorderStyle ?? StrokeStyle.Solid),
        _ => throw new NotSupportedException($"Unrecognized or malformed field type '{f.TypeId}'.")
    };

    private sealed record DocumentDto(string Format, int Version, string Name, PageSettings Page, List<SectionDto> Sections);
    private sealed record SectionDto(string Name, double Height, bool KeepTogether, bool Expandable, List<FieldDto> Fields);
    private sealed record FieldDto(string TypeId, string Name, FieldBounds Bounds, double? FontSize,
        string? DefaultValue, bool? WordWrap, bool? Bold = null, bool? Italic = null,
        bool? Underline = null, TextJustification? Justification = null,
        PictureFit? Fit = null, string? AssetKey = null, ChartKind? Kind = null, bool? ShowLegend = null,
        StandardFontFamily? FontFamily = null, RgbColor? ForeColor = null, string? FontName = null,
        RgbColor? BackColor = null, RgbColor? StrokeColor = null,
        double? StrokeWidth = null, StrokeStyle? StrokeStyle = null,
        bool? BorderVisible = null, RgbColor? BorderColor = null,
        double? BorderWidth = null, StrokeStyle? BorderStyle = null,
        bool? LimitSize = null, TextBorderStyle? TextBorderStyle = null, bool? AutoSizeImage = null,
        string? ChartTitle = null, string? ChartXAxisLabel = null,
        string? ChartYAxisLabel = null, bool? ChartGridLines = null,
        bool? ChartAppearance3D = null, double? ChartDepthRatio = null,
        double? ChartAxisMinimum = null, double? ChartAxisMaximum = null, double? ChartAxisInterval = null,
        ChartAlignment? ChartAlignment = null, ChartQuadrant? ChartQuadrant = null,
        short? ChartXAxisAlignment = null);
}
