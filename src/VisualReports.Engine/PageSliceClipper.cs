using VisualReports.Core;

namespace VisualReports.Engine;

/// <summary>Clips section-local vector drawings to one vertical page fragment. Pure geometry with
/// no page or printer dependencies; color and operation ordering are retained.</summary>
public static class PageSliceClipper
{
    private const double Epsilon = 0.000001;

    /// <summary>Return the portion of a filled rectangle inside [from,to), or null if invisible.</summary>
    public static DrawFilledRectangle? Fill(DrawFilledRectangle source, double from, double to)
    {
        var top = Math.Max(from, source.Y);
        var bottom = Math.Min(to, source.Y + source.Height);
        return source.Width > 0 && bottom - top > Epsilon
            ? source with { Y = top, Height = bottom - top } : null;
    }

    /// <summary>Clip a straight line to a horizontal strip; null when it has no visible length.</summary>
    public static DrawLine? Line(DrawLine source, double from, double to)
    {
        var dy = source.Y2 - source.Y1;
        if (Math.Abs(dy) < Epsilon)
            return source.Y1 >= from - Epsilon && source.Y1 <= to + Epsilon ? source : null;
        var t0 = Math.Max(0, Math.Min((from - source.Y1) / dy, (to - source.Y1) / dy));
        var t1 = Math.Min(1, Math.Max((from - source.Y1) / dy, (to - source.Y1) / dy));
        if (t1 - t0 < Epsilon) return null;
        return source with {
            X1 = source.X1 + (source.X2 - source.X1) * t0,
            Y1 = source.Y1 + dy * t0,
            X2 = source.X1 + (source.X2 - source.X1) * t1,
            Y2 = source.Y1 + dy * t1
        };
    }

    /// <summary>Clip a filled polygon against the strip using Sutherland–Hodgman edge clipping.</summary>
    public static DrawFilledPolygon? Polygon(DrawFilledPolygon source, double from, double to)
    {
        if (source.Vertices.Count < 3) return null;
        var vertices = ClipEdge(source.Vertices, from, true);
        vertices = ClipEdge(vertices, to, false);
        return vertices.Count >= 3 && Math.Abs(SignedArea(vertices)) > Epsilon
            ? source with { Vertices = vertices.ToArray() } : null;
    }

    private static List<VectorPoint> ClipEdge(IReadOnlyList<VectorPoint> input, double limit, bool minimum)
    {
        var output = new List<VectorPoint>();
        if (input.Count == 0) return output;
        var previous = input[^1];
        var prevInside = minimum ? previous.Y >= limit : previous.Y <= limit;
        foreach (var current in input)
        {
            var inside = minimum ? current.Y >= limit : current.Y <= limit;
            if (inside != prevInside)
            {
                var fraction = (limit - previous.Y) / (current.Y - previous.Y);
                output.Add(new VectorPoint(previous.X + fraction * (current.X - previous.X), limit));
            }
            if (inside) output.Add(current);
            previous = current;
            prevInside = inside;
        }
        return output;
    }
    private static double SignedArea(IReadOnlyList<VectorPoint> vertices)
    {
        double sum = 0;
        for (var i = 0; i < vertices.Count; i++)
        {
            var next = vertices[(i + 1) % vertices.Count];
            sum += vertices[i].X * next.Y - next.X * vertices[i].Y;
        }
        return sum / 2;
    }
}
