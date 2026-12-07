namespace VisualReports.Core;

/// <summary>Original Visual Reports text-field pen styles, retaining the VB6 enumeration values (0–6).
/// Not equivalent to the newer, independently numbered line/rectangle <see cref="StrokeStyle"/>.</summary>
public enum TextBorderStyle
{
    /// <summary>Continuous line.</summary>
    Solid = 0,
    /// <summary>Dashed line.</summary>
    Dash = 1,
    /// <summary>Dotted line.</summary>
    Dot = 2,
    /// <summary>Alternating dash and dot.</summary>
    DashDot = 3,
    /// <summary>Alternating dash and two dots.</summary>
    DashDotDot = 4,
    /// <summary>Transparent pen, even if BorderVisible is true.</summary>
    Transparent = 5,
    /// <summary>Continuous line drawn inside the text field's bounds.</summary>
    InsideSolid = 6
}

/// <summary>Mapping historical text pen semantics to output-neutral vector strokes.</summary>
public static class TextBorderGeometry
{
    /// <summary>Null denotes a transparent border; otherwise returns the renderer stroke style.</summary>
    public static StrokeStyle? Stroke(TextBorderStyle style) => style switch
    {
        TextBorderStyle.Solid => StrokeStyle.Solid,
        TextBorderStyle.Dash => StrokeStyle.Dashed,
        TextBorderStyle.Dot => StrokeStyle.Dotted,
        TextBorderStyle.DashDot => StrokeStyle.DashDot,
        TextBorderStyle.DashDotDot => StrokeStyle.DashDotDot,
        TextBorderStyle.Transparent => null,
        TextBorderStyle.InsideSolid => StrokeStyle.Solid,
        _ => throw new ArgumentOutOfRangeException(nameof(style))
    };

    /// <summary>Inside-solid puts the full stroke within field geometry; other styles retain centerline bounds.</summary>
    public static StrokeBox Outline(FieldBounds bounds, double weight, TextBorderStyle style)
    {
        if (style != TextBorderStyle.InsideSolid) return new(bounds.X, bounds.Y, bounds.Width, bounds.Height);
        var inset = Math.Min(weight / 2, Math.Min(bounds.Width, bounds.Height) / 2);
        return new(bounds.X + inset, bounds.Y + inset, Math.Max(0, bounds.Width - 2 * inset),
            Math.Max(0, bounds.Height - 2 * inset));
    }
}
