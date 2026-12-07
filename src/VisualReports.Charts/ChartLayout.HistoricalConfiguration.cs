using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Initial historical chart annotation support built entirely from existing output-neutral primitives.</summary>
/// <remarks>The legacy chart object's title, axis captions, and gridlines are behavioral references.
/// Limits, quadrants and exact native 3-D fidelity remain separate compatibility work.
/// Default configuration returns the exact original primitive sequence.</remarks>
public static partial class ChartLayout
{
    private static readonly RgbColor GridColor = new(218, 225, 234);

    private static FieldBounds HistoricalPlotBounds(ChartField chart)
    {
        if (!double.IsFinite(chart.DepthRatio) || chart.DepthRatio < .02 || chart.DepthRatio > .30 ||
            (chart.Appearance3D && chart.Kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or ChartKind.Pie)))
            throw new ArgumentException("Unsupported chart depth configuration.", nameof(chart));
        var hasTitle = !string.IsNullOrEmpty(chart.Title);
        var hasX = !string.IsNullOrEmpty(chart.XAxisLabel);
        var hasY = !string.IsNullOrEmpty(chart.YAxisLabel);
        var top = (hasTitle ? 18 : 0) + (hasY ? 13 : 0);
        var bottom = hasX ? 17 : 0;
        var b = chart.Bounds;
        if (top + bottom == 0) return b;
        var height = b.Height - top - bottom;
        if (height < 85)
            throw new ArgumentException("Chart height is too small for title/axis captions; enlarge the chart field.", nameof(chart));
        return b with { Y = b.Y + top, Height = height };
    }

    private static IReadOnlyList<ChartPrimitive> ApplyHistoricalDecorations(ChartField chart, FieldBounds plot,
        IReadOnlyList<ChartPrimitive> geometry, bool multiSeries, ValueAxis? axis = null,
        IReadOnlyList<RgbColor>? seriesColors = null)
    {
        if (string.IsNullOrEmpty(chart.Title) && string.IsNullOrEmpty(chart.XAxisLabel) &&
            string.IsNullOrEmpty(chart.YAxisLabel) && !chart.GridLines && !chart.Appearance3D && axis is null)
            return geometry; // preserve prior output exactly for old definitions.
        var b = chart.Bounds;
        var decorated = new List<ChartPrimitive>(geometry.Count + 12);
        if (axis is not null)
            AddConfiguredTicks(decorated, plot, chart.Kind, chart.ShowLegend, multiSeries, axis, chart.GridLines);
        else if (chart.GridLines) AddGrid(decorated, plot, chart.Kind, chart.ShowLegend, multiSeries);
        decorated.AddRange(chart.Appearance3D ? AddDepthAppearance(geometry, chart.Kind, plot, chart.DepthRatio, seriesColors) : geometry);
        if (!string.IsNullOrEmpty(chart.Title))
            AddCenteredCaption(decorated, chart.Title, b.X, b.Width, b.Y + 13, 10);
        if (!string.IsNullOrEmpty(chart.YAxisLabel))
        {
            // The original control used a platform-specific axis-label convention.
            // This first portable pass uses a horizontal value-axis label above the plot,
            // deliberately avoiding a renderer-specific rotation or unqualified equivalence.
            var y = b.Y + (string.IsNullOrEmpty(chart.Title) ? 10 : 28);
            decorated.Add(new ChartCaption(Truncate(chart.YAxisLabel, b.Width - 10, 7.5), b.X + 5, y, 7.5));
        }
        if (!string.IsNullOrEmpty(chart.XAxisLabel))
            AddCenteredCaption(decorated, chart.XAxisLabel, b.X, b.Width, b.Y + b.Height - 3, 7.5);
        return decorated;
    }

    private static void AddCenteredCaption(List<ChartPrimitive> into, string caption,
        double boxX, double boxWidth, double baseline, double fontSize)
    {
        var truncated = Truncate(caption, boxWidth - 10, fontSize);
        // Approximate ASCII label metrics match the chart's existing lightweight caption layout.
        var estimated = truncated.Length * fontSize * .52;
        into.Add(new ChartCaption(truncated, boxX + Math.Max(5, (boxWidth - estimated) / 2), baseline, fontSize));
    }

    private static string Truncate(string value, double availableWidth, double fontSize)
    {
        var characters = Math.Max(1, (int)Math.Floor(availableWidth / (fontSize * .52)));
        return Short(value, characters);
    }

    private static IReadOnlyList<ChartPrimitive> AddDepthAppearance(IReadOnlyList<ChartPrimitive> front,
        ChartKind kind, FieldBounds plot, double depthRatio, IReadOnlyList<RgbColor>? seriesColors)
    {
        // The old native control used a platform-specific 3-D graphics implementation.
        // These shaded, output-neutral layers restore the observable depth option without
        // drawing through GDI/COM/EMF or changing caller-owned data. They do NOT claim pixel parity.
        var depth = Math.Clamp(Math.Min(plot.Width, plot.Height) * depthRatio * .28, 1.5, 8.0);
        if (kind == ChartKind.Pie) depth = Math.Min(depth, 5.0); // circular 6-point margin
        var dy = kind == ChartKind.Pie ? depth : -depth * .65;
        var behind = new List<ChartPrimitive>();
        foreach (var shape in front)
        {
            if (kind == ChartKind.Pie && shape is ChartSector pie)
            {
                behind.Add(new ChartSector(pie.Vertices.Select(v =>
                    new VectorPoint(v.X, v.Y + depth)).ToArray(), Darker(pie.Color)));
            }
            else if (kind is ChartKind.Bar or ChartKind.Column &&
                shape is ChartBar bar && bar.Width > 3 && bar.Height > 3)
            {
                // The compact 7x7 legend keys are deliberately not extruded.
                if (bar.Width <= 9 && bar.Height <= 9) continue;
                behind.Add(new ChartSector([
                    new VectorPoint(bar.X, bar.Y), new VectorPoint(bar.X + depth, bar.Y + dy),
                    new VectorPoint(bar.X + bar.Width + depth, bar.Y + dy),
                    new VectorPoint(bar.X + bar.Width, bar.Y)], LightenDepth(bar.Color)));
                behind.Add(new ChartSector([
                    new VectorPoint(bar.X + bar.Width, bar.Y),
                    new VectorPoint(bar.X + bar.Width + depth, bar.Y + dy),
                    new VectorPoint(bar.X + bar.Width + depth, bar.Y + bar.Height + dy),
                    new VectorPoint(bar.X + bar.Width, bar.Y + bar.Height)], Darker(bar.Color)));
            }
            else if (kind == ChartKind.Line && shape is ChartStroke line &&
                line.Color != AxisColor &&
                (Palette.Contains(line.Color) || seriesColors?.Contains(line.Color) == true))
            {
                behind.Add(new ChartStroke(line.X1 + depth, line.Y1 + dy,
                    line.X2 + depth, line.Y2 + dy, Darker(line.Color)));
                behind.Add(new ChartStroke(line.X1, line.Y1,
                    line.X1 + depth, line.Y1 + dy, Darker(line.Color)));
                behind.Add(new ChartStroke(line.X2, line.Y2,
                    line.X2 + depth, line.Y2 + dy, Darker(line.Color)));
            }
        }
        behind.AddRange(front);
        return behind;
    }

    private static RgbColor Darker(RgbColor color)
        => new((byte)(color.R * .68), (byte)(color.G * .68), (byte)(color.B * .68));
    private static RgbColor LightenDepth(RgbColor color)
        => new((byte)(color.R * .80 + 255 * .20),
            (byte)(color.G * .80 + 255 * .20),
            (byte)(color.B * .80 + 255 * .20));

    private static void AddGrid(List<ChartPrimitive> into, FieldBounds b,
        ChartKind kind, bool legend, bool multiSeries)
    {
        // No invented grid for circular/radar charts: their existing radial axes are separate.
        if (kind is ChartKind.Pie or ChartKind.Doughnut or ChartKind.Radar) return;
        double left, right, top, bottom;
        if (kind == ChartKind.Bar)
        {
            var labelWidth = legend ? Math.Min(95, Math.Max(28, b.Width * .25)) : 0;
            left = multiSeries ? b.X + 73 : b.X + 6 + labelWidth;
            right = multiSeries ? b.X + b.Width - (legend ? 108 : 0) - 11 : b.X + b.Width - 38;
            top = multiSeries ? b.Y + 15 : b.Y + 6;
            bottom = multiSeries ? b.Y + b.Height - 10 : b.Y + b.Height - 6;
            if (right <= left || bottom <= top) return;
            for (var tick = 1; tick <= 3; tick++)
            {
                var x = left + (right - left) * tick / 4;
                into.Add(new ChartStroke(x, top, x, bottom, GridColor));
            }
        }
        else
        {
            left = b.X + (multiSeries ? 34 : 29);
            right = b.X + b.Width - (multiSeries ? (legend ? 119 : 11) : (kind == ChartKind.Scatter ? 9 : 8));
            top = b.Y + (multiSeries ? 15 : 9);
            bottom = b.Y + b.Height - (multiSeries ? 24 : (kind == ChartKind.Scatter ? 20 : (legend ? 20 : 7)));
            if (right <= left || bottom <= top) return;
            for (var tick = 1; tick <= 3; tick++)
            {
                var y = top + (bottom - top) * tick / 4;
                into.Add(new ChartStroke(left, y, right, y, GridColor));
            }
        }
    }
}
