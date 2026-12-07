using System.Globalization;
using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Multi-series vector layouts, deliberately separated from legacy single-series geometry.</summary>
public static partial class ChartLayout
{
    /// <summary>Plan named multi-series data without storing the data in the report definition.</summary>
    /// <remarks>Pie/Doughnut are proportions of one series; Scatter requires explicit per-point X
    /// coordinates and therefore remains a ChartData operation. No silent series truncation.</remarks>
    public static IReadOnlyList<ChartPrimitive> Plan(ChartField chart, ChartSeriesData data)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(data);
        chart = ApplyOriginalAlignment(chart);
        if (chart.Kind == ChartKind.Scatter)
            throw new ArgumentException("Scatter requires ChartData with explicit numeric X coordinates; categories are not X values.");
        if (data.Series.Count == 1 && data.Series[0].FillColor is null && data.Series[0].Caption is null)
            return Plan(chart, new ChartData(data.Categories.Select((name, i) =>
                new ChartPoint(name, data.Series[0].Values[i])), data.AllowSigned));
        if (data.Series.Count == 1 && chart.Kind is ChartKind.Pie or ChartKind.Doughnut)
            throw new ArgumentException("Single-series pie/doughnut cannot preserve a group fill color or caption.", nameof(data));
        if (chart.Kind is ChartKind.Pie or ChartKind.Doughnut)
            throw new ArgumentException($"{chart.Kind} accepts one proportional series only; choose Column, Bar, Line, Area, Radar, or StepLine.");
        if (!double.IsFinite(chart.Bounds.Width) || !double.IsFinite(chart.Bounds.Height) ||
            !double.IsFinite(chart.Bounds.X) || !double.IsFinite(chart.Bounds.Y) ||
            chart.Bounds.Width < 255 || chart.Bounds.Height < 140)
            throw new ArgumentException("Multiple series require a chart at least 255 × 140 points.", nameof(chart));
        var plot = ReserveRotatedXAxis(chart, HistoricalPlotBounds(chart), data.Categories);
        ValidateExtendedCapacity(chart, plot, data.Categories.Count, data.Series.Count);
        if (chart.Quadrant is not null || data.Series.Any(s => s.Values.Any(v => v < 0)))
            return PlanQuadrant(chart, plot, data);
        var axis = ReadAxis(chart, data.Series.SelectMany(s => s.Values));
        var geometry = chart.Kind == ChartKind.Radar ? SeriesRadar(plot, data, chart.ShowLegend)
            : SeriesCartesian(plot, data, chart.Kind, chart.ShowLegend, axis, chart.XAxisAlignment != 0);
        return ApplyHistoricalDecorations(chart, plot, RotateXAxisLabels(chart, plot, geometry), multiSeries: true, axis,
            data.Series.Select((_, i) => GroupColor(data, i)).ToArray());
    }

    private static IReadOnlyList<ChartPrimitive> SeriesCartesian(FieldBounds bounds,
        ChartSeriesData data, ChartKind kind, bool showLegend, ValueAxis? axis = null, bool rotatedXTicks = false)
    {
        if (kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or ChartKind.Area or ChartKind.StepLine))
            throw new ArgumentException("Unsupported multi-series chart geometry.", nameof(kind));
        var shapes = new List<ChartPrimitive>();
        const double legendWidth = 108;
        var left = bounds.X + (kind == ChartKind.Bar ? 73 : 34);
        var right = bounds.X + bounds.Width - (showLegend ? legendWidth : 0) - 11;
        var top = bounds.Y + 15;
        var bottom = bounds.Y + bounds.Height - (kind == ChartKind.Bar ? (axis is null ? 10 : 24) : 24);
        var width = right - left;
        var height = bottom - top;
        if (width < 52 || height < 60) throw new ArgumentException("Chart bounds leave too little space for data and legends.");
        var count = data.Categories.Count;
        var seriesCount = data.Series.Count;
        var max = data.Series.Max(s => s.Values.Max());
        if (!(max > 0)) throw new ArgumentException("At least one chart value must be positive.");
        shapes.Add(new ChartStroke(left, top, left, bottom, AxisColor));
        shapes.Add(new ChartStroke(left, bottom, right, bottom, AxisColor));
        if (kind == ChartKind.Bar)
        {
            var group = height / count;
            var usable = group * .76;
            var barH = usable / seriesCount;
            for (var i = 0; i < count; i++)
            {
                var y = top + i * group + (group - usable) / 2;
                shapes.Add(new ChartCaption(Short(data.Categories[i], 12), bounds.X + 4,
                    y + usable / 2 + 3, 7));
                for (var s = 0; s < seriesCount; s++)
                {
                    var w = width * (axis?.Fraction(data.Series[s].Values[i]) ?? data.Series[s].Values[i] / max);
                    if (w > 0) shapes.Add(new ChartBar(left, y + s * barH, w,
                        Math.Max(.4, barH - .8), GroupColor(data, s)));
                }
            }
            shapes.Add(new ChartCaption((axis?.Maximum ?? max).ToString("0.##", CultureInfo.InvariantCulture),
                right - 30, bottom + 9, 7, IsXAxisTick: rotatedXTicks));
            if (rotatedXTicks)
                shapes.Add(new ChartCaption((axis?.Minimum ?? 0).ToString("0.##", CultureInfo.InvariantCulture),
                    left, bottom + 9, 7, IsXAxisTick: true));
        }
        else
        {
            var interval = width / count;
            var centers = Enumerable.Range(0, count).Select(i => left + interval * (i + .5)).ToArray();
            shapes.Add(new ChartCaption((axis?.Maximum ?? max).ToString("0.##", CultureInfo.InvariantCulture), bounds.X + 2, top + 6, 7));
            shapes.Add(new ChartCaption((axis?.Minimum ?? 0).ToString("0.##", CultureInfo.InvariantCulture), bounds.X + 18, bottom, 7));
            if (kind == ChartKind.Column)
            {
                var column = interval * .76 / seriesCount;
                for (var i = 0; i < count; i++)
                    for (var s = 0; s < seriesCount; s++)
                    {
                        var h = height * (axis?.Fraction(data.Series[s].Values[i]) ?? data.Series[s].Values[i] / max);
                        if (h > 0) shapes.Add(new ChartBar(centers[i] - interval * .38 + s * column,
                            bottom - h, Math.Max(.4, column - .9), h, GroupColor(data, s)));
                    }
            }
            else
            {
                // Fills precede every series outline, so lines remain legible when areas overlap.
                if (kind == ChartKind.Area)
                    for (var s = seriesCount - 1; s >= 0; s--)
                    {
                        var points = new List<VectorPoint> { new(centers[0], bottom) };
                        for (var i = 0; i < count; i++)
                            points.Add(new(centers[i], bottom - height * (axis?.Fraction(data.Series[s].Values[i]) ?? data.Series[s].Values[i] / max)));
                        points.Add(new(centers[^1], bottom));
                        shapes.Add(new ChartSector(points, Lighten(GroupColor(data, s))));
                    }
                for (var s = 0; s < seriesCount; s++)
                {
                    var ys = data.Series[s].Values.Select(v => bottom - height * (axis?.Fraction(v) ?? v / max)).ToArray();
                    for (var i = 1; i < count; i++)
                    {
                        if (kind == ChartKind.StepLine)
                        {
                            shapes.Add(new ChartStroke(centers[i - 1], ys[i - 1], centers[i], ys[i - 1], GroupColor(data, s)));
                            shapes.Add(new ChartStroke(centers[i], ys[i - 1], centers[i], ys[i], GroupColor(data, s)));
                        }
                        else shapes.Add(new ChartStroke(centers[i - 1], ys[i - 1], centers[i], ys[i], GroupColor(data, s)));
                    }
                    for (var i = 0; i < count; i++) shapes.Add(Dot(centers[i], ys[i], 2.1, GroupColor(data, s)));
                }
            }
            if (interval >= 18)
                for (var i = 0; i < count; i++)
                {
                    var cap = Short(data.Categories[i], Math.Max(2, (int)(interval / 4.3)));
                    shapes.Add(new ChartCaption(cap, centers[i] - cap.Length * 2,
                        bottom + 13, 7, IsXAxisTick: true));
                }
        }
        if (showLegend) SeriesLegend(shapes, bounds, data, right + 8, top);
        return shapes;
    }

    private static IReadOnlyList<ChartPrimitive> SeriesRadar(FieldBounds bounds, ChartSeriesData data, bool showLegend)
    {
        if (data.Categories.Count < 3) throw new ArgumentException("Radar needs at least three categories.");
        var shapes = new List<ChartPrimitive>();
        var reservedLegend = showLegend ? 110 : 0;
        var cx = bounds.X + (bounds.Width - reservedLegend) * .50;
        var cy = bounds.Y + bounds.Height * .50;
        var radius = Math.Min((bounds.Width - reservedLegend - 20) * .40, bounds.Height * .36);
        var max = data.Series.Max(s => s.Values.Max());
        for (var level = 1; level <= 3; level++)
        {
            var points = Enumerable.Range(0, data.Categories.Count).Select(i =>
                Polar(cx, cy, radius * level / 3, -Math.PI / 2 + i * Math.PI * 2 / data.Categories.Count)).ToArray();
            for (var i = 0; i < points.Length; i++)
                shapes.Add(new ChartStroke(points[i].X, points[i].Y,
                    points[(i + 1) % points.Length].X, points[(i + 1) % points.Length].Y, AxisColor));
        }
        for (var i = 0; i < data.Categories.Count; i++)
        {
            var angle = -Math.PI / 2 + i * Math.PI * 2 / data.Categories.Count;
            var edge = Polar(cx, cy, radius, angle);
            shapes.Add(new ChartStroke(cx, cy, edge.X, edge.Y, AxisColor));
            {
                var label = Short(data.Categories[i], 9);
                var at = Polar(cx, cy, radius + 8, angle);
                shapes.Add(new ChartCaption(label, Math.Clamp(at.X - label.Length * 2,
                    bounds.X + 1, bounds.X + bounds.Width - reservedLegend - 1 - label.Length * 4),
                    Math.Clamp(at.Y + 3, bounds.Y + 8, bounds.Y + bounds.Height - 3), 7));
            }
        }
        for (var s = 0; s < data.Series.Count; s++)
        {
            var vertices = Enumerable.Range(0, data.Categories.Count).Select(i => Polar(cx, cy,
                radius * data.Series[s].Values[i] / max,
                -Math.PI / 2 + i * Math.PI * 2 / data.Categories.Count)).ToArray();
            for (var i = 0; i < vertices.Length; i++)
            {
                var a = vertices[i]; var z = vertices[(i + 1) % vertices.Length];
                shapes.Add(new ChartStroke(a.X, a.Y, z.X, z.Y, GroupColor(data, s)));
                shapes.Add(Dot(a.X, a.Y, 2.3, GroupColor(data, s)));
            }
        }
        if (showLegend) SeriesLegend(shapes, bounds, data, bounds.X + bounds.Width - 104, bounds.Y + 15);
        return shapes;
    }

    private static void SeriesLegend(List<ChartPrimitive> shapes, FieldBounds bounds,
        ChartSeriesData data, double x, double top)
    {
        for (var s = 0; s < data.Series.Count; s++)
        {
            var y = top + s * 17;
            if (y + 13 > bounds.Y + bounds.Height) break;
            shapes.Add(new ChartBar(x, y, 7, 7, GroupColor(data, s)));
            shapes.Add(new ChartCaption(Short(data.Series[s].Caption ?? data.Series[s].Name, 15), x + 10, y + 7, 7.5));
        }
    }

    private static RgbColor GroupColor(ChartSeriesData data, int seriesIndex)
        => data.Series[seriesIndex].FillColor ?? Palette[seriesIndex];

    private static RgbColor Lighten(RgbColor color)
        => new((byte)(color.R * .28 + 255 * .72),
            (byte)(color.G * .28 + 255 * .72),
            (byte)(color.B * .28 + 255 * .72));
}
