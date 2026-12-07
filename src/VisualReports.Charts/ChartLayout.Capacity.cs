using VisualReports.Core;

namespace VisualReports.Charts;

/// <summary>Bounds checks for expanded chart collections without changing old small-chart geometry.</summary>
public static partial class ChartLayout
{
    private static void ValidateExtendedCapacity(ChartField chart, FieldBounds plot, int categories, int series)
    {
        // The old C++ collections did not impose the modern 8/5 limits. The expanded
        // .NET model is intentionally bounded to 16/8, with a fail-closed physical
        // legibility check rather than truncated data, hidden legend rows or labels.
        // Existing <=8-category, <=5-series layouts are preserved exactly.
        if (categories <= 8 && series <= 5) return;
        var b = plot;
        if (!double.IsFinite(b.Width) || !double.IsFinite(b.Height))
            throw new ArgumentException("Chart bounds must be finite.", nameof(chart));
        var needsLegend = chart.ShowLegend && series > 1;
        if (needsLegend && b.Height < 26 + 17 * series)
            throw new ArgumentException("Chart height is insufficient for all series legend entries; enlarge the chart.", nameof(chart));

        if (chart.Kind == ChartKind.Bar)
        {
            var minRow = series == 1 ? 12.0 : Math.Max(12.0, series * 2.8 + 4);
            if (b.Height < 35 + categories * minRow)
                throw new ArgumentException("Chart height is insufficient for all category bars; enlarge the chart.", nameof(chart));
        }
        else if (chart.Kind == ChartKind.Pie || chart.Kind == ChartKind.Doughnut)
        {
            if (series > 1 || b.Width < 380 || b.Height < categories * 15 + 20)
                throw new ArgumentException("Proportional chart is too small for all categories or groups; enlarge the chart.", nameof(chart));
        }
        else if (chart.Kind == ChartKind.Radar)
        {
            if (b.Width < categories * 25 || b.Height < 240)
                throw new ArgumentException("Radar chart is too small for its category labels; enlarge the chart.", nameof(chart));
        }
        else if (chart.Kind != ChartKind.Scatter)
        {
            var minimumInterval = series == 1 ? 20.0 : Math.Max(22.0, series * 4.0);
            var legend = needsLegend ? 120 : 0;
            if (b.Width < 52 + legend + categories * minimumInterval || b.Height < 165)
                throw new ArgumentException("Chart bounds are too small for all categories/series; enlarge the chart.", nameof(chart));
        }
        else if (b.Width < 240 || b.Height < 150)
            throw new ArgumentException("Scatter bounds are too small for all data points; enlarge the chart.", nameof(chart));
    }
}
