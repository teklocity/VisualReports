using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using VisualReports.Preview.Avalonia;

namespace VisualReports.Designer.Avalonia.Properties;

/// <summary>The shape of a designer property determines which in-place editor is appropriate.</summary>
public enum PropertyValueKind
{
    /// <summary>A text value.</summary>
    String,
    /// <summary>A numeric value.</summary>
    Number,
    /// <summary>A true/false value.</summary>
    Boolean,
    /// <summary>One option from a finite list.</summary>
    Choice,
    /// <summary>An RGB color edited with an in-place swatch/dialog control.</summary>
    Color,
    /// <summary>A parent property with expandable child properties.</summary>
    Compound
}

/// <summary>
/// Metadata for a designer property. This contract intentionally does not couple properties
/// to report-field implementations or to individual Avalonia editor controls.
/// </summary>
public sealed record DesignerProperty(
    string Key, string Name, string Category, PropertyValueKind Kind, string Description,
    string? ParentKey = null);

/// <summary>Presentation binding between a property contract and its existing validated editor.</summary>
public sealed record PropertyGridEntry(
    DesignerProperty Definition, Control? Editor, Func<string>? Summary = null,
    Func<Task>? OpenDialog = null);

/// <summary>
/// IDE-style categorized/alphabetical property grid. Exposes an object selector, hierarchical
/// compound properties, property-specific inline editors, resizable columns and a description pane.
/// This view does not directly modify report definitions: the owning document/controller retains
/// validation, transactions and undo/redo authority.
/// </summary>
public sealed class IdePropertyGrid : Grid
{
    private static readonly IBrush HeaderBrush = new SolidColorBrush(Color.Parse("#E8EDF3"));
    private static readonly IBrush LineBrush = new SolidColorBrush(Color.Parse("#DBE1E8"));
    private static readonly IBrush NameBrush = new SolidColorBrush(Color.Parse("#273647"));
    private bool IsDark => ActualThemeVariant == ThemeVariant.Dark;
    private IBrush CategoryHeader => IsDark ? Brush.Parse("#344457") : HeaderBrush;
    private IBrush Divider => IsDark ? Brush.Parse("#4C5B6C") : LineBrush;
    private IBrush PropertyName => IsDark ? Brush.Parse("#E3EAF4") : NameBrush;
    private readonly ComboBox _objectPicker;
    private readonly Button _categoryButton = new() { Content = "▤", MinWidth = 33, MinHeight = 28, Padding = new Thickness(5, 2) };
    private readonly Button _alphaButton = new() { Content = "A–Z", MinWidth = 42, MinHeight = 28, Padding = new Thickness(5, 2) };
    private readonly TextBlock _title = new() { Text = "Properties", FontWeight = FontWeight.SemiBold,
        FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0) };
    private readonly TextBlock _targetType = new() { FontSize = 11, Foreground = Brushes.DimGray, Margin = new Thickness(2, 3, 2, 5) };
    private readonly TextBlock _helpName = new() { FontWeight = FontWeight.SemiBold, FontSize = 12 };
    private readonly TextBlock _helpBody = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, Foreground = NameBrush };
    private readonly ScrollViewer _propertyScroll = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };
    private readonly Grid _rows = new();
    private readonly HashSet<string> _collapsedCategories = new(StringComparer.Ordinal);
    private readonly HashSet<Control> _focusBound = [];
    private readonly HashSet<string> _collapsedCompounds = new(StringComparer.Ordinal);
    private bool _rebuilding;
    private IReadOnlyList<PropertyGridEntry> _entries = [];
    private bool _categorized = true;
    private double _labelWidth = 132;
    private string? _selectedKey;

    /// <summary>Initialize a reusable property grid with an externally owned object selector.</summary>
    public IdePropertyGrid(ComboBox objectPicker)
    {
        _objectPicker = objectPicker;
        RowDefinitions = new RowDefinitions("Auto,*,Auto");
        MinWidth = 230;
        Background = Brushes.White;
        var top = new StackPanel { Spacing = 3, Margin = new Thickness(5, 5, 5, 3) };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        header.Children.Add(_title);
        Grid.SetColumn(_categoryButton, 1); header.Children.Add(_categoryButton);
        Grid.SetColumn(_alphaButton, 2); header.Children.Add(_alphaButton);
        AutomationProperties.SetName(_categoryButton, "Show properties by category");
        AutomationProperties.SetName(_alphaButton, "Show properties alphabetically");
        AutomationProperties.SetName(_objectPicker, "Select report object to inspect");
        AutomationProperties.SetName(_helpName, "Selected property name");
        AutomationProperties.SetName(_helpBody, "Selected property description");
        ToolTip.SetTip(_categoryButton, "Categorize properties");
        ToolTip.SetTip(_alphaButton, "Sort properties alphabetically");
        _categoryButton.Click += (_, _) => { _categorized = true; RebuildRows(); };
        _alphaButton.Click += (_, _) => { _categorized = false; RebuildRows(); };
        top.Children.Add(header);
        _objectPicker.MinHeight = 30;
        top.Children.Add(_objectPicker);
        top.Children.Add(_targetType);
        Children.Add(top);
        _propertyScroll.Content = _rows;
        Grid.SetRow(_propertyScroll, 1); Children.Add(_propertyScroll);
        var bottom = new Border
        {
            BorderBrush = LineBrush, BorderThickness = new Thickness(0, 1, 0, 0),
            Background = new SolidColorBrush(Color.Parse("#F5F7FA")),
            Padding = new Thickness(9, 8), MinHeight = 67,
            Child = new StackPanel { Spacing = 4, Children = { _helpName, _helpBody } }
        };
        Grid.SetRow(bottom, 2); Children.Add(bottom);
        UpdateToolbar();
        ActualThemeVariantChanged += (_, _) => ApplyAppearance();
        ApplyAppearance();
    }

    private void ApplyAppearance()
    {
        Background = Brush.Parse(IsDark ? "#253242" : "#FFFFFF");
        _title.Foreground = Brush.Parse(IsDark ? "#EDF3FB" : "#243041");
        _targetType.Foreground = Brush.Parse(IsDark ? "#BCC9D9" : "#696969");
        _helpName.Foreground = Brush.Parse(IsDark ? "#EDF3FB" : "#243041");
        _helpBody.Foreground = Brush.Parse(IsDark ? "#E3EAF4" : "#273647");
        _objectPicker.Foreground = Brush.Parse(IsDark ? "#EDF3FB" : "#243041");
        _categoryButton.Foreground = Brush.Parse(IsDark ? "#EDF3FB" : "#243041");
        _alphaButton.Foreground = Brush.Parse(IsDark ? "#EDF3FB" : "#243041");
        // Rows are rebuilt when the category/selection changes. Apply the
        // actual appearance to the *new* editor controls, not stale ones.
        RebuildRows();
        ThemeChrome.Apply(this, IsDark);
    }

    /// <summary>Current ordering mode; independent of the object being inspected.</summary>
    public bool Categorized => _categorized;

    /// <summary>True while editor controls are being transferred between rows.</summary>
    public bool IsRebuilding => _rebuilding;

    /// <summary>Set the selected object's metadata and editors; selection does not mutate the report.</summary>
    public void Show(string targetType, IReadOnlyList<PropertyGridEntry> entries)
    {
        PropertyCatalog.Validate(entries.Select(e => e.Definition).ToArray());
        if (entries.Any(e => e.Definition.Kind != PropertyValueKind.Compound && e.Editor is null))
            throw new ArgumentException("A non-compound property is missing its editing control.", nameof(entries));
        if (entries.Any(e => e.OpenDialog is not null && e.Definition.Kind != PropertyValueKind.Compound))
            throw new ArgumentException("A dialog action must belong to a compound property.", nameof(entries));
        _targetType.Text = targetType;
        _entries = entries;
        if (!_entries.Any(e => e.Definition.Key == _selectedKey)) _selectedKey = null;
        RebuildRows();
    }

    /// <summary>Restore the top of the property list when inspecting a different object.</summary>
    public void ScrollToTop() => _propertyScroll.Offset = new Vector(0, 0);

    /// <summary>Toggle alphabetical/categorized ordering from tests or keyboard/menu integration.</summary>
    public void SetCategorized(bool categorized) { _categorized = categorized; RebuildRows(); }

    /// <summary>Toggle a compound property without changing any report data.</summary>
    public void ToggleCompound(string key)
    {
        if (!_entries.Any(e => e.Definition.Key == key && e.Definition.Kind == PropertyValueKind.Compound))
            throw new ArgumentException("No compound property with this key exists.", nameof(key));
        if (!_collapsedCompounds.Add(key)) _collapsedCompounds.Remove(key);
        RebuildRows();
    }

    /// <summary>Toggle a category header, preserving its state for later selections.</summary>
    public void ToggleCategory(string category)
    {
        if (!_entries.Any(e => e.Definition.Category == category))
            throw new ArgumentException("No such category for this object.", nameof(category));
        if (!_collapsedCategories.Add(category)) _collapsedCategories.Remove(category);
        RebuildRows();
    }

    /// <summary>True when a compound property exposes a dialog editor.</summary>
    public bool HasDialog(string key) => _entries.Any(e => e.Definition.Key == key && e.OpenDialog is not null);

    /// <summary>True when a specific child property has a visible row (used by UI acceptance checks).</summary>
    public bool IsPropertyVisible(string key) => _rows.Children.OfType<Control>()
        .Any(c => c.Tag is string tag && tag == "property:" + key);

    private void UpdateToolbar()
    {
        _categoryButton.Background = _categorized ? CategoryHeader : Brushes.Transparent;
        _alphaButton.Background = !_categorized ? CategoryHeader : Brushes.Transparent;
        ToolTip.SetTip(_categoryButton, _categorized ? "Categorized view (active)" : "Categorized view");
        ToolTip.SetTip(_alphaButton, !_categorized ? "Alphabetical view (active)" : "Alphabetical view");
    }

    private void SelectProperty(PropertyGridEntry entry)
    {
        _selectedKey = entry.Definition.Key;
        _helpName.Text = entry.Definition.Name;
        _helpBody.Text = entry.Definition.Description;
    }

    private void RebuildRows()
    {
        if (_rebuilding) return;
        _rebuilding = true;
        try
        {
            BuildRowsCore();
        }
        finally
        {
            _rebuilding = false;
            if (IsDark) ThemeChrome.Apply(_rows, dark: true);
        }
    }

    private void BuildRowsCore()
    {
        // A property editor has a single visual parent; remove old rows before reattaching it.
        // Preserve the user's divider width across selection and view-mode changes.
        if (_rows.ColumnDefinitions.Count > 0 && _rows.ColumnDefinitions[0].ActualWidth >= 70)
            _labelWidth = _rows.ColumnDefinitions[0].ActualWidth;
        _rows.Children.Clear();
        _rows.RowDefinitions.Clear();
        _rows.ColumnDefinitions.Clear();
        _rows.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(_labelWidth, GridUnitType.Pixel)) { MinWidth = 72 });
        _rows.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(4, GridUnitType.Pixel)));
        _rows.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)) { MinWidth = 75 });
        UpdateToolbar();
        if (_entries.Count == 0) { _helpName.Text = "No selection"; _helpBody.Text = "Select a single field to edit its properties. Multi-selection properties are not yet supported."; return; }
        if (_categorized)
        {
            foreach (var category in _entries.Select(e => e.Definition.Category).Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var categoryItems = _entries.Where(e => e.Definition.Category == category).ToArray();
                AddCategory(category);
                if (!_collapsedCategories.Contains(category)) AddEntries(categoryItems);
            }
        }
        else
        {
            AddEntries(_entries.OrderBy(e => e.Definition.Name, StringComparer.OrdinalIgnoreCase)
                .Where(e => e.Definition.ParentKey is null).ToArray(), alphabeticalChildren: true);
        }
        if (_rows.RowDefinitions.Count > 0)
        {
            var splitter = new GridSplitter
            {
                Background = Divider, Width = 4, HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch, ResizeDirection = GridResizeDirection.Columns,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext, Tag = "column-splitter"
            };
            Grid.SetColumn(splitter, 1); Grid.SetRow(splitter, 0);
            Grid.SetRowSpan(splitter, _rows.RowDefinitions.Count);
            _rows.Children.Add(splitter);
        }
        var selected = _entries.FirstOrDefault(e => e.Definition.Key == _selectedKey) ?? _entries[0];
        SelectProperty(selected);
    }

    private void AddEntries(IReadOnlyList<PropertyGridEntry> entries, bool alphabeticalChildren = false)
    {
        // Parent-child is metadata, not a hardcoded Font-specific layout.
        var parents = entries.Where(e => e.Definition.ParentKey is null);
        foreach (var entry in parents)
        {
            AddPropertyRow(entry, 0);
            if (entry.Definition.Kind == PropertyValueKind.Compound && !_collapsedCompounds.Contains(entry.Definition.Key))
            {
                var children = _entries.Where(e => e.Definition.ParentKey == entry.Definition.Key);
                if (alphabeticalChildren) children = children.OrderBy(e => e.Definition.Name, StringComparer.OrdinalIgnoreCase);
                foreach (var child in children) AddPropertyRow(child, 1);
            }
        }
    }

    private void AddCategory(string category)
    {
        var row = AddRow();
        var collapsed = _collapsedCategories.Contains(category);
        var button = new Button
        {
            Content = $"{(collapsed ? "▸" : "▾")}  {category}",
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(5, 4), MinHeight = 27,
            BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Divider,
            Background = CategoryHeader, FontWeight = FontWeight.SemiBold, FontSize = 12,
            Tag = "category:" + category
        };
        button.Click += (_, _) =>
        {
            ToggleCategory(category);
        };
        Grid.SetColumnSpan(button, 3); Grid.SetRow(button, row); _rows.Children.Add(button);
    }

    private void AddPropertyRow(PropertyGridEntry entry, int depth)
    {
        var row = AddRow();
        var definition = entry.Definition;
        var shade = IsDark ? (row % 2 == 0 ? "#202B38" : "#253242")
                           : (row % 2 == 0 ? "#F7F9FB" : "#FFFFFF");
        var backdrop = new Border { Background = new SolidColorBrush(Color.Parse(shade)), IsHitTestVisible = false };
        Grid.SetRow(backdrop, row); Grid.SetColumnSpan(backdrop, 3); _rows.Children.Add(backdrop);
        var label = new Button
        {
            Content = definition.Kind == PropertyValueKind.Compound
                ? $"{(_collapsedCompounds.Contains(definition.Key) ? "▸" : "▾")}  {definition.Name}"
                : definition.Name,
            Padding = new Thickness(depth == 0 ? 7 : 20, 2, 2, 2),
            MinHeight = 28, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalContentAlignment = VerticalAlignment.Center, FontSize = 11.5,
            Foreground = PropertyName, Tag = "property:" + definition.Key
        };
        ToolTip.SetTip(label, definition.Description);
        AutomationProperties.SetName(label, (definition.Kind == PropertyValueKind.Compound
            ? "Expand or collapse " : "Focus editor for ") + definition.Name + " property");
        AutomationProperties.SetHelpText(label, definition.Description);
        label.Click += (_, _) =>
        {
            SelectProperty(entry);
            if (definition.Kind == PropertyValueKind.Compound) ToggleCompound(definition.Key);
            else entry.Editor?.Focus();
        };
        Grid.SetRow(label, row); _rows.Children.Add(label);
        if (definition.Kind == PropertyValueKind.Compound)
        {
            var summary = new TextBlock
            {
                Text = entry.Summary?.Invoke() ?? "(expand)", FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 1), Tag = "summary:" + definition.Key
            };
            ToolTip.SetTip(summary, definition.Description + "  Current: " + (entry.Summary?.Invoke() ?? ""));
            summary.PointerPressed += (_, _) => { SelectProperty(entry); ToggleCompound(definition.Key); };
            if (entry.OpenDialog is null)
            {
                Grid.SetRow(summary, row); Grid.SetColumn(summary, 2); _rows.Children.Add(summary);
            }
            else
            {
                // The compound property can be expanded on the left or edited as a unit
                // with the conventional IDE ellipsis button on the right.
                var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                content.Children.Add(summary);
                var browse = new Button
                {
                    Content = "…", MinWidth = 30, MinHeight = 25,
                    Padding = new Thickness(4, 0), Margin = new Thickness(1, 1, 4, 1),
                    Tag = "dialog:" + definition.Key
                };
                AutomationProperties.SetName(browse, "Edit " + definition.Name + " property");
                ToolTip.SetTip(browse, "Open " + definition.Name + " dialog");
                browse.Click += async (_, _) =>
                {
                    SelectProperty(entry);
                    browse.IsEnabled = false;
                    try { await entry.OpenDialog(); }
                    finally { browse.IsEnabled = true; }
                };
                Grid.SetColumn(browse, 1); content.Children.Add(browse);
                Grid.SetRow(content, row); Grid.SetColumn(content, 2); _rows.Children.Add(content);
            }
        }
        else if (entry.Editor is Control editor)
        {
            editor.MinHeight = 25;
            editor.VerticalAlignment = VerticalAlignment.Center;
            editor.HorizontalAlignment = HorizontalAlignment.Stretch;
            editor.Margin = new Thickness(3, 1, 5, 1);
            editor.Tag = "editor:" + definition.Key;
            // A compact visual grid may omit duplicate checkbox text, but assistive
            // technology still needs the full property name on its actual editor.
            AutomationProperties.SetName(editor, definition.Name);
            AutomationProperties.SetHelpText(editor, definition.Description);
            // The label conveys the property name. Duplicate words in checkbox cells
            // would make the grid look like a form, not an IDE property list.
            if (editor is CheckBox checkbox) checkbox.Content = null;
            if (_focusBound.Add(editor))
                editor.GotFocus += (_, _) =>
                {
                    if (editor.Tag is string tag && tag.StartsWith("editor:", StringComparison.Ordinal))
                    {
                        var active = _entries.FirstOrDefault(item => item.Definition.Key == tag[7..]);
                        if (active is not null) SelectProperty(active);
                    }
                };
            Grid.SetRow(editor, row); Grid.SetColumn(editor, 2); _rows.Children.Add(editor);
        }
        var rule = new Border { BorderBrush = Divider, BorderThickness = new Thickness(0, 0, 0, .5), IsHitTestVisible = false };
        Grid.SetRow(rule, row); Grid.SetColumnSpan(rule, 3); _rows.Children.Add(rule);
    }

    private int AddRow()
    {
        _rows.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        return _rows.RowDefinitions.Count - 1;
    }
}
