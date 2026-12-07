using System.Globalization;
using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Explicit value-axis limit support, keeping the existing automatic-layout path unchanged.</summary>
public static partial class ChartLayout
{
    private sealed record ValueAxis(double Minimum, double Maximum, double Interval)
    {
        internal double Fraction(double value) => (value - Minimum) / (Maximum - Minimum);
    }

    private static ValueAxis? ReadAxis(ChartField chart, IEnumerable<double> values)
    {
        if (chart.AxisMinimum is null && chart.AxisMaximum is null && chart.AxisInterval is null)
            return null;
        if (chart.AxisMinimum is not { } min || chart.AxisMaximum is not { } max ||
            chart.AxisInterval is not { } interval || !double.IsFinite(min) ||
            !double.IsFinite(max) || !double.IsFinite(interval) || min < 0 ||
            max > 1e12 || max <= min || interval <= 0 ||
            (max - min) / interval is < 1 or > 32 ||
            chart.Kind is not (ChartKind.Bar or ChartKind.Column or ChartKind.Line or
                ChartKind.Area or ChartKind.StepLine or ChartKind.Scatter))
            throw new ArgumentException("Invalid or unsupported explicit chart value-axis limits.", nameof(chart));
        // No invisible clipping: a mismatched user-supplied scale is an explicit configuration error.
        if (values.Any(v => !double.IsFinite(v) || v < min || v > max))
            throw new ArgumentException("The chart contains values outside its explicit value-axis limits.", nameof(values));
        return new ValueAxis(min, max, interval);
    }

    private static string FormatTick(double tick)
        => tick.ToString("G6", CultureInfo.InvariantCulture);

    private static void AddConfiguredTicks(List<ChartPrimitive> into, FieldBounds bounds,
        ChartKind kind, bool legend, bool multiSeries, ValueAxis axis, bool drawGrid)
    {
        // Use the identical plot rectangles as the existing single- and multi-series layouts.
        double left, right, top, bottom;
        if (multiSeries)
        {
            left = bounds.X + (kind == ChartKind.Bar ? 73 : 34);
            right = bounds.X + bounds.Width - (legend ? 108 : 0) - 11;
            top = bounds.Y + 15;
            bottom = bounds.Y + bounds.Height - 24;
        }
        else if (kind == ChartKind.Bar)
        {
            var labelWidth = legend ? Math.Min(95, Math.Max(28, bounds.Width * .25)) : 0;
            left = bounds.X + 6 + labelWidth;
            right = left + bounds.Width - labelWidth - 44;
            top = bounds.Y + 6;
            bottom = bounds.Y + bounds.Height - 20;
        }
        else
        {
            left = bounds.X + 29;
            right = bounds.X + bounds.Width - (kind == ChartKind.Scatter ? 9 : 8);
            top = bounds.Y + 9;
            bottom = bounds.Y + bounds.Height - (kind == ChartKind.Scatter ? 20 : legend ? 20 : 7);
        }
        if (right <= left || bottom <= top) return;
        var intervals = (int)Math.Floor((axis.Maximum - axis.Minimum) / axis.Interval + 1e-10);
        var labelSpacing = kind == ChartKind.Bar ? 26.0 : 12.0;
        var axisLength = kind == ChartKind.Bar ? right - left : bottom - top;
        var labelEvery = Math.Max(1, (int)Math.Ceiling(intervals * labelSpacing / axisLength));
        for (var step = 0; step <= intervals; step++)
        {
            var tick = axis.Minimum + step * axis.Interval;
            var fraction = axis.Fraction(tick);
            var isEnd = step == 0 || Math.Abs(tick - axis.Maximum) < 1e-8;
            if (kind == ChartKind.Bar)
            {
                var x = left + fraction * (right - left);
                into.Add(new ChartStroke(x, bottom, x, bottom + (drawGrid ? 0 : 3), AxisColor));
                if (drawGrid && !isEnd)
                    into.Add(new ChartStroke(x, top, x, bottom, GridColor));
                if (step % labelEvery == 0 || step == intervals)
                {
                    var label = FormatTick(tick);
                    var labelX = Math.Clamp(x - label.Length * 2.0, bounds.X + 1,
                        bounds.X + bounds.Width - label.Length * 4 - 1);
                    into.Add(new ChartCaption(label, labelX, bottom + 11, 7));
                }
            }
            else
            {
                var y = bottom - fraction * (bottom - top);
                into.Add(new ChartStroke(left - (drawGrid ? 0 : 3), y, left, y, AxisColor));
                if (drawGrid && !isEnd)
                    into.Add(new ChartStroke(left, y, right, y, GridColor));
                if (!isEnd && step % labelEvery == 0)
                    into.Add(new ChartCaption(FormatTick(tick), bounds.X + 2, y + 3, 7));
            }
        }
    }
}
