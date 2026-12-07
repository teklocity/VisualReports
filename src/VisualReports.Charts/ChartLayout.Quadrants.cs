using System.Globalization;
using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Signed Cartesian quadrant planning. This path is opt-in and does not alter positive-only legacy layout.</summary>
public static partial class ChartLayout
{
    private sealed record SignedScale(double Min, double Max)
    {
        public double Fraction(double value) => (value - Min) / (Max - Min);
    }

    private static ChartQuadrant ResolveQuadrant(ChartField chart, bool negativeX, bool negativeY)
    {
        var requested = chart.Quadrant ?? ChartQuadrant.Automatic;
        if (!Enum.IsDefined(requested))
            throw new ArgumentException("Unknown chart quadrant.", nameof(chart));
        var actual = negativeX ? (negativeY ? ChartQuadrant.Fourth : ChartQuadrant.Second)
            : (negativeY ? ChartQuadrant.Third : ChartQuadrant.First);
        if (requested is not ChartQuadrant.Automatic && requested != actual)
            throw new ArgumentException($"Quadrant {requested} conflicts with the signed X/Y data; the matching quadrant is {actual}.", nameof(chart));
        return actual;
    }

    private static void RequireSignedKind(ChartField chart, bool multiple)
    {
        if (chart.Kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or ChartKind.Area or ChartKind.StepLine or ChartKind.Scatter) ||
            (multiple && chart.Kind == ChartKind.Scatter))
            throw new ArgumentException("Signed quadrants are supported for Cartesian charts only.", nameof(chart));
        // The old 3-D polygon paths assumed a nonnegative base. Fail clearly rather than reverse/shade them incorrectly.
        if (chart.Appearance3D)
            throw new ArgumentException("Signed quadrant geometry cannot currently be combined with 3-D appearance.", nameof(chart));
    }

    private static SignedScale SignedValueScale(ChartField chart, IEnumerable<double> values)
    {
        var copy = values.ToArray();
        if (copy.Length == 0 || copy.Any(v => !double.IsFinite(v) || Math.Abs(v) > 1e12))
            throw new ArgumentException("Invalid signed chart values.", nameof(values));
        if (chart.AxisMinimum is { } min && chart.AxisMaximum is { } max && chart.AxisInterval is not null)
        {
            if (!double.IsFinite(min) || !double.IsFinite(max) || min >= max || min > 0 || max < 0 ||
                copy.Any(v => v < min || v > max))
                throw new ArgumentException("Explicit signed axis must include zero and contain all values.", nameof(chart));
            return new SignedScale(min, max);
        }
        if (chart.AxisMinimum is not null || chart.AxisMaximum is not null || chart.AxisInterval is not null)
            throw new ArgumentException("Axis limits must be supplied together.", nameof(chart));
        var lowest = Math.Min(0, copy.Min());
        var highest = Math.Max(0, copy.Max());
        if (lowest < 0)
        {
            var extent = Math.Max(-lowest, highest);
            return new SignedScale(-extent, extent); // true visible zero line, not a fictitious offset
        }
        return new SignedScale(0, highest > 0 ? highest : 1);
    }

    private static SignedScale SignedXScale(IEnumerable<double> values, bool negativeX)
    {
        var copy = values.ToArray();
        if (copy.Length == 0 || copy.Any(v => !double.IsFinite(v) || Math.Abs(v) > 1e12))
            throw new ArgumentException("Invalid X coordinates.", nameof(values));
        var min = Math.Min(0, copy.Min()); var max = Math.Max(0, copy.Max());
        if (negativeX)
        {
            var extent = Math.Max(-min, max);
            return new SignedScale(-extent, extent);
        }
        return new SignedScale(0, max > 0 ? max : 1);
    }

    private static IReadOnlyList<ChartPrimitive> PlanQuadrant(ChartField chart, FieldBounds bounds, ChartData data)
    {
        RequireSignedKind(chart, multiple: false);
        var values = data.Points;
        var hasNegativeY = values.Any(p => p.Value < 0);
        var hasNegativeX = chart.Kind == ChartKind.Scatter && values.Any(p => p.X < 0);
        if (hasNegativeY && !data.AllowSigned)
            throw new ArgumentException("Negative values require explicit ChartData signed opt-in.", nameof(data));
        if (chart.Kind != ChartKind.Scatter && values.Any(p => p.X is not null) && chart.Quadrant is ChartQuadrant.Second or ChartQuadrant.Fourth)
            throw new ArgumentException("Negative-X quadrants require a numeric Scatter X axis.", nameof(chart));
        if (chart.Kind == ChartKind.Scatter && values.Any(p => p.X is null))
            throw new ArgumentException("Scatter requires a numeric X coordinate for every point.", nameof(data));
        var quadrant = ResolveQuadrant(chart, hasNegativeX, hasNegativeY);
        if (chart.Kind != ChartKind.Scatter && quadrant is ChartQuadrant.Second or ChartQuadrant.Fourth)
            throw new ArgumentException("Categorical charts cannot represent negative X coordinates.", nameof(chart));
        var y = SignedValueScale(chart, values.Select(p => p.Value));
        var colors = values.Select((_, i) => Palette[i]).ToArray();
        var planned = SignedCartesian(chart, bounds, values.Select(p => p.Label).ToArray(),
            [values.Select(p => p.Value).ToArray()], colors, null,
            chart.Kind == ChartKind.Scatter ? values.Select(p => p.X!.Value).ToArray() : null,
            y, hasNegativeX);
        return ApplyHistoricalDecorations(chart with { GridLines = false }, bounds, RotateXAxisLabels(chart, bounds, planned), false);
    }

    private static IReadOnlyList<ChartPrimitive> PlanQuadrant(ChartField chart, FieldBounds bounds, ChartSeriesData data)
    {
        RequireSignedKind(chart, multiple: true);
        var negY = data.Series.Any(s => s.Values.Any(v => v < 0));
        if (negY && !data.AllowSigned)
            throw new ArgumentException("Negative series values require explicit signed opt-in.", nameof(data));
        _ = ResolveQuadrant(chart, false, negY);
        if (chart.Quadrant is ChartQuadrant.Second or ChartQuadrant.Fourth)
            throw new ArgumentException("Category-group charts do not have negative X coordinates.", nameof(chart));
        var scale = SignedValueScale(chart, data.Series.SelectMany(s => s.Values));
        var colors = data.Series.Select((_, i) => GroupColor(data, i)).ToArray();
        var planned = SignedCartesian(chart, bounds, data.Categories, data.Series.Select(s => s.Values).ToArray(),
            colors, data, null, scale, false);
        return ApplyHistoricalDecorations(chart with { GridLines = false }, bounds, RotateXAxisLabels(chart, bounds, planned), true,
            seriesColors: colors);
    }

    private static IReadOnlyList<ChartPrimitive> SignedCartesian(ChartField chart, FieldBounds b,
        IReadOnlyList<string> categories, IReadOnlyList<IReadOnlyList<double>> series,
        IReadOnlyList<RgbColor> colors, ChartSeriesData? groups, IReadOnlyList<double>? numericX,
        SignedScale yScale, bool negX)
    {
        var kind = chart.Kind;
        var multi = groups is not null;
        var bar = kind == ChartKind.Bar;
        var scatter = kind == ChartKind.Scatter;
        var n = categories.Count;
        var left = b.X + (bar ? (multi ? 73 : chart.ShowLegend ? Math.Min(95, Math.Max(28, b.Width * .25)) + 6 : 6) : multi ? 34 : 29);
        var right = b.X + b.Width - (multi && chart.ShowLegend ? 119 : bar ? 38 : scatter ? 9 : 8);
        var top = b.Y + (multi ? 15 : 9);
        var bottom = b.Y + b.Height - (bar ? (multi ? 24 : 20) : multi ? 24 : chart.ShowLegend || scatter ? 20 : 7);
        if (right - left < 36 || bottom - top < 35)
            throw new ArgumentException("Chart bounds leave too little room for signed axes and labels.", nameof(chart));
        var shapes = new List<ChartPrimitive>();
        var zeroY = bottom - yScale.Fraction(0) * (bottom - top);
        var xScale = scatter ? SignedXScale(numericX!, negX) : null;
        var zeroX = bar ? left + yScale.Fraction(0) * (right - left)
            : scatter ? left + xScale!.Fraction(0) * (right - left) : left;
        // Explicitly draw true zero-origin lines rather than attaching all geometry to plot bottom/left.
        if (bar)
        {
            shapes.Add(new ChartStroke(zeroX, top, zeroX, bottom, AxisColor));
            shapes.Add(new ChartStroke(left, bottom, right, bottom, AxisColor));
        }
        else
        {
            shapes.Add(new ChartStroke(zeroX, top, zeroX, bottom, AxisColor));
            shapes.Add(new ChartStroke(left, zeroY, right, zeroY, AxisColor));
        }
        var count = chart.AxisInterval is { } definedInterval
            ? (int)Math.Floor((yScale.Max - yScale.Min) / definedInterval + 1e-9) : 4;
        var tickInterval = chart.AxisInterval ?? (yScale.Max - yScale.Min) / 4;
        var omitEvery = Math.Max(1, (int)Math.Ceiling(count * 26.0 / (bar ? right - left : bottom - top)));
        for (var i = 0; i <= count; i++)
        {
            var value = yScale.Min + i * tickInterval;
            if (value > yScale.Max + 1e-8) break;
            var fraction = yScale.Fraction(value);
            if (bar)
            {
                var x = left + (right - left) * fraction;
                if (chart.GridLines && Math.Abs(value) > 1e-8)
                    shapes.Add(new ChartStroke(x, top, x, bottom, GridColor));
                if (i % omitEvery == 0 || i == count)
                    shapes.Add(new ChartCaption(FormatTick(value),
                        Math.Clamp(x - 9, b.X + 1, b.X + b.Width - 26), bottom + 11, 7, IsXAxisTick: true));
            }
            else
            {
                var yy = bottom - (bottom - top) * fraction;
                if (chart.GridLines && Math.Abs(value) > 1e-8)
                    shapes.Add(new ChartStroke(left, yy, right, yy, GridColor));
                if (i % omitEvery == 0 || i == count)
                    shapes.Add(new ChartCaption(FormatTick(value), b.X + 2, yy + 3, 7));
            }
        }
        if (scatter)
        {
            shapes.Add(new ChartCaption(FormatTick(xScale!.Min), left, bottom + 12, 7, IsXAxisTick: true));
            shapes.Add(new ChartCaption(FormatTick(xScale.Max), right - 30, bottom + 12, 7, IsXAxisTick: true));
            if (negX) shapes.Add(new ChartCaption("0", zeroX, bottom + 12, 7, IsXAxisTick: true));
            for (var i = 0; i < n; i++)
            {
                var px = left + xScale.Fraction(numericX![i]) * (right - left);
                var py = bottom - yScale.Fraction(series[0][i]) * (bottom - top);
                shapes.Add(Dot(px, py, 3.5, Palette[i]));
                if (chart.ShowLegend && n <= 4)
                    shapes.Add(new ChartCaption(Short(categories[i], 10), Math.Min(px + 5, right - 36),
                        Math.Max(top + 8, py - 3), 7));
            }
            return shapes;
        }
        var range = bar ? bottom - top : right - left;
        var groupWidth = range / n;
        for (var i = 0; i < n; i++)
        {
            var center = (bar ? top : left) + groupWidth * (i + .5);
            if (chart.ShowLegend)
            {
                var label = Short(categories[i], bar ? (multi ? 12 : 14) : Math.Max(2, (int)(groupWidth / 4.1)));
                shapes.Add(new ChartCaption(label, bar ? b.X + 5 : center - label.Length * 2.05,
                    bar ? center + 2.5 : bottom + 12, 7, IsXAxisTick: !bar));
            }
            for (var s = 0; s < series.Count; s++)
            {
                var value = series[s][i];
                var color = multi ? colors[s] : (bar || kind == ChartKind.Column) ? colors[i] : colors[0];
                if (bar)
                {
                    var x = left + yScale.Fraction(value) * (right - left);
                    var cellH = groupWidth * .70 / series.Count;
                    var y = center - groupWidth * .35 + s * cellH;
                    var width = Math.Abs(x - zeroX);
                    if (width > 0) shapes.Add(new ChartBar(Math.Min(x, zeroX), y, width,
                        Math.Max(.4, cellH - .8), color));
                    if (!multi)
                        shapes.Add(new ChartCaption(value.ToString("0.##", CultureInfo.InvariantCulture),
                            Math.Clamp(value < 0 ? x - 22 : x + 3, b.X + 1, b.X + b.Width - 28),
                            y + Math.Max(.4, cellH - .8) * .76, 7));
                }
                else if (kind == ChartKind.Column)
                {
                    var y = bottom - yScale.Fraction(value) * (bottom - top);
                    var cellW = groupWidth * .70 / series.Count;
                    var x = center - groupWidth * .35 + s * cellW;
                    var height = Math.Abs(y - zeroY);
                    if (height > 0) shapes.Add(new ChartBar(x, Math.Min(y, zeroY),
                        Math.Max(.4, cellW - .9), height, color));
                }
            }
        }
        if (kind is ChartKind.Line or ChartKind.Area or ChartKind.StepLine)
        {
            if (kind == ChartKind.Area)
            {
                for (var s = series.Count - 1; s >= 0; s--)
                {
                    var v = new List<VectorPoint> { new(left + groupWidth * .5, zeroY) };
                    for (var i = 0; i < n; i++)
                        v.Add(new VectorPoint(left + groupWidth * (i + .5),
                            bottom - yScale.Fraction(series[s][i]) * (bottom - top)));
                    v.Add(new VectorPoint(left + groupWidth * (n - .5), zeroY));
                    shapes.Add(new ChartSector(v, Lighten(multi ? colors[s] : colors[0])));
                }
            }
            for (var s = 0; s < series.Count; s++)
            {
                var color = multi ? colors[s] : colors[0];
                var ys = series[s].Select(v => bottom - yScale.Fraction(v) * (bottom - top)).ToArray();
                for (var i = 1; i < n; i++)
                {
                    var x0 = left + groupWidth * (i - .5);
                    var x1 = left + groupWidth * (i + .5);
                    if (kind == ChartKind.StepLine)
                    {
                        shapes.Add(new ChartStroke(x0, ys[i - 1], x1, ys[i - 1], color));
                        shapes.Add(new ChartStroke(x1, ys[i - 1], x1, ys[i], color));
                    }
                    else shapes.Add(new ChartStroke(x0, ys[i - 1], x1, ys[i], color));
                }
                for (var i = 0; i < n; i++)
                    shapes.Add(Dot(left + groupWidth * (i + .5), ys[i], 2.5, color));
            }
        }
        if (multi && chart.ShowLegend) SeriesLegend(shapes, b, groups!, b.X + b.Width - 104, b.Y + 15);
        return shapes;
    }
}
