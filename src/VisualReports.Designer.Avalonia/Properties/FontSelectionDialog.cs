using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using VisualReports.Core;
using VisualReports.Preview.Avalonia;
using VisualReports.Rendering.Skia;

namespace VisualReports.Designer.Avalonia.Properties;

/// <summary>Immutable proposed font setting; opening or cancelling the dialog never mutates a report.</summary>
public sealed record FontSelection(
    StandardFontFamily Family, double SizePoints, bool Bold, bool Italic, bool Underline,
    string? FontName = null)
{
    /// <summary>Reject values that cannot be represented in the current validated report definition.</summary>
    public void Validate()
    {
        if (!Enum.IsDefined(Family) || !double.IsFinite(SizePoints) || SizePoints <= 0 || SizePoints > 200)
            throw new ArgumentOutOfRangeException(nameof(SizePoints),
                "Select a supported font family and a font size greater than 0 and at most 200 pt.");
        if (FontName is not null && (FontName.Length is 0 or > 128 || FontName != FontName.Trim() ||
            FontName.Any(char.IsControl)))
            throw new ArgumentException("Invalid installed font family name.", nameof(FontName));
    }

    /// <summary>Capture the current font without including unrelated field properties.</summary>
    public static FontSelection From(TextField field) =>
        new(field.FontFamily, field.FontSize, field.Bold, field.Italic, field.Underline, field.FontName);

    /// <summary>Apply all five font attributes together, leaving other field properties unchanged.</summary>
    public TextField Apply(TextField field)
    {
        Validate();
        return field with
        {
            FontFamily = Family, FontSize = SizePoints, Bold = Bold,
            Italic = Italic, Underline = Underline, FontName = FontName
        };
    }
}

