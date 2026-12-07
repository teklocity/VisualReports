using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using VisualReports.Preview.Avalonia;
using VisualReports.Engine;
using VisualReports.Samples;

/// <summary>
/// Interactive sample launcher. The selected report is composed on demand and
/// displayed in the reusable Print Preview; no PDF is written merely by running it.
/// This remains a *sample application*, separate from the report Designer.
/// </summary>
public sealed class SampleDashboardWindow : Window
{
    private readonly TextBlock _status = new()
    {
        Text = "Select a sample and choose Run report.",
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };
    private readonly Grid _cards = new() { ColumnDefinitions = new ColumnDefinitions("*,*") };
    private static readonly IReadOnlyList<SampleCase> DashboardCards =
        PublicDataShowcase.All.Concat(SampleCatalog.All).Concat(LargePreviewQualificationSamples.All).ToArray();
    private readonly Dictionary<string, Button> _launchButtons = new(StringComparer.OrdinalIgnoreCase);
    private ComboBox? _orderPicker;
    private int? _selectedOrderId;
    private bool _busy;
    private int _columns = 2;

    /// <summary>Open the interactive sample report selection dashboard.</summary>
    public SampleDashboardWindow()
    {
        Title = "Visual Reports Sample Dashboard";
        AutomationProperties.SetName(_status, "Sample Dashboard status");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        Width = 1090;
        Height = 750;
        MinWidth = 540;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush.Parse("#F4F6FA");

        var heading = new TextBlock
        {
            Text = "Sample Reports",
            FontSize = 30,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse("#12213A")
        };
        var subheading = new TextBlock
        {
            Text = "Choose a report to run it with application-supplied data. Each report opens in Print Preview.",
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush.Parse("#48546B")
        };
        var database = NorthwindRepository.Current;
        var dataStatus = new TextBlock
        {
            Text = database.IsFullSnapshot
                ? $"Northwind: complete classic dataset — {database.Data.Customers.Count} customers, {database.Data.Orders.Count} orders, {database.Data.Products.Count} products"
                : $"Northwind: bundled offline sample ({database.Data.Customers.Count} customers, {database.Data.Orders.Count} orders). Download the full snapshot with windows/Get-Northwind.ps1.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Foreground = Brush.Parse("#284663")
        };
        var note = new Border
        {
            Background = Brush.Parse("#E4F0FD"),
            BorderBrush = Brush.Parse("#B8D7F5"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            Child = new TextBlock
            {
                Text = "Running a sample does not create a PDF file. Print directly from Preview, or choose Save PDF when needed.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brush.Parse("#183B61")
            }
        };

        var masthead = new StackPanel { Spacing = 8, Margin = new Thickness(28, 24, 28, 18) };
        var preferences = new Button { Content = "Preferences…", HorizontalAlignment = HorizontalAlignment.Right };
        AutomationProperties.SetName(preferences, "Appearance preferences");
        preferences.Click += async (_, _) => await AppearancePreferencesDialog.ShowAsync(this);
        masthead.Children.Add(preferences);
        masthead.Children.Add(heading);
        masthead.Children.Add(subheading);
        masthead.Children.Add(dataStatus);
        masthead.Children.Add(note);

        var scroll = new ScrollViewer
        {
            Content = _cards,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Margin = new Thickness(24, 0, 24, 0)
        };

        var footer = new Border
        {
            Background = Brushes.White,
            BorderBrush = Brush.Parse("#DEE3EB"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(28, 13),
            Child = _status
        };
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        layout.Children.Add(masthead);
        Grid.SetRow(scroll, 1); layout.Children.Add(scroll);
        Grid.SetRow(footer, 2); layout.Children.Add(footer);
        Content = layout;
        ActualThemeVariantChanged += (_, _) => RefreshAppearanceChrome();

        RebuildCards();
        RefreshAppearanceChrome();
        Opened += (_, _) => RefreshAppearanceChrome();
        SizeChanged += (_, _) =>
        {
            var desiredColumns = Bounds.Width < 790 ? 1 : 2;
            if (_columns == desiredColumns) return;
            _columns = desiredColumns;
            RebuildCards();
        };
    }

    private void RebuildCards()
    {
        _cards.Children.Clear();
        _cards.RowDefinitions.Clear();
        _cards.ColumnDefinitions = new ColumnDefinitions(_columns == 1 ? "*" : "*,*");
        _launchButtons.Clear();
        for (int i = 0; i < DashboardCards.Count; i++)
        {
            var sample = DashboardCards[i];
            if (i % _columns == 0) _cards.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var card = CreateCard(sample);
            Grid.SetRow(card, i / _columns);
            Grid.SetColumn(card, i % _columns);
            _cards.Children.Add(card);
        }
        RefreshAppearanceChrome();
    }

    private void RefreshAppearanceChrome()
    {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        Background = Brush.Parse(dark ? "#171D26" : "#F4F6FA");
        _status.Foreground = Brush.Parse(dark ? "#E3EAF4" : "#12213A");
        if (Content is Control root) ThemeChrome.Apply(root, dark);
    }

    private Border CreateCard(SampleCase sample)
    {
        var title = new TextBlock
        {
            Text = sample.Title,
            FontSize = 19,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush.Parse("#12213A")
        };
        var detail = new TextBlock
        {
            Text = sample.Description,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush.Parse("#49566D"),
            MinHeight = 47
        };
        var run = new Button
        {
            Content = "Run report  →",
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(18, 9),
            Background = Brush.Parse("#195CA8"),
            Foreground = Brushes.White,
            IsEnabled = !_busy
        };
        AutomationProperties.SetName(run, $"Run {sample.Title} report");
        ToolTip.SetTip(run, "Compose this report and open interactive Print Preview; no PDF is saved.");
        run.Click += async (_, _) => await RunSampleAsync(sample);
        _launchButtons.Add(sample.Id, run);
        var contents = new StackPanel { Spacing = 14 };
        contents.Children.Add(title);
        contents.Children.Add(detail);
        if (sample.Id == "northwind-invoice")
        {
            var choices = NorthwindRepository.Current.InvoiceOrders()
                .Select(o => new OrderChoice(o.OrderID, $"#{o.OrderID} — {o.ShipName} ({o.OrderDate})"))
                .ToArray();
            var label = new TextBlock { Text = "Order to invoice", FontWeight = FontWeight.SemiBold };
            var picker = new ComboBox
            {
                ItemsSource = choices,
                MaxDropDownHeight = 260,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                SelectedItem = choices.FirstOrDefault(o => o.Id == _selectedOrderId) ?? choices.First()
            };
            AutomationProperties.SetName(picker, "Select Northwind order");
            picker.SelectionChanged += (_, _) =>
                _selectedOrderId = (picker.SelectedItem as OrderChoice)?.Id;
            _orderPicker = picker;
            contents.Children.Add(label);
            contents.Children.Add(picker);
        }
        contents.Children.Add(run);
        return new Border
        {
            Margin = new Thickness(5),
            Padding = new Thickness(20),
            Background = Brushes.White,
            BorderBrush = Brush.Parse("#D4DCE8"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            MinHeight = 173,
            Child = contents
        };
    }

    private async Task RunSampleAsync(SampleCase sample)
    {
        if (_busy) return;
        _busy = true;
        UpdateButtons();
        _status.Text = $"Composing {sample.Title}…";
        try
        {
            // Use the same application-controlled SetValue/PrintSection sequence as
            // the original sample code. Never generate or persist PDF automatically.
            // Capture UI state before leaving the UI thread.
            var orderId = sample.Id == "northwind-invoice"
                ? (_orderPicker?.SelectedItem as OrderChoice)?.Id : null;
            // Small reports retain pages in memory. Larger reports spill the completed
            // output-neutral pages into indexed temporary storage; the Preview owns
            // and releases the store on close, with no PDF auto-export.
            var pageStore = new HybridPageStore();
            HybridPageStore? pendingOwnership = pageStore;
            int pageCount;
            try
            {
                pageCount = await Task.Run(() => sample.RunTo(pageStore,
                    parameters: new SampleRunParameters(orderId)));
                var preview = new ReportPreviewWindow(pageStore.AsComposedReport(), sample.Title,
                    ownedPageStore: pageStore, usesInstalledFonts: pageStore.UsesInstalledFonts)
                {
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                // Provide direct, observable evidence that a large report used the
                // indexed temporary store, and that Preview eventually releases it.
                var isQualification = sample.Id.StartsWith("qa-preview-", StringComparison.Ordinal);
                var diskBacked = pageStore.IsDiskBacked;
                var cached = pageStore.CachedPageCount;
                var tempBytes = pageStore.TemporaryFileBytes;
                var tempPath = pageStore.TemporaryFilePath;
                if (isQualification)
                {
                    if (pageCount != (sample.Id.EndsWith("5000", StringComparison.Ordinal) ? 5000 : 1000)
                        || !diskBacked || tempPath is null)
                        throw new InvalidOperationException("Large Preview qualification did not produce the expected page count and disk-backed store.");
                    // Closing while Windows is spooling cancels the pending job, but
                    // the disk file cannot be released until that worker exits.
                    // Report the eventual cleanup, not a permanent false FAIL.
                    preview.OwnedPageStoreReleased += (_, _) =>
                    {
                        _status.Text = $"CLOSED {pageCount:N0}-page qualification: temporary page file " +
                            (File.Exists(tempPath) ? "still present after release — inspect Windows print queue" : "removed — PASS") + ".";
                    };
                    preview.Closed += (_, _) =>
                    {
                        if (File.Exists(tempPath))
                            _status.Text = $"CLOSED {pageCount:N0}-page qualification: " +
                                "print cancellation / Windows spooler still active; temporary page cleanup pending.";
                        else
                            _status.Text = $"CLOSED {pageCount:N0}-page qualification: temporary page file removed — PASS.";
                    };
                }
                preview.Show(this);
                pendingOwnership = null; // ownership transferred to Preview on successful Show
                _status.Text = isQualification
                    ? $"PREVIEW OPEN: {pageCount:N0} pages | disk-backed: {diskBacked} | " +
                      $"decoded page cache: {cached} | temporary storage: {tempBytes / 1048576d:N1} MiB. " +
                      "Jump between distant pages; close Preview to check cleanup."
                    : $"Opened {sample.Title} ({pageCount} page(s)). Print and Save PDF are available in Preview.";
            }
            finally { pendingOwnership?.Dispose(); }
        }
        catch (Exception ex)
        {
            _status.Text = $"Could not open {sample.Title}: {ex.Message}";
        }
        finally
        {
            _busy = false;
            UpdateButtons();
        }
    }

    /// <summary>Verify theme preference UI, Dashboard and owned report Preview on a real Avalonia host.</summary>
    public async Task<string> RunAppearanceUiSmokeAsync()
    {
        var app = Application.Current ?? throw new InvalidOperationException("Missing Avalonia Application.");
        var original = AppearancePreferences.Load();
        var showing = AppearancePreferencesDialog.ShowAsync(this);
        var lifetime = app.ApplicationLifetime as
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
        Window? dialog = null;
        for (int attempt = 0; attempt < 80 && dialog is null; attempt++)
        {
            await Task.Delay(20);
            dialog = lifetime?.Windows.FirstOrDefault(w => w.Title == "Preferences — Appearance" && w.IsVisible);
        }
        if (dialog is null) throw new InvalidOperationException("Dashboard Preferences did not open.");
        var picker = dialog.GetVisualDescendants().OfType<ComboBox>().FirstOrDefault()
            ?? throw new InvalidOperationException("Dashboard Preferences missing appearance choice.");
        picker.SelectedIndex = (int)AppearanceMode.Dark;
        await Task.Delay(75);
        if (ActualThemeVariant != ThemeVariant.Dark)
            throw new InvalidOperationException("Dashboard live dark preview failed.");
        var apply = dialog.GetVisualDescendants().OfType<Button>()
            .Single(b => AutomationProperties.GetName(b) == "Apply appearance preferences");
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!await showing || AppearancePreferences.Load() != AppearanceMode.Dark)
            throw new InvalidOperationException("Dashboard failed to persist appearance.");
        await RunSampleAsync(SampleCatalog.All.Single(s => s.Id == "chart-showcase"));
        var preview = OwnedWindows.OfType<ReportPreviewWindow>().SingleOrDefault()
            ?? throw new InvalidOperationException("Dashboard did not open sample Preview.");
        try
        {
            if (preview.ActualThemeVariant != ThemeVariant.Dark)
                throw new InvalidOperationException("Report Preview did not inherit the app's dark theme.");
        }
        finally { preview.Close(); }
        if (!AppearancePreferences.TrySave(original, out var error))
            throw new InvalidOperationException("Appearance cleanup failed: " + error);
        AppearancePreferences.Apply(app, original);
        return "PASS: Dashboard Preferences persists Dark, chart Preview inherits Dark, System/previous preference restored";
    }

    /// <summary>Internal cross-platform GUI acceptance check: cards, live Preview and no automatic PDF.</summary>
    public async Task<string> RunDashboardUiSmokeAsync()
    {
        if (AutomationProperties.GetName(_status) != "Sample Dashboard status" ||
            AutomationProperties.GetLiveSetting(_status) != AutomationLiveSetting.Polite)
            throw new InvalidOperationException("Dashboard status accessibility metadata was lost.");
        if (_cards.Children.Count != DashboardCards.Count)
            throw new InvalidOperationException("Dashboard did not render every executable sample.");
        if (_launchButtons.Count != DashboardCards.Count)
            throw new InvalidOperationException("Dashboard is missing report launch actions.");
        var before = Directory.GetFiles(Directory.GetCurrentDirectory(), "*.pdf").Length;
        foreach (var id in new[] { "northwind-invoice", "overview", "picture", "charts", "chart-showcase", "chart-multi-series" })
        {
            var sample = SampleCatalog.All.Single(s => s.Id == id);
            await RunSampleAsync(sample);
            var preview = OwnedWindows.OfType<ReportPreviewWindow>().SingleOrDefault();
            if (preview is null)
                throw new InvalidOperationException($"Selecting {id} failed to open interactive Preview.");
            preview.Close();
        }
        if (Directory.GetFiles(Directory.GetCurrentDirectory(), "*.pdf").Length != before)
            throw new InvalidOperationException("Dashboard launched a report by automatically writing a PDF.");
        return $"PASS: {DashboardCards.Count} dashboard cards; invoice/overview/employee illustrations/all chart showcases launch Preview; zero implicit PDF exports";
    }

    /// <summary>Exercise the two actual November 30 snapshot reports through the Dashboard's page-store launch path.</summary>
    public async Task<string> RunActualPublicDataSmokeAsync()
    {
        var before = Directory.GetFiles(Directory.GetCurrentDirectory(), "*.pdf").Length;
        foreach (var sample in PublicDataShowcase.All)
        {
            if (!_launchButtons.ContainsKey(sample.Id)) throw new InvalidOperationException("Missing public-data card.");
            await RunSampleAsync(sample);
            var preview = OwnedWindows.OfType<ReportPreviewWindow>().SingleOrDefault()
                ?? throw new InvalidOperationException(_status.Text);
            try
            {
                var expected = sample.Id == "public-microsoft" ? 6 : 4;
                if (preview.PageCount != expected) throw new InvalidOperationException("Unexpected actual snapshot page count.");
                preview.ShowPage(expected - 1);
                if (preview.DisplayedPageNumber != expected) throw new InvalidOperationException("Last page navigation failed.");
                preview.ShowPage(0);
                if (preview.DisplayedPageNumber != 1) throw new InvalidOperationException("First page navigation failed.");
            }
            finally { preview.Close(); }
        }
        if (Directory.GetFiles(Directory.GetCurrentDirectory(), "*.pdf").Length != before)
            throw new InvalidOperationException("Dashboard unexpectedly wrote a PDF.");
        return "PASS: actual November 30 Microsoft (6 pages) and economy (4 pages) launch from Dashboard, first/last navigation, close, zero implicit PDF exports";
    }

    /// <summary>Verify missing public-data snapshots do not open a report or disrupt historic cards.</summary>
    public async Task<string> RunPublicDataUnavailableSmokeAsync()
    {
        var previous = Environment.GetEnvironmentVariable("VISUALREPORTS_PUBLIC_DATA");
        var missing = Path.Combine(Path.GetTempPath(), "vr-missing-public-data-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("VISUALREPORTS_PUBLIC_DATA", missing);
        try
        {
            var before = Directory.GetFiles(Directory.GetCurrentDirectory(), "*.pdf").Length;
            foreach (var sample in PublicDataShowcase.All)
            {
                if (!_launchButtons.ContainsKey(sample.Id)) throw new InvalidOperationException("Missing public-data card.");
                await RunSampleAsync(sample);
                if (OwnedWindows.OfType<ReportPreviewWindow>().Any() || !_status.Text!.Contains("Public data unavailable", StringComparison.Ordinal))
                    throw new InvalidOperationException("Missing snapshot did not fail closed with useful status.");
            }
            if (Directory.GetFiles(Directory.GetCurrentDirectory(), "*.pdf").Length != before) throw new InvalidOperationException("Missing source created output.");
            return await RunDashboardUiSmokeAsync() + "; PASS: both new cards fail closed without snapshots; legacy cards remain usable";
        }
        finally { Environment.SetEnvironmentVariable("VISUALREPORTS_PUBLIC_DATA", previous); }
    }

    /// <summary>Exercise actual large Preview windows and random indexed navigation in GUI smoke mode.</summary>
    public async Task<string> RunLargePreviewUiSmokeAsync()
    {
        foreach (var id in new[] { "qa-preview-1000", "qa-preview-5000" })
        {
            var sample = LargePreviewQualificationSamples.All.Single(s => s.Id == id);
            await RunSampleAsync(sample);
            var preview = OwnedWindows.OfType<ReportPreviewWindow>().SingleOrDefault();
            var expected = id.EndsWith("5000", StringComparison.Ordinal) ? 5000 : 1000;
            if (preview is null || preview.PageCount != expected)
                throw new InvalidOperationException($"{id}: Preview did not open all {expected} pages.");
            preview.ShowPage(expected / 2 - 1);
            if (preview.DisplayedPageNumber != expected / 2)
                throw new InvalidOperationException($"{id}: middle-page navigation failed.");
            preview.ShowPage(expected - 1);
            if (preview.DisplayedPageNumber != expected)
                throw new InvalidOperationException($"{id}: last-page navigation failed.");
            preview.ShowPage(0);
            preview.Close();
            if (_status.Text?.Contains("removed", StringComparison.Ordinal) != true)
                throw new InvalidOperationException($"{id}: storage cleanup not confirmed after Preview close.");
        }
        return "PASS: 1,000 and 5,000 page Preview windows; first, middle, last indexed navigation; spill files removed";
    }

    private sealed record OrderChoice(int Id, string Label)
    {
        public override string ToString() => Label;
    }

    private void UpdateButtons()
    {
        foreach (var button in _launchButtons.Values) button.IsEnabled = !_busy;
    }
}
