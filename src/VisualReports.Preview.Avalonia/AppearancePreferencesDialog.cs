using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace VisualReports.Preview.Avalonia;

/// <summary>Reusable, accessible appearance preferences dialog for Designer and Sample Dashboard.</summary>
public static class AppearancePreferencesDialog
{
    /// <summary>Show live theme preview, saving on Apply or reverting on Cancel/close.</summary>
    /// <returns>True if saved. The optional workspace reset is performed only after a successful save.</returns>
    public static async Task<bool> ShowAsync(Window owner, Action? resetWorkspace = null)
    {
        if (Application.Current is not { } app) return false;
        var original = AppearancePreferences.Load();
        var window = new Window
        {
            Title = "Preferences — Appearance", Width = 485, MinWidth = 400,
            SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false
        };
        var label = new TextBlock { Text = "Application appearance", FontWeight = global::Avalonia.Media.FontWeight.SemiBold };
        var choice = new ComboBox
        {
            ItemsSource = new[] { "Follow Windows (recommended)", "Light", "Dark" },
            SelectedIndex = (int)original, HorizontalAlignment = HorizontalAlignment.Stretch,
            MinHeight = 32
        };
        AutomationProperties.SetName(choice, "Application appearance");
        AutomationProperties.SetHelpText(choice, "Follow Windows uses the system light or dark appearance; report pages and print colors do not change.");
        var note = new TextBlock
        {
            Text = "Changes preview immediately. Follow Windows and Light will look the same " +
                   "when Windows is using Light mode. Report pages, charts, PDFs and printing " +
                   "keep their defined colors.",
            TextWrapping = global::Avalonia.Media.TextWrapping.Wrap
        };
        var resetLayout = new CheckBox
        {
            Content = "Reset Designer panel widths (on Apply)",
            IsVisible = resetWorkspace is not null
        };
        AutomationProperties.SetName(resetLayout, "Reset Designer panel widths to defaults");
        var restore = new Button { Content = "Restore defaults", MinWidth = 125 };
        var apply = new Button { Content = "Apply", MinWidth = 87, IsDefault = true };
        var cancel = new Button { Content = "Cancel", MinWidth = 87, IsCancel = true };
        AutomationProperties.SetName(restore, "Restore appearance defaults");
        AutomationProperties.SetName(apply, "Apply appearance preferences");
        AutomationProperties.SetName(cancel, "Cancel appearance preferences");
        var error = new TextBlock { TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
            Foreground = global::Avalonia.Media.Brushes.IndianRed, IsVisible = false };
        AutomationProperties.SetName(error, "Appearance preferences save error");
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Assertive);
        var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), ColumnSpacing = 9 };
        buttons.Children.Add(restore);
        Grid.SetColumn(restore, 0); restore.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumn(cancel, 2); buttons.Children.Add(cancel);
        Grid.SetColumn(apply, 3); buttons.Children.Add(apply);
        var body = new StackPanel { Spacing = 14, Margin = new Thickness(22) };
        body.Children.Add(label);
        body.Children.Add(choice);
        body.Children.Add(note);
        body.Children.Add(resetLayout);
        body.Children.Add(error);
        body.Children.Add(buttons);
        window.Content = body;
        window.Opened += (_, _) => choice.Focus();
        bool saved = false;
        choice.SelectionChanged += (_, _) =>
        {
            if (choice.SelectedIndex is >= 0 and <= 2)
                AppearancePreferences.Apply(app, (AppearanceMode)choice.SelectedIndex);
        };
        restore.Click += (_, _) => { choice.SelectedIndex = 0; resetLayout.IsChecked = resetWorkspace is not null; };
        cancel.Click += (_, _) => window.Close();
        apply.Click += (_, _) =>
        {
            if (choice.SelectedIndex is < 0 or > 2) return;
            if (!AppearancePreferences.TrySave((AppearanceMode)choice.SelectedIndex, out var reason))
            {
                error.Text = "Preferences could not be saved: " + reason;
                error.IsVisible = true;
                return;
            }
            saved = true;
            if (resetWorkspace is not null && resetLayout.IsChecked == true) resetWorkspace();
            window.Close();
        };
        window.Closed += (_, _) =>
        {
            if (!saved) AppearancePreferences.Apply(app, original);
        };
        await window.ShowDialog(owner);
        return saved;
    }
}
