using System.Globalization;

namespace VisualReports.Designer.Avalonia;

public sealed partial class DesignerWindow
{
    private static string FormatChartLimit(double? value, double fallback)
        => (value ?? fallback).ToString("0.########", CultureInfo.InvariantCulture);
}
