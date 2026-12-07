using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Degree-based X-axis tick-caption layout shared by all output backends.</summary>
/// <remarks>Rotates the ORIGINAL caption primitives about a physical baseline anchor.
/// Nonzero rotation explicitly reserves space below the plot; zero degrees is a strict no-op.</remarks>
public static partial class ChartLayout
{
    private static FieldBounds ReserveRotatedXAxis(ChartField chart, FieldBounds plot, IEnumerable<string> labels)
    {
        if (chart.XAxisAlignment == 0) return plot;
        if (chart.XAxisAlignment < 0 || chart.XAxisAlignment > 359)
            throw new ArgumentException("X-axis alignment must be an integer 0–359 degrees.", nameof(chart));
        if (chart.Kind is ChartKind.Pie or ChartKind.Doughnut or ChartKind.Radar)
            throw new ArgumentException("Rotated X-axis ticks require a Cartesian chart.", nameof(chart));
        // Captions are truncated by their geometry planner; bound the reservation accordingly.
        var count = Math.Max(1, labels.Select(x => Math.Min(x.Length, 20)).DefaultIfEmpty(10).Max());
        var length = count * 7.0 * .52;
        var radians = chart.XAxisAlignment * Math.PI / 180;
        var occupiedHeight = Math.Abs(Math.Sin(radians)) * length + Math.Abs(Math.Cos(radians)) * 9;
        var reserve = Math.Max(18, occupiedHeight + 15);
        if (plot.Height - reserve < 85)
            throw new ArgumentException("Chart too short for rotated X-axis labels; enlarge its height or reduce rotation.", nameof(chart));
        return plot with { Height = plot.Height - reserve };
    }

    private static IReadOnlyList<ChartPrimitive> RotateXAxisLabels(ChartField chart,
        FieldBounds plot, IReadOnlyList<ChartPrimitive> primitives)
    {
        if (chart.XAxisAlignment == 0) return primitives;
        var radians = chart.XAxisAlignment * Math.PI / 180;
        var cosine = Math.Cos(radians);
        var sine = Math.Sin(radians);
        var output = new List<ChartPrimitive>(primitives.Count);
        foreach (var primitive in primitives)
        {
            // Explicit axis identity prevents a low-positioned point label, axis minimum,
            // or chart legend from being rotated accidentally.
            if (primitive is not ChartCaption { IsXAxisTick: true } c)
            {
                output.Add(primitive);
                continue;
            }
            var textWidth = c.Text.Length * c.Size * .52;
            var high = c.Size;
            var low = c.Size * .25;
            var corners = new (double X,double Y)[] { (0,-high), (textWidth,-high), (textWidth,low), (0,low) };
            var minX = corners.Min(p => p.X * cosine - p.Y * sine);
            var maxX = corners.Max(p => p.X * cosine - p.Y * sine);
            var minY = corners.Min(p => p.X * sine + p.Y * cosine);
            // Center rotated caption over its original label center; place its top
            // immediately below the plot, irrespective of clockwise vs counterclockwise.
            var center = c.X + textWidth / 2;
            var originX = center - (minX + maxX) / 2;
            var originY = plot.Y + plot.Height + 6 - minY;
            var xMin = originX + minX;
            var xMax = originX + maxX;
            // Do not move characters outside the report's chart field.
            if (xMin < chart.Bounds.X + 2) originX += chart.Bounds.X + 2 - xMin;
            else if (xMax > chart.Bounds.X + chart.Bounds.Width - 2)
                originX -= xMax - (chart.Bounds.X + chart.Bounds.Width - 2);
            output.Add(c with { X = originX, BaselineY = originY, RotationDegrees = chart.XAxisAlignment });
        }
        return output;
    }
}
