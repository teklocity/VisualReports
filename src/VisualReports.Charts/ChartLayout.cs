using System.Globalization;
using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Output-neutral, absolute section-local chart drawing primitive.</summary>
public abstract record ChartPrimitive;

/// <summary>Solid-colored chart rectangle.</summary>
public sealed record ChartBar(double X, double Y, double Width, double Height, RgbColor Color) : ChartPrimitive;

/// <summary>Solid-colored closed chart polygon; used for pie sectors.</summary>
public sealed record ChartSector(IReadOnlyList<VectorPoint> Vertices, RgbColor Color) : ChartPrimitive;

/// <summary>One color-preserving vector stroke in chart coordinates.</summary>
public sealed record ChartStroke(double X1, double Y1, double X2, double Y2, RgbColor Color) : ChartPrimitive;

/// <summary>Caption baseline in section-local points.</summary>
public sealed record ChartCaption(string Text, double X, double BaselineY, double Size, double RotationDegrees = 0, bool IsXAxisTick = false) : ChartPrimitive;

/// <summary>Reusable vector chart layout independent of UI frameworks and PDF output.</summary>
/// <remarks>Contains no report scheduling or datasource logic; all geometry remains output-neutral.</remarks>
public static partial class ChartLayout
{
    private static readonly RgbColor[] Palette =
    [
        new(32, 104, 171), new(45, 151, 127), new(230, 143, 53), new(147, 102, 190),
        new(205, 82, 93), new(62, 165, 188), new(148, 172, 77), new(183, 116, 152),
        new(119, 89, 170), new(183, 130, 57), new(55, 128, 125), new(199, 95, 139),
        new(94, 122, 184), new(160, 110, 62), new(86, 155, 86), new(175, 105, 104)
    ];
    /// <summary>Plan shapes and labels inside the supplied chart box; no I/O or external resources.</summary>
    public static IReadOnlyList<ChartPrimitive> Plan(ChartField chart, ChartData data)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(data);
        chart = ApplyOriginalAlignment(chart);
        var b = chart.Bounds;
        if (!double.IsFinite(b.X) || !double.IsFinite(b.Y) ||
            !double.IsFinite(b.Width) || !double.IsFinite(b.Height) || b.Width < 120 || b.Height < 85)
            throw new ArgumentException("Charts require at least 120 × 85 physical points.", nameof(chart));
        var plot = ReserveRotatedXAxis(chart, HistoricalPlotBounds(chart), data.Points.Select(p => p.Label));
        ValidateExtendedCapacity(chart, plot, data.Points.Count, 1);
        if (chart.Quadrant is not null || data.Points.Any(p => p.Value < 0))
            return PlanQuadrant(chart, plot, data);
        var axis = ReadAxis(chart, data.Points.Select(p => p.Value));
        var geometry = chart.Kind switch
        {
            ChartKind.Bar => Bar(plot, data.Points, chart.ShowLegend, axis, chart.XAxisAlignment != 0),
            ChartKind.Pie => Pie(plot, data.Points, chart.ShowLegend),
            ChartKind.Column => Cartesian(plot, data.Points, chart.ShowLegend, ChartKind.Column, axis),
            ChartKind.Line => Cartesian(plot, data.Points, chart.ShowLegend, ChartKind.Line, axis),
            ChartKind.Area => Cartesian(plot, data.Points, chart.ShowLegend, ChartKind.Area, axis),
            ChartKind.StepLine => Cartesian(plot, data.Points, chart.ShowLegend, ChartKind.StepLine, axis),
            ChartKind.Doughnut => Doughnut(plot, data.Points, chart.ShowLegend),
            ChartKind.Scatter => Scatter(plot, data.Points, chart.ShowLegend, axis),
            ChartKind.Radar => Radar(plot, data.Points, chart.ShowLegend),
            _ => throw new ArgumentException("Unsupported chart kind.", nameof(chart))
        };
        return ApplyHistoricalDecorations(chart, plot, RotateXAxisLabels(chart, plot, geometry), multiSeries: false, axis);
    }

    private static IReadOnlyList<ChartPrimitive> Bar(FieldBounds b, IReadOnlyList<ChartPoint> values, bool labels, ValueAxis? axis = null, bool showXAxisTicks = false)
    {
        var shapes = new List<ChartPrimitive>();
        var inset = 6.0;
        var labelWidth = labels ? Math.Min(95, Math.Max(28, b.Width * .25)) : 0;
        var plotX = b.X + inset + labelWidth;
        var plotW = b.Width - labelWidth - 32 - 2 * inset;
        if (plotW < 35) throw new ArgumentException("Chart too narrow for bar labels.");
        var rowH = (b.Height - 2 * inset - (axis is null ? 0 : 14) - (showXAxisTicks ? 18 : 0)) / values.Count;
        var max = values.Max(p => p.Value);
        for (var i = 0; i < values.Count; i++)
        {
            var v = values[i];
            var y = b.Y + inset + rowH * i + rowH * .2;
            var h = Math.Max(3, rowH * .57);
            var w = plotW * (axis?.Fraction(v.Value) ?? v.Value / max);
            if (w > 0) shapes.Add(new ChartBar(plotX, y, w, h, Palette[i]));
            var font = Math.Clamp(rowH * .28, 6, 9);
            if (labels) shapes.Add(new ChartCaption(Short(v.Label, Math.Max(3, (int)(labelWidth / 5.4))), b.X + inset, y + h * .73, font));
            shapes.Add(new ChartCaption(v.Value.ToString("0.##", CultureInfo.InvariantCulture),
                plotX + w + 4, y + h * .73, font));
        }
        if (showXAxisTicks)
        {
            shapes.Add(new ChartCaption((axis?.Minimum ?? 0).ToString("0.##", CultureInfo.InvariantCulture),
                plotX, b.Y + b.Height - 4, 7, IsXAxisTick: true));
            shapes.Add(new ChartCaption((axis?.Maximum ?? max).ToString("0.##", CultureInfo.InvariantCulture),
                plotX + plotW - 18, b.Y + b.Height - 4, 7, IsXAxisTick: true));
        }
        return shapes;
    }

    private static IReadOnlyList<ChartPrimitive> Pie(FieldBounds b, IReadOnlyList<ChartPoint> values, bool labels)
    {
        var shapes = new List<ChartPrimitive>();
        labels = labels && b.Width >= 210; // omit labels rather than overflow a narrow pie field.
        var radius = Math.Min((b.Height - 12) / 2, labels ? b.Width * .29 : (b.Width - 12) / 2);
        var cx = b.X + 7 + radius;
        var cy = b.Y + b.Height / 2;
        var total = values.Sum(v => v.Value);
        var angle = -Math.PI / 2;
        for (var i = 0; i < values.Count; i++)
        {
            var sweep = Math.PI * 2 * (values[i].Value / total);
            if (sweep <= 0) continue;
            var vertices = new List<VectorPoint> { new(cx, cy) };
            // 1–48 angular segments per wedge: reliably convex-ish PDF/Avalonia paths.
            var steps = Math.Max(1, (int)Math.Ceiling(sweep / (Math.PI / 24)));
            for (var n = 0; n <= steps; n++)
            {
                var a = angle + sweep * n / steps;
                vertices.Add(new VectorPoint(cx + radius * Math.Cos(a), cy + radius * Math.Sin(a)));
            }
            shapes.Add(new ChartSector(vertices, Palette[i]));
            angle += sweep;
        }
        if (labels)
        {
            var tx = cx + radius + 13;
            var lineH = Math.Min(15, (b.Height - 8) / values.Count);
            var availableChars = Math.Max(4, (int)((b.X + b.Width - tx - 8) / 5.1));
            for (var i = 0; i < values.Count; i++)
            {
                var y = b.Y + 5 + i * lineH;
                shapes.Add(new ChartBar(tx, y + 2, 7, 7, Palette[i]));
                var percent = values[i].Value / total * 100;
                shapes.Add(new ChartCaption(Short(values[i].Label, availableChars - 8) + " " + percent.ToString("0.#", CultureInfo.InvariantCulture) + "%",
                    tx + 11, y + 10, 8));
            }
        }
        return shapes;
    }
    private static readonly RgbColor AxisColor = new(95, 108, 125);
    private static readonly RgbColor AreaColor = new(192, 219, 239);

    private static IReadOnlyList<ChartPrimitive> Cartesian(FieldBounds b, IReadOnlyList<ChartPoint> points,
        bool labels, ChartKind kind, ValueAxis? axis = null)
    {
        var shapes = new List<ChartPrimitive>();
        var left = b.X + 29;
        var right = b.X + b.Width - 8;
        var top = b.Y + 9;
        var bottom = b.Y + b.Height - (labels ? 20 : 7);
        var width = right - left;
        var height = bottom - top;
        var max = points.Max(p => p.Value);
        if (max <= 0 || width <= 0 || height <= 0) throw new ArgumentException("Invalid chart plot dimensions.");
        shapes.Add(new ChartStroke(left, top, left, bottom, AxisColor));
        shapes.Add(new ChartStroke(left, bottom, right, bottom, AxisColor));
        shapes.Add(new ChartCaption((axis?.Maximum ?? max).ToString("0.##", CultureInfo.InvariantCulture), b.X + 2, top + 6, 7));
        shapes.Add(new ChartCaption((axis?.Minimum ?? 0).ToString("0.##", CultureInfo.InvariantCulture), b.X + 18, bottom, 7));
        var interval = width / points.Count;
        var centers = points.Select((p, i) => left + interval * (i + .5)).ToArray();
        var valuesY = points.Select(p => bottom - height * (axis?.Fraction(p.Value) ?? p.Value / max)).ToArray();
        if (kind == ChartKind.Column)
        {
            for (var i = 0; i < points.Count; i++)
            {
                var h = bottom - valuesY[i];
                if (h > 0) shapes.Add(new ChartBar(centers[i] - interval * .31, valuesY[i],
                    interval * .62, h, Palette[i]));
            }
        }
        else
        {
            if (kind == ChartKind.Area)
            {
                var vertices = new List<VectorPoint> { new(centers[0], bottom) };
                for (var i = 0; i < points.Count; i++) vertices.Add(new(centers[i], valuesY[i]));
                vertices.Add(new(centers[^1], bottom));
                shapes.Add(new ChartSector(vertices, AreaColor));
            }
            for (var i = 1; i < points.Count; i++)
            {
                if (kind == ChartKind.StepLine)
                {
                    shapes.Add(new ChartStroke(centers[i - 1], valuesY[i - 1], centers[i], valuesY[i - 1], Palette[0]));
                    shapes.Add(new ChartStroke(centers[i], valuesY[i - 1], centers[i], valuesY[i], Palette[0]));
                }
                else shapes.Add(new ChartStroke(centers[i - 1], valuesY[i - 1], centers[i], valuesY[i], Palette[0]));
            }
            for (var i = 0; i < points.Count; i++)
                shapes.Add(Dot(centers[i], valuesY[i], 2.5, Palette[0]));
        }
        if (labels)
            for (var i = 0; i < points.Count; i++)
            {
                var maxCharacters = Math.Max(2, (int)(interval / 4.1));
                var caption = Short(points[i].Label, maxCharacters);
                shapes.Add(new ChartCaption(caption, centers[i] - caption.Length * 2.05,
                    bottom + 12, 7, IsXAxisTick: true));
            }
        return shapes;
    }

    private static ChartSector Dot(double x, double y, double radius, RgbColor color)
    {
        var vertices = Enumerable.Range(0, 12).Select(i =>
            new VectorPoint(x + radius * Math.Cos(i * Math.PI / 6),
                y + radius * Math.Sin(i * Math.PI / 6))).ToArray();
        return new ChartSector(vertices, color);
    }

    private static IReadOnlyList<ChartPrimitive> Doughnut(FieldBounds b, IReadOnlyList<ChartPoint> points, bool labels)
    {
        var shapes = new List<ChartPrimitive>();
        labels = labels && b.Width >= 210;
        var outer = Math.Min((b.Height - 12) / 2, labels ? b.Width * .29 : (b.Width - 12) / 2);
        var inner = outer * .48;
        var cx = b.X + 7 + outer;
        var cy = b.Y + b.Height / 2;
        var total = points.Sum(p => p.Value);
        var start = -Math.PI / 2;
        for (var i = 0; i < points.Count; i++)
        {
            var sweep = 2 * Math.PI * points[i].Value / total;
            var steps = Math.Max(1, (int)Math.Ceiling(sweep / (Math.PI / 30)));
            if (sweep > 0)
            {
                // One annular wedge per category, not many independently filled quads:
                // avoids anti-aliased seams between triangles in PDF/Preview.
                var vertices = new List<VectorPoint>();
                for (var k = 0; k <= steps; k++)
                    vertices.Add(Polar(cx, cy, outer, start + sweep * k / steps));
                for (var k = steps; k >= 0; k--)
                    vertices.Add(Polar(cx, cy, inner, start + sweep * k / steps));
                shapes.Add(new ChartSector(vertices, Palette[i]));
            }
            start += sweep;
        }
        if (labels) AddCircularLegend(shapes, b, points, cx + outer + 13, total);
        return shapes;
    }
    private static VectorPoint Polar(double x, double y, double r, double a)
        => new(x + r * Math.Cos(a), y + r * Math.Sin(a));

    private static void AddCircularLegend(List<ChartPrimitive> shapes, FieldBounds b,
        IReadOnlyList<ChartPoint> points, double x, double total)
    {
        var row = Math.Min(15, (b.Height - 8) / points.Count);
        var chars = Math.Max(4, (int)((b.X + b.Width - x - 8) / 5.1));
        for (var i = 0; i < points.Count; i++)
        {
            var y = b.Y + 5 + i * row;
            shapes.Add(new ChartBar(x, y + 2, 7, 7, Palette[i]));
            shapes.Add(new ChartCaption(Short(points[i].Label, chars - 8) + " " +
                (points[i].Value / total * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%",
                x + 11, y + 10, 8));
        }
    }

    private static IReadOnlyList<ChartPrimitive> Scatter(FieldBounds b, IReadOnlyList<ChartPoint> points, bool labels, ValueAxis? axis = null)
    {
        if (points.Any(p => p.X is null))
            throw new ArgumentException("Scatter requires an explicit numeric X coordinate on every ChartPoint.");
        var shapes = new List<ChartPrimitive>();
        var left = b.X + 29; var right = b.X + b.Width - 9;
        var top = b.Y + 9; var bottom = b.Y + b.Height - 20;
        var minX = points.Min(p => p.X!.Value); var maxX = points.Max(p => p.X!.Value);
        var maxY = points.Max(p => p.Value);
        if (Math.Abs(maxX - minX) < 1e-10) { minX -= .5; maxX += .5; }
        shapes.Add(new ChartStroke(left, top, left, bottom, AxisColor));
        shapes.Add(new ChartStroke(left, bottom, right, bottom, AxisColor));
        shapes.Add(new ChartCaption((axis?.Maximum ?? maxY).ToString("0.##", CultureInfo.InvariantCulture), b.X + 2, top + 6, 7));
        if (axis is not null)
            shapes.Add(new ChartCaption(axis.Minimum.ToString("0.##", CultureInfo.InvariantCulture), b.X + 2, bottom - 3, 7));
        shapes.Add(new ChartCaption(minX.ToString("0.##", CultureInfo.InvariantCulture), left, bottom + 12, 7, IsXAxisTick: true));
        shapes.Add(new ChartCaption(maxX.ToString("0.##", CultureInfo.InvariantCulture), right - 23, bottom + 12, 7, IsXAxisTick: true));
        foreach (var (point, i) in points.Select((p, i) => (p, i)))
        {
            var x = left + (right - left) * (point.X!.Value - minX) / (maxX - minX);
            var y = bottom - (bottom - top) * (axis?.Fraction(point.Value) ?? point.Value / maxY);
            shapes.Add(Dot(x, y, 3.5, Palette[i]));
            if (labels && points.Count <= 4)
                shapes.Add(new ChartCaption(Short(point.Label, 10), Math.Min(x + 5, right - 36),
                    Math.Max(y - 3, top + 8), 7));
        }
        return shapes;
    }

    private static IReadOnlyList<ChartPrimitive> Radar(FieldBounds b, IReadOnlyList<ChartPoint> points, bool labels)
    {
        if (points.Count < 3) throw new ArgumentException("Radar requires at least three values.");
        var shapes = new List<ChartPrimitive>();
        var cx = b.X + b.Width / 2; var cy = b.Y + b.Height / 2;
        var radius = Math.Min(b.Width, b.Height) * (labels ? .32 : .44);
        var max = points.Max(p => p.Value);
        for (var level = 1; level <= 3; level++)
        {
            var ring = Enumerable.Range(0, points.Count).Select(i =>
                Polar(cx, cy, radius * level / 3, -Math.PI / 2 + i * Math.PI * 2 / points.Count)).ToArray();
            for (var i = 0; i < ring.Length; i++)
                shapes.Add(new ChartStroke(ring[i].X, ring[i].Y, ring[(i + 1) % ring.Length].X,
                    ring[(i + 1) % ring.Length].Y, AxisColor));
        }
        var data = new List<VectorPoint>();
        for (var i = 0; i < points.Count; i++)
        {
            var angle = -Math.PI / 2 + i * Math.PI * 2 / points.Count;
            var edge = Polar(cx, cy, radius, angle);
            shapes.Add(new ChartStroke(cx, cy, edge.X, edge.Y, AxisColor));
            data.Add(Polar(cx, cy, radius * points[i].Value / max, angle));
            if (labels)
            {
                var label = Short(points[i].Label, 10);
                var pos = Polar(cx, cy, radius + 9, angle);
                shapes.Add(new ChartCaption(label, Math.Clamp(pos.X - label.Length * 2,
                    b.X + 2, b.X + b.Width - label.Length * 4),
                    Math.Clamp(pos.Y + 3, b.Y + 8, b.Y + b.Height - 2), 7));
            }
        }
        shapes.Add(new ChartSector(data, AreaColor));
        for (var i = 0; i < data.Count; i++)
        {
            var a = data[i]; var z = data[(i + 1) % data.Count];
            shapes.Add(new ChartStroke(a.X, a.Y, z.X, z.Y, Palette[0]));
            shapes.Add(Dot(a.X, a.Y, 2, Palette[0]));
        }
        return shapes;
    }

    private static string Short(string s, int chars) => s.Length > chars ? s[..Math.Max(1, chars - 2)] + ".." : s;
}
