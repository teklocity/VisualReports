using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using VisualReports.Printing.Windows;

namespace VisualReports.Preview.Avalonia;

/// <summary>Printer and page selection owned by the Avalonia Preview window.
/// It deliberately avoids nesting the blocking Win32 PrintDlgW inside Avalonia's modal loop.</summary>
internal sealed record PrintSetupSelection(InstalledPrinter Printer, PrintPagePlan Pages, int Copies,
    WindowsPrinterPreferences? Preferences);

internal sealed class PrintSetupWindow : Window
{
    private readonly ComboBox _printer = new() { MinWidth = 340 };
    private readonly RadioButton _all = new() { Content = "All pages", GroupName = "PrintScope", IsChecked = true };
    private readonly RadioButton _current = new() { GroupName = "PrintScope" };
    private readonly RadioButton _range = new() { Content = "Page range", GroupName = "PrintScope" };
    private readonly TextBox _from = new() { Width = 65 };
    private readonly TextBox _to = new() { Width = 65 };
    private readonly TextBox _copies = new() { Text = "1", Width = 65 };
    private readonly TextBlock _validation = new() { Foreground = Brushes.Firebrick, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _preferencesSummary = new() { FontSize = 11, Foreground = Brushes.DimGray,
        TextWrapping = TextWrapping.Wrap };
    private readonly Button _properties = new() { Content = "Printer properties…", MinWidth = 150 };
    private readonly Button _submit = new() { Content = "Print", MinWidth = 90 };
    private readonly Button _cancel = new() { Content = "Cancel", MinWidth = 90, IsCancel = true };
    private WindowsPrinterPreferences? _preferences;
    private bool _propertiesBusy;
    private readonly int _totalPages;
    private readonly int _currentPage;

    public PrintSetupWindow(IReadOnlyList<InstalledPrinter> printers, InstalledPrinter? selected,
        int totalPages, int currentPage, bool currentOnly)
    {
        ArgumentNullException.ThrowIfNull(printers);
        if (printers.Count == 0) throw new ArgumentException("No installed Windows printer is available.", nameof(printers));
        _ = PrintPagePlan.Create(totalPages, false, 1, totalPages);
        if (currentPage < 1 || currentPage > totalPages) throw new ArgumentOutOfRangeException(nameof(currentPage));
        _totalPages = totalPages;
        _currentPage = currentPage;
        Title = "Visual Reports — Print";
        Width = 500;
        Height = 530;
        MinWidth = 450;
        MinHeight = 485;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        CanResize = false;
        Background = Brushes.White;

        AutomationProperties.SetName(_printer, "Installed printer");
        AutomationProperties.SetHelpText(_printer, "Use arrow keys to choose the exact Windows printer queue before printing.");
        AutomationProperties.SetName(_all, "Print all pages");
        AutomationProperties.SetName(_current, $"Print current page {currentPage}");
        AutomationProperties.SetName(_range, "Print a page range");
        AutomationProperties.SetHelpText(_range, "Choose page range to enable the From and To page number boxes.");
        AutomationProperties.SetName(_from, "First page to print");
        AutomationProperties.SetName(_to, "Last page to print");
        AutomationProperties.SetName(_copies, "Number of copies, one through ninety-nine");
        AutomationProperties.SetName(_validation, "Print settings validation error");
        AutomationProperties.SetLiveSetting(_validation, AutomationLiveSetting.Assertive);
        AutomationProperties.SetName(_preferencesSummary, "Printer settings summary");
        AutomationProperties.SetName(_properties, "Configure selected printer properties for this job");
        AutomationProperties.SetName(_submit, "Print report using selected installed printer");
        AutomationProperties.SetName(_cancel, "Cancel printing and return to report preview");
        AutomationProperties.SetHelpText(_copies, "Enter a whole number between 1 and 99.");
        AutomationProperties.SetLiveSetting(_preferencesSummary, AutomationLiveSetting.Polite);
        _validation.IsVisible = false;
        _printer.ItemsSource = printers;
        _printer.SelectedItem = printers.FirstOrDefault(x =>
            string.Equals(x.Name, selected?.Name, StringComparison.OrdinalIgnoreCase)) ?? printers[0];
        _printer.SelectionChanged += (_, _) =>
        {
            _preferences = null; // driver DEVMODE is specific to an installed queue
            _preferencesSummary.Text = "Uses Windows printer defaults unless Properties is changed for this job.";
        };
        _preferencesSummary.Text = "Uses Windows printer defaults unless Properties is changed for this job.";
        _current.Content = $"Current page ({currentPage})";
        _current.IsChecked = currentOnly;
        _all.IsChecked = !currentOnly;
        _from.Text = currentPage.ToString(CultureInfo.InvariantCulture);
        _to.Text = Math.Min(totalPages, currentPage + 1).ToString(CultureInfo.InvariantCulture);
        _from.IsEnabled = _to.IsEnabled = false;
        _all.IsCheckedChanged += (_, _) => UpdateRange();
        _current.IsCheckedChanged += (_, _) => UpdateRange();
        _range.IsCheckedChanged += (_, _) => UpdateRange();

        var body = new StackPanel { Spacing = 9, Margin = new Thickness(22, 18) };
        body.Children.Add(new TextBlock { Text = "Print report", FontSize = 21,
            FontWeight = FontWeight.SemiBold, Foreground = Brush.Parse("#172B45") });
        body.Children.Add(new TextBlock { Text = "Installed printer", FontWeight = FontWeight.SemiBold });
        body.Children.Add(_printer);
        _properties.Click += async (_, _) => await OpenPrinterPropertiesAsync();
        body.Children.Add(_properties);
        body.Children.Add(_preferencesSummary);
        body.Children.Add(new TextBlock { Text = $"Pages ({totalPages} total)", FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 6, 0, 0) });
        body.Children.Add(_all);
        body.Children.Add(_current);
        var rangeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9,
            VerticalAlignment = VerticalAlignment.Center };
        rangeRow.Children.Add(_range);
        rangeRow.Children.Add(new TextBlock { Text = "From", VerticalAlignment = VerticalAlignment.Center });
        rangeRow.Children.Add(_from);
        rangeRow.Children.Add(new TextBlock { Text = "To", VerticalAlignment = VerticalAlignment.Center });
        rangeRow.Children.Add(_to);
        body.Children.Add(rangeRow);
        var copyRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center };
        copyRow.Children.Add(new TextBlock { Text = "Copies (1–99)", FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center });
        copyRow.Children.Add(_copies);
        body.Children.Add(copyRow);
        body.Children.Add(new TextBlock
        {
            Text = "Printer properties edits paper, orientation, duplex and other supported driver options " +
                   "for THIS JOB only. Paper/orientation must match the report layout.",
            FontSize = 11, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(_validation);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Right };
        _cancel.Click += (_, _) => Close(null);
        _submit.Click += (_, _) => Confirm();
        buttons.Children.Add(_cancel);
        buttons.Children.Add(_submit);
        body.Children.Add(buttons);
        Content = new ScrollViewer { Content = body };
        ActualThemeVariantChanged += (_, _) => RefreshAppearanceChrome();
        // A predictable first keyboard target helps Tab/Shift+Tab and Narrator
        // users inspect the destination before any job can be submitted.
        Opened += (_, _) => _printer.Focus();
        RefreshAppearanceChrome();
    }

    private void RefreshAppearanceChrome()
    {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        Background = Brush.Parse(dark ? "#171D26" : "#FFFFFF");
        if (Content is Control root) ThemeChrome.Apply(root, dark);
    }

    private void UpdateRange() => _from.IsEnabled = _to.IsEnabled = _range.IsChecked == true;

    private async Task OpenPrinterPropertiesAsync()
    {
        if (_propertiesBusy || _printer.SelectedItem is not InstalledPrinter printer) return;
        _propertiesBusy = true;
        _properties.IsEnabled = false;
        _printer.IsEnabled = false;
        _submit.IsEnabled = false;
        _cancel.IsEnabled = false;
        _validation.Text = string.Empty;
        _validation.IsVisible = false;
        _preferencesSummary.Text = $"Opening {printer.Name} driver preferences…";
        try
        {
            // Obtain the HWND of this already-shown Avalonia-owned dialog so the
            // native printer-driver dialog appears above Print Settings. Winspool
            // and driver UI are invoked on a dedicated STA, not Avalonia's thread.
            var owner = TryGetPlatformHandle()?.Handle ?? 0;
            var chosen = await WindowsPrinterPreferencesService.ShowPreferencesAsync(
                printer.Name, _preferences, owner);
            if (chosen is not null) _preferences = chosen;
            _preferencesSummary.Text = _preferences is null
                ? "Uses Windows printer defaults unless Properties is changed for this job."
                : $"Per-job driver settings: {_preferences.Summary}";
        }
        catch (Exception ex)
        {
            _preferencesSummary.Text = _preferences is null
                ? "Windows printer defaults (no job override selected)."
                : $"Previous per-job driver settings retained: {_preferences.Summary}";
            _validation.Text = $"Could not open printer properties: {ex.Message}";
            _validation.IsVisible = true;
        }
        finally
        {
            _propertiesBusy = false;
            _properties.IsEnabled = _printer.IsEnabled = _submit.IsEnabled = _cancel.IsEnabled = true;
        }
    }

    private void Confirm()
    {
        _validation.Text = string.Empty;
        _validation.IsVisible = false;
        try
        {
            if (_printer.SelectedItem is not InstalledPrinter printer)
                throw new ArgumentException("Select an installed printer.");
            if (!int.TryParse(_copies.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var copies))
                throw new ArgumentException("Copies must be a whole number from 1 to 99.");
            WindowsPrinterService.ValidateCopies(copies);
            PrintPagePlan pages;
            if (_range.IsChecked == true)
            {
                if (!int.TryParse(_from.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var first) ||
                    !int.TryParse(_to.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var last))
                    throw new ArgumentException("Enter valid page numbers for the selected range.");
                pages = PrintPagePlan.Create(_totalPages, true, first, last);
            }
            else if (_current.IsChecked == true)
                pages = PrintPagePlan.Create(_totalPages, true, _currentPage, _currentPage);
            else
                pages = PrintPagePlan.Create(_totalPages, false, 1, _totalPages);
            if (_propertiesBusy) return;
            // Stop unsafe Microsoft Print to PDF spool jobs BEFORE closing the
            // dialog or asking Windows for an output filename.
            WindowsPrinterService.ValidatePrintDestinationWorkload(printer.Name, pages, copies);
            Close(new PrintSetupSelection(printer, pages, copies, _preferences));
        }
        catch (Exception e)
        {
            _validation.Text = e.Message;
            _validation.IsVisible = true;
            // Keep the dialog open, the submitted job absent, and keyboard
            // focus on the field the operator can correct. The native print
            // plan/destination validation above remains the sole authority.
            if (e.Message.Contains("cop", StringComparison.OrdinalIgnoreCase)) _copies.Focus();
            else if (_range.IsChecked == true) _from.Focus();
            else _printer.Focus();
        }
    }
}
