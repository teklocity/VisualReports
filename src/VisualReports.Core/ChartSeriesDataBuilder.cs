namespace VisualReports.Core;

/// <summary>One named, editable chart group before it is snapshotted for report execution.</summary>
/// <remarks>
/// This .NET authoring helper reflects the original Visual Charts named-group workflow,
/// but is not a COM or binary-compatibility wrapper. Group items are ordered by category;
/// all groups must have the same category names in the same order when built.
/// </remarks>
public sealed class ChartGroupBuilder
{
    private readonly List<ChartGroupItem> _items = [];

    internal ChartGroupBuilder(string name) => Name = name;

    /// <summary>Unique group identifier.</summary>
    public string Name { get; }
    /// <summary>Optional legend caption; defaults to <see cref="Name"/>.</summary>
    public string? Caption { get; set; }
    /// <summary>Optional color applied to the group's series.</summary>
    public RgbColor? FillColor { get; set; }
    /// <summary>Number of category items in this group.</summary>
    public int Count => _items.Count;

    /// <summary>Add a unique named category, preserving insertion order.</summary>
    public void Add(string key, double value)
    {
        ValidateKey(key, nameof(key));
        if (_items.Any(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A category with this name already exists in the group.", nameof(key));
        _items.Add(new ChartGroupItem(key, value));
    }

    /// <summary>Read an item using the historical one-based index convention.</summary>
    public ChartGroupItem Item(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > _items.Count)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex));
        return _items[oneBasedIndex - 1];
    }

    /// <summary>Read an item by its case-insensitive category key.</summary>
    public ChartGroupItem Item(string key)
        => _items.FirstOrDefault(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase))
           ?? throw new KeyNotFoundException($"Category '{key}' not found.");

    /// <summary>Change an existing item value; no report already executed is affected.</summary>
    public void SetValue(string key, double value)
    {
        var index = _items.FindIndex(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new KeyNotFoundException($"Category '{key}' not found.");
        _items[index] = _items[index] with { Value = value };
    }

    /// <summary>Remove the item at a historical one-based index.</summary>
    public void Remove(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > _items.Count)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex));
        _items.RemoveAt(oneBasedIndex - 1);
    }

    /// <summary>Remove the item identified by its case-insensitive category key.</summary>
    public void Remove(string key)
    {
        var index = _items.FindIndex(x => string.Equals(x.Key, key, StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new KeyNotFoundException($"Category '{key}' not found.");
        _items.RemoveAt(index);
    }

    /// <summary>Clear every item in this group.</summary>
    public void RemoveAll() => _items.Clear();

    internal IReadOnlyList<ChartGroupItem> SnapshotItems() => _items.ToArray();

    internal static void ValidateKey(string? key, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 30 || key.Any(c => c < 32 || c > 126))
            throw new ArgumentException("Names must contain 1–30 printable ASCII characters.", parameterName);
    }
}

/// <summary>One immutable category/value pair returned from a mutable chart group.</summary>
public sealed record ChartGroupItem(string Key, double Value);

/// <summary>Mutable named-group authoring adapter for immutable runtime chart series.</summary>
/// <remarks>
/// Supports Add/Remove/RemoveAll/Count and named or one-based indexed Item lookup,
/// as in the historical chart controls. Call <see cref="Build"/> before assigning
/// the result via ReportExecution.SetValue; later edits do not mutate that snapshot.
/// This does not implement the original COM dispatch interfaces.
/// </remarks>
public sealed class ChartSeriesDataBuilder
{
    private readonly List<ChartGroupBuilder> _groups = [];

    /// <summary>Number of named groups.</summary>
    public int Count => _groups.Count;

    /// <summary>Create a new, uniquely named group and return it for adding items.</summary>
    public ChartGroupBuilder Add(string name)
    {
        ChartGroupBuilder.ValidateKey(name, nameof(name));
        if (_groups.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A chart group with this name already exists.", nameof(name));
        var group = new ChartGroupBuilder(name);
        _groups.Add(group);
        return group;
    }

    /// <summary>Get a group using a historical one-based index.</summary>
    public ChartGroupBuilder Item(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > _groups.Count)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex));
        return _groups[oneBasedIndex - 1];
    }

    /// <summary>Get a group by case-insensitive key.</summary>
    public ChartGroupBuilder Item(string name)
        => _groups.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
           ?? throw new KeyNotFoundException($"Group '{name}' not found.");

    /// <summary>Remove a group by its historical one-based index.</summary>
    public void Remove(int oneBasedIndex)
    {
        if (oneBasedIndex < 1 || oneBasedIndex > _groups.Count)
            throw new ArgumentOutOfRangeException(nameof(oneBasedIndex));
        _groups.RemoveAt(oneBasedIndex - 1);
    }

    /// <summary>Remove a group by name.</summary>
    public void Remove(string name)
    {
        var index = _groups.FindIndex(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new KeyNotFoundException($"Group '{name}' not found.");
        _groups.RemoveAt(index);
    }

    /// <summary>Remove every group.</summary>
    public void RemoveAll() => _groups.Clear();

    /// <summary>Validate and create an immutable report-execution snapshot.</summary>
    /// <remarks>
    /// Unlike the legacy positional C++ drawing path, category mismatches are rejected
    /// rather than silently plotting values beneath incorrect labels.
    /// </remarks>
    public ChartSeriesData Build(bool allowSigned = false)
    {
        if (_groups.Count == 0) throw new InvalidOperationException("At least one chart group is required.");
        var first = _groups[0].SnapshotItems();
        if (first.Count == 0) throw new InvalidOperationException("Chart groups must contain categories.");
        var categories = first.Select(x => x.Key).ToArray();
        var series = new List<ChartSeries>(_groups.Count);
        foreach (var group in _groups)
        {
            var items = group.SnapshotItems();
            if (items.Count != categories.Length ||
                items.Where((item, i) => !string.Equals(item.Key, categories[i], StringComparison.OrdinalIgnoreCase)).Any())
                throw new ArgumentException("Chart group categories must match the first group's order and keys.");
            series.Add(new ChartSeries(group.Name, items.Select(x => x.Value).ToArray(), group.FillColor, group.Caption));
        }
        return new ChartSeriesData(categories, series, allowSigned);
    }
}
