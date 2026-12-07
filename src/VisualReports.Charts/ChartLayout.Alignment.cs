using VisualReports.Core;

namespace VisualReports.Charts;

public static partial class ChartLayout
{
    // Historical COM ChartAlignment: 0 horizontal, 1 vertical.  The new optional
    // property delegates to existing Bar/Column primitives; no output renderer
    // gains a different rendering path.  Null leaves old report layout untouched.
    private static ChartField ApplyOriginalAlignment(ChartField chart)
    {
        if (chart.Alignment is null) return chart;
        if (!Enum.IsDefined(chart.Alignment.Value) ||
            chart.Kind is not (ChartKind.Bar or ChartKind.Column))
            throw new ArgumentException("Original chart alignment applies only to Bar and Column.", nameof(chart));
        var effectiveKind = chart.Alignment.Value == ChartAlignment.Horizontal ? ChartKind.Bar : ChartKind.Column;
        return chart.Kind == effectiveKind ? chart : chart with { Kind = effectiveKind };
    }
}