/// <summary>
/// Cross-platform, modal font editor for families supported by the portable PDF writer.
/// The caller owns the single validated document transaction, so OK commits once and Cancel
/// (including closing the window) makes no changes.
/// </summary>
public sealed class FontSelectionDialog : Window
{
    private readonly ComboBox _family = new() { MinHeight = 32, MaxDropDownHeight = 270,
        HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _size = new() { MinHeight = 32, IsEditable = true, MaxDropDownHeight = 210,
        HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _pdfStatus = new()
    {
        Content = "PDF compatibility fonts", FontSize = 11, IsChecked = true,
        RenderTransform = new ScaleTransform(0.88, 0.88),
        RenderTransformOrigin = new RelativePoint(0, 0.5, RelativeUnit.Relative)
    };
    private readonly List<(ComboBoxItem Item, string Name)> _familyItems = [];
    private readonly List<ComboBoxItem> _installedItems = [];
    private ComboBoxItem? _lastStandardItem;
    private readonly SkiaMixedTextMetrics _fontEligibility = new();
    private readonly CheckBox _bold = new() { Content = "Bold" };
    private readonly CheckBox _italic = new() { Content = "Italic" };
    private readonly CheckBox _underline = new() { Content = "Underline" };
    private readonly TextBlock _sample = new()
    {
        Text = "AaBbCcYyZz   0123456789\nThe quick brown fox jumps over the lazy dog.",
        TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
    };
    private readonly TextBlock _validation = new()
    {
        Foreground = new SolidColorBrush(Color.Parse("#9B2C2C")), FontSize = 12,
        TextWrapping = TextWrapping.Wrap
    };
    private readonly Button _ok = new() { Content = "OK", MinWidth = 96, MinHeight = 33, IsDefault = true };
    private readonly Button _cancel = new() { Content = "Cancel", MinWidth = 96, MinHeight = 33, IsCancel = true };

    /// <summary>Build a modal, live-preview font picker from an immutable copy of the field's font.</summary>
    public FontSelectionDialog(FontSelection original)
    {
        original.Validate();
        Title = "Font — Visual Reports";
        Width = 560; MinWidth = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        PopulateFontCatalog(original.Family);
        if (original.FontName is not null)
        {
            _pdfStatus.IsChecked = false;
            var current = _installedItems.FirstOrDefault(i =>
                string.Equals(i.Tag as string, original.FontName, StringComparison.OrdinalIgnoreCase));
            if (current is not null) _family.SelectedItem = current;
            // If a definition was made on another machine, show its exact family
            // and fail closed in TrySelection instead of silently selecting Helvetica.
            else
            {
                var missing = new ComboBoxItem { Tag = original.FontName, Content = original.FontName,
                    IsEnabled = false };
                _family.Items.Add(missing);
                _family.SelectedItem = missing;
            }
            UpdateFontLabels();
        }
        foreach (var pt in new[] { 6, 7, 8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 36, 48, 72 })
            _size.Items.Add(pt.ToString(CultureInfo.InvariantCulture));
        _size.Text = original.SizePoints.ToString("0.###", CultureInfo.InvariantCulture);
        _bold.IsChecked = original.Bold;
        _italic.IsChecked = original.Italic;
        _underline.IsChecked = original.Underline;

        // A compact native-feeling layout: no filler row, explanatory paragraph or
        // duplicated caption. A validation line appears only for an actual problem.
        var layout = new Grid
        {
            Margin = new Thickness(17, 15),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto")
        };
        var selectors = new Grid { ColumnDefinitions = new ColumnDefinitions("3*,*"), ColumnSpacing = 13 };
        var fontColumn = new StackPanel { Spacing = 5 };
        var fontHeading = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 9,
            VerticalAlignment = VerticalAlignment.Center
        };
        fontHeading.Children.Add(new TextBlock
        {
            Text = "Font family", FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        fontHeading.Children.Add(_pdfStatus);
        fontColumn.Children.Add(fontHeading);
        fontColumn.Children.Add(_family);
        selectors.Children.Add(fontColumn);
        var sizeColumn = new StackPanel { Spacing = 5 };
        sizeColumn.Children.Add(new TextBlock { Text = "Size (pt)", FontWeight = FontWeight.SemiBold });
        sizeColumn.Children.Add(_size);
        Grid.SetColumn(sizeColumn, 1); selectors.Children.Add(sizeColumn);
        layout.Children.Add(selectors);

        var styles = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 21,
            Margin = new Thickness(0, 12, 0, 13)
        };
        styles.Children.Add(_bold); styles.Children.Add(_italic); styles.Children.Add(_underline);
        Grid.SetRow(styles, 1); layout.Children.Add(styles);
        var sampleArea = new StackPanel { Spacing = 5 };
        sampleArea.Children.Add(new TextBlock { Text = "Preview", FontWeight = FontWeight.SemiBold });
        sampleArea.Children.Add(new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.Parse("#BCC8D7")),
            BorderThickness = new Thickness(1), Padding = new Thickness(11, 10),
            Height = 98, ClipToBounds = true, Child = _sample
        });
        Grid.SetRow(sampleArea, 2); layout.Children.Add(sampleArea);
        _validation.Margin = new Thickness(0, 7, 0, 0);
        _validation.IsVisible = false;
        Grid.SetRow(_validation, 3); layout.Children.Add(_validation);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10, Margin = new Thickness(0, 12, 0, 0)
        };
        actions.Children.Add(_ok); actions.Children.Add(_cancel);
        Grid.SetRow(actions, 4); layout.Children.Add(actions);
        Content = layout;
        _family.SelectionChanged += (_, _) =>
        {
            if (_family.SelectedItem is ComboBoxItem { Tag: StandardFontFamily } standard)
                _lastStandardItem = standard;
            UpdatePreview();
        };
        _pdfStatus.IsCheckedChanged += (_, _) =>
        {
            // Switching the PDF constraint back on must restore a supported face,
            // not leave a now-disabled item as the currently selected font.
            if (_pdfStatus.IsChecked == true && _family.SelectedItem is ComboBoxItem { Tag: string })
                _family.SelectedItem = _lastStandardItem ?? _familyItems[0].Item;
            UpdateFontLabels();
            UpdatePreview();
        };
        _size.PropertyChanged += (_, e) =>
        {
            if (e.Property == ComboBox.TextProperty || e.Property == ComboBox.SelectedItemProperty)
                UpdatePreview();
        };
        _bold.IsCheckedChanged += (_, _) => UpdatePreview();
        _italic.IsCheckedChanged += (_, _) => UpdatePreview();
        _underline.IsCheckedChanged += (_, _) => UpdatePreview();
        _ok.Click += (_, _) =>
        {
            if (TrySelection(out var selection)) Close(selection);
        };
        _cancel.Click += (_, _) => Close(null);
        Closed += (_, _) => _fontEligibility.Dispose();
        UpdatePreview();
    }

    /// <summary>Offer standard PDF faces and a selectable installed-font catalog when the
    /// optional PDF compatibility filter is off.</summary>
    private void PopulateFontCatalog(StandardFontFamily selected)
    {
        foreach (var family in Enum.GetValues<StandardFontFamily>())
        {
            var item = new ComboBoxItem { Tag = family };
            _familyItems.Add((item, family.ToString()));
            _family.Items.Add(item);
            if (family == selected)
            {
                _lastStandardItem = item;
                _family.SelectedItem = item;
            }
        }
        // Font-aware composition and Skia PDF export preserve selected family names.
        // This deliberately does NOT alias Arial to Helvetica or claim that all
        // fonts can legally be embedded in PDFs on every workstation.
        foreach (var name in FontManager.Current.SystemFonts
            .Select(f => f.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(n => !PdfFontCompatibility.IsStandard(n))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
        {
            var item = new ComboBoxItem
            {
                Tag = name,
                IsEnabled = false
            };
            ToolTip.SetTip(item, "Installed font; uses the font-aware exporter when selected.");
            _installedItems.Add(item);
            _familyItems.Add((item, name));
            _family.Items.Add(item);
        }
        UpdateFontLabels();
    }

    private void UpdateFontLabels()
    {
        var annotate = _pdfStatus.IsChecked == true;
        foreach (var (item, name) in _familyItems)
            item.Content = PdfFontCompatibility.Label(name, annotate);
        // Unchecking must really unlock installed fonts; the selected family is
        // persisted by name and drawn only by a font-aware output backend.
        foreach (var item in _installedItems) item.IsEnabled = !annotate;
    }

    /// <summary>For designer integration checks; this flag affects display only, never report data.</summary>
    public bool ShowPdfCompatibility
    {
        get => _pdfStatus.IsChecked == true;
        set => _pdfStatus.IsChecked = value;
    }

    /// <summary>For GUI regression checks: the installed-font state must follow the checkbox.</summary>
    public int InstalledFontCount => _installedItems.Count;
    /// <summary>True only when the installed-font choices can be clicked in this mode.</summary>
    public bool InstalledFontsEnabled => _installedItems.Count > 0 && _installedItems.All(i => i.IsEnabled);

    /// <summary>For GUI regression checks: choose an installed font without mutating report data.</summary>
    public bool SelectInstalledFontForDiagnostics()
    {
        if (_installedItems.Count == 0 || _pdfStatus.IsChecked == true) return false;
        foreach (var item in _installedItems)
        {
            _family.SelectedItem = item;
            if (TrySelection(out _)) return true;
        }
        UpdatePreview();
        return false;
    }

    /// <summary>For designer integration checks; always computed from immutable font metadata.</summary>
    public string FamilyDisplayName(StandardFontFamily family) =>
        (string)(_familyItems.First(p => p.Item.Tag is StandardFontFamily f && f == family).Item.Content ?? "");

    /// <summary>Read a proposed setting without applying it to a report; false for invalid size.</summary>
    public bool TrySelection(out FontSelection? selection)
    {
        selection = null;
        if (!double.TryParse(_size.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var size))
            return false;
        var selected = _family.SelectedItem as ComboBoxItem;
        if (selected is null) return false;
        var standard = selected.Tag is StandardFontFamily f ? f :
            _lastStandardItem?.Tag is StandardFontFamily fallback ? fallback : StandardFontFamily.Helvetica;
        string? name = selected.Tag as string;
        if (name is not null && (_pdfStatus.IsChecked == true ||
            !_installedItems.Contains(selected) || !selected.IsEnabled)) return false;
        var proposed = new FontSelection(standard, size, _bold.IsChecked == true,
            _italic.IsChecked == true, _underline.IsChecked == true, name);
        try
        {
            proposed.Validate();
            if (name is not null)
                _ = _fontEligibility.InstalledWidth("AaBb123", size,
                    proposed.Bold, proposed.Italic, name);
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
        selection = proposed;
        return true;
    }

    /// <summary>Supports headless dialog state/validation tests without opening an owner window.</summary>
    public void SetSelectionForDiagnostics(FontSelection proposed)
    {
        if (proposed.FontName is not null)
        {
            ShowPdfCompatibility = false;
            _family.SelectedItem = _installedItems.First(i =>
                string.Equals(i.Tag as string, proposed.FontName, StringComparison.OrdinalIgnoreCase));
        }
        else _family.SelectedItem = _familyItems.First(pair => pair.Item.Tag is StandardFontFamily f && f == proposed.Family).Item;
        _size.SelectedItem = null;
        _size.Text = proposed.SizePoints.ToString("R", CultureInfo.InvariantCulture);
        _bold.IsChecked = proposed.Bold;
        _italic.IsChecked = proposed.Italic;
        _underline.IsChecked = proposed.Underline;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (!TrySelection(out var selection) || selection is null)
        {
            SetValidation(_family.SelectedItem is ComboBoxItem { Tag: string }
                ? "This family isn't available to the font-aware PDF renderer on this computer."
                : "Enter a valid size greater than 0 and at most 200 pt.");
            return;
        }
        SetValidation(null);
        _sample.FontFamily = selection.FontName is not null
            ? new FontFamily(selection.FontName) : PreviewPageCanvas.Font(selection.Family);
        UpdatePreviewStyle();
    }

    private void SetValidation(string? message)
    {
        _validation.Text = message ?? "";
        _validation.IsVisible = !string.IsNullOrEmpty(message);
        _ok.IsEnabled = message is null;
    }

    private void UpdatePreviewStyle()
    {
        if (!double.TryParse(_size.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var size) ||
            !double.IsFinite(size) || size <= 0 || size > 200)
            return;
        _sample.FontSize = Math.Clamp(size, 6, 25); // Preview UI is bounded; persisted points are unchanged.
        _sample.FontWeight = _bold.IsChecked == true ? FontWeight.Bold : FontWeight.Normal;
        _sample.FontStyle = _italic.IsChecked == true ? FontStyle.Italic : FontStyle.Normal;
        _sample.TextDecorations = _underline.IsChecked == true ? TextDecorations.Underline : null;
    }
}
