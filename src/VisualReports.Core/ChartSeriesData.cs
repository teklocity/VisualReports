namespace VisualReports.Core;

/// <summary>One named historical-style chart group: caller-owned values, optional fill color and display caption.</summary>
/// <remarks>The constructor of <see cref="ChartSeriesData"/> copies every value; retaining
/// and mutating a caller's input array cannot change an already composed report.</remarks>
public sealed record ChartSeries(string Name, IReadOnlyList<double> Values,
    RgbColor? FillColor = null, string? Caption = null);

/// <summary>Output-neutral, immutable categories and multiple aligned numeric series.</summary>
/// <remarks>
/// A report definition contains only the chart kind and bounds. Data is supplied explicitly
/// through ReportExecution.SetValue; there is no implicit database, query, or scheduler.
/// Maximum sixteen categories and eight series; extended layouts must have sufficient physical area.
/// </remarks>
public sealed class ChartSeriesData
{
    private readonly IReadOnlyList<string> _categories;
    private readonly IReadOnlyList<ChartSeries> _series;

    /// <summary>Validate and deep-snapshot all categories and series.</summary>
    public ChartSeriesData(IEnumerable<string> categories, IEnumerable<ChartSeries> series, bool allowSigned = false)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(series);
        var names = categories.ToArray();
        var source = series.ToArray();
        if (names.Length is < 1 or > 16 || source.Length is < 1 or > 8)
            throw new ArgumentException("Charts allow 1–16 categories and 1–8 series.");
        if (names.Any(name => !ValidLabel(name)))
            throw new ArgumentException("Category captions must contain 1–30 printable ASCII characters.", nameof(categories));
        var copied = new ChartSeries[source.Length];
        var anyNonZero = false;
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var s = 0; s < source.Length; s++)
        {
            var row = source[s];
            if (row is null || !ValidLabel(row.Name) || !unique.Add(row.Name) || row.Values is null || row.Values.Count != names.Length)
                throw new ArgumentException("Each named series must have exactly one value per category and a unique name.", nameof(series));
            var values = row.Values.ToArray();
            foreach (var value in values)
            {
                if (!double.IsFinite(value) || (value < 0 && !allowSigned) || Math.Abs(value) > 1e12)
                    throw new ArgumentException("Chart values must be finite, nonnegative and at most 1e12.", nameof(series));
                anyNonZero |= value != 0;
            }
            if (row.Caption is not null && !ValidLabel(row.Caption))
                throw new ArgumentException("Group caption must contain 1–30 printable ASCII characters.", nameof(series));
            copied[s] = new ChartSeries(row.Name, Array.AsReadOnly(values), row.FillColor, row.Caption);
        }
        if (!anyNonZero) throw new ArgumentException("At least one chart value must be nonzero.", nameof(series));
        _categories = Array.AsReadOnly(names);
        _series = Array.AsReadOnly(copied);
        AllowSigned = allowSigned;
    }

    /// <summary>Immutable category snapshot shared across each series.</summary>
    public IReadOnlyList<string> Categories => _categories;
    /// <summary>Immutable series names and values, in the supplied order.</summary>
    public IReadOnlyList<ChartSeries> Series => _series;
    /// <summary>Explicit signed-series opt-in; existing callers remain positive-only.</summary>
    public bool AllowSigned { get; }

    private static bool ValidLabel(string? label)
        => !string.IsNullOrWhiteSpace(label) && label.Length <= 30 &&
            label.All(c => c >= 32 && c <= 126);
}
