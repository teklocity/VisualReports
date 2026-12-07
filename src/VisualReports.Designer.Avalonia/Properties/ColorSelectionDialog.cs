using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using VisualReports.Core;

namespace VisualReports.Designer.Avalonia.Properties;

/// <summary>
/// Output-neutral opaque-RGB color selector for text fields. Stages a proposed value
/// without touching the report; the caller owns the validated undo transaction.
/// The palette is a convenience, and #RRGGBB entry provides all 24-bit RGB colors.
/// </summary>
public sealed class ColorSelectionDialog : Window
{
    private readonly TextBox _hex = new() { MinHeight = 32, PlaceholderText = "#RRGGBB" };
    private readonly Border _swatch = new() { Width = 55, Height = 33, BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray };
    private readonly TextBlock _message = new() { Foreground = Brushes.Firebrick, FontSize = 12, MinHeight = 20 };
    private readonly Button _ok = new() { Content = "OK", MinWidth = 85, IsDefault = true };

    /// <summary>Open with the field's existing foreground color.</summary>
    public ColorSelectionDialog(RgbColor current, string usage = "foreground")
    {
        Title = $"{char.ToUpperInvariant(usage[0])}{usage[1..]} color — Visual Reports";
        Width = 430; Height = 355; MinWidth = 395; MinHeight = 340;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new Grid { Margin = new Thickness(17), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*,Auto") };
        root.Children.Add(new TextBlock { Text = $"Choose a {usage} color", FontSize = 18,
            FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 13) });
        var entryRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        var field = new StackPanel { Spacing = 5 };
        field.Children.Add(new TextBlock { Text = "RGB color", FontWeight = FontWeight.Medium });
        AutomationProperties.SetName(_hex, $"{usage} color hexadecimal RGB value");
        field.Children.Add(_hex);
        entryRow.Children.Add(field);
        var swatchLabel = new StackPanel { Spacing = 5 };
        swatchLabel.Children.Add(new TextBlock { Text = "Preview", FontWeight = FontWeight.Medium });
        swatchLabel.Children.Add(_swatch);
        Grid.SetColumn(swatchLabel, 1); entryRow.Children.Add(swatchLabel);
        Grid.SetRow(entryRow, 1); root.Children.Add(entryRow);

        var caption = new TextBlock { Text = "Common colors", FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 18, 0, 7) };
        Grid.SetRow(caption, 2); root.Children.Add(caption);
        var palette = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (name, rgb) in new (string, string)[] {
            ("Black", "#000000"), ("White", "#FFFFFF"), ("Slate", "#475569"),
            ("Blue", "#1D4ED8"), ("Navy", "#1E3A8A"), ("Teal", "#0F766E"),
            ("Green", "#15803D"), ("Amber", "#B45309"), ("Red", "#B91C1C"),
            ("Purple", "#7E22CE"), ("Gray", "#6B7280"), ("Brown", "#92400E") })
        {
            var color = RgbColor.ParseHex(rgb);
            var button = new Button { Width = 39, Height = 32, Margin = new Thickness(0, 0, 5, 5),
                Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B)),
                BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray };
            AutomationProperties.SetName(button, $"{name} color {rgb}");
            ToolTip.SetTip(button, $"{name} ({rgb})");
            button.Click += (_, _) => _hex.Text = rgb;
            palette.Children.Add(button);
        }
        Grid.SetRow(palette, 3); root.Children.Add(palette);
        _message.Margin = new Thickness(0, 4, 0, 4);
        Grid.SetRow(_message, 4); root.Children.Add(_message);

        var cancel = new Button { Content = "Cancel", MinWidth = 85, IsCancel = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9,
            HorizontalAlignment = HorizontalAlignment.Right };
        actions.Children.Add(_ok); actions.Children.Add(cancel);
        Grid.SetRow(actions, 5); root.Children.Add(actions);
        Content = root;
        _hex.TextChanged += (_, _) => ValidateLive();
        _ok.Click += (_, _) =>
        {
            if (RgbColor.TryParseHex(_hex.Text, out var selected)) Close((RgbColor?)selected);
        };
        cancel.Click += (_, _) => Close((RgbColor?)null);
        _hex.Text = current.ToHex();
        ValidateLive();
    }

    private void ValidateLive()
    {
        var valid = RgbColor.TryParseHex(_hex.Text, out var rgb);
        _ok.IsEnabled = valid;
        _message.Text = valid ? "" : "Enter # followed by exactly six hexadecimal digits.";
        _swatch.Background = new SolidColorBrush(valid
            ? Color.FromRgb(rgb.R, rgb.G, rgb.B) : Colors.Transparent);
    }
}
