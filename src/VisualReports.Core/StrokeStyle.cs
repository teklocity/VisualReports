namespace VisualReports.Core;

/// <summary>Output-independent border and line pattern. Split denotes a deliberate center gap.</summary>
public enum StrokeStyle
{
    /// <summary>One uninterrupted stroke (legacy default).</summary>
    Solid = 0,
    /// <summary>Alternating long strokes and spaces.</summary>
    Dashed = 1,
    /// <summary>Round dots separated by spaces.</summary>
    Dotted = 2,
    /// <summary>Two parallel strokes, separated by a gap.</summary>
    Double = 3,
    /// <summary>Two aligned solid parts with an open middle 20 percent.</summary>
    Split = 4,
    /// <summary>Alternating dash and dot, used by historical text-field borders.</summary>
    DashDot = 5,
    /// <summary>Alternating dash and two dots, used by historical text-field borders.</summary>
    DashDotDot = 6
}

/// <summary>One straight stroke path segment in physical points.</summary>
public readonly record struct StrokeSegment(double X1, double Y1, double X2, double Y2);

/// <summary>One closed, axis-aligned outline in physical points.</summary>
public readonly record struct StrokeBox(double X, double Y, double Width, double Height);

/// <summary>Pure drawing geometry reused by PDF, preview, Skia, and the Designer.</summary>
public static class StrokeGeometry
{
    /// <summary>Resolve double/split semantics without depending on a rendering backend.</summary>
    public static IReadOnlyList<StrokeSegment> Line(double x1, double y1, double x2, double y2,
        double weight, StrokeStyle style)
    {
        if (style == StrokeStyle.Split)
        {
            var dx = x2 - x1; var dy = y2 - y1;
            return [new(x1, y1, x1 + dx * .4, y1 + dy * .4),
                new(x1 + dx * .6, y1 + dy * .6, x2, y2)];
        }
        if (style == StrokeStyle.Double)
        {
            var dx = x2 - x1; var dy = y2 - y1;
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length < .000001) return [new(x1, y1, x2, y2)];
            var offsetX = -dy / length * weight;
            var offsetY = dx / length * weight;
            return [new(x1 + offsetX, y1 + offsetY, x2 + offsetX, y2 + offsetY),
                new(x1 - offsetX, y1 - offsetY, x2 - offsetX, y2 - offsetY)];
        }
        return [new(x1, y1, x2, y2)];
    }

    /// <summary>Return one outline, or two concentric outlines for a double border.</summary>
    public static IReadOnlyList<StrokeBox> Rectangle(double x, double y, double width, double height,
        double weight, StrokeStyle style)
    {
        var outer = new StrokeBox(x, y, width, height);
        if (style != StrokeStyle.Double) return [outer];
        var inset = Math.Min(weight * 2, Math.Min(width, height) / 4);
        return [outer, new(x + inset, y + inset, width - 2 * inset, height - 2 * inset)];
    }

    /// <summary>Return four closed-outline edges in clockwise order.</summary>
    public static IReadOnlyList<StrokeSegment> RectangleEdges(double x, double y, double width, double height)
        => [new(x, y, x + width, y), new(x + width, y, x + width, y + height),
            new(x + width, y + height, x, y + height), new(x, y + height, x, y)];
}
