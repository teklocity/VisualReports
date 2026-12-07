using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Preview.Avalonia;

// Independent consumer: this executable has only PackageReferences and does
// not start ReportPreviewWindow, Designer, Sample Dashboard or Archy.
AppBuilder.Configure(() => new NuGetPreviewDemoApp())
    .UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);

/// <summary>Independent compiled-package-only Avalonia host application.</summary>
public sealed class NuGetPreviewDemoApp : Application
{
    /// <inheritdoc/>
    public override void Initialize() => Styles.Add(new FluentTheme());
    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var host = new NuGetPreviewHostWindow();
            desktop.MainWindow = host;
            var smoke = Environment.GetEnvironmentVariable("VR_NUGET_AVALONIA_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(smoke))
                host.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    try { File.WriteAllText(smoke, host.RunSmoke()); }
                    catch (Exception ex) { File.WriteAllText(smoke, "FAIL " + ex); }
                    finally { desktop.Shutdown(); }
                }, DispatcherPriority.Background);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>Host window whose workspace contains the reusable NuGet preview control.</summary>
public sealed class NuGetPreviewHostWindow : Window
{
    private readonly ContentControl _panel = new();
    private ReportPreviewControl? _viewer;
    private int _counter;

    /// <summary>Initialize the independent host and its report workspace.</summary>
    public NuGetPreviewHostWindow()
    {
        Title = "Visual Reports - NuGet-only embedded Avalonia Preview";
        Width = 1080;
        Height = 800;
        MinWidth = 650;
        MinHeight = 450;
        var frame = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12,
            Margin = new Thickness(10) };
        header.Children.Add(new TextBlock { Text = "Independent Avalonia NuGet consumer",
            VerticalAlignment = VerticalAlignment.Center });
        var next = new Button { Content = "Next report" };
        next.Click += (_, _) => LoadReport(false);
        var viewOnly = new Button { Content = "View-only report" };
        viewOnly.Click += (_, _) => LoadReport(true);
        header.Children.Add(next);
        header.Children.Add(viewOnly);
        Grid.SetRow(header, 0); frame.Children.Add(header);
        Grid.SetRow(_panel, 1); frame.Children.Add(_panel);
        Content = frame;
        LoadReport(false);
        Closed += (_, _) => ReleaseViewer();
    }

    private static ComposedReport Compose(string name)
    {
        // Existing developer-directed SetValue()/PrintSection() contract.
        var definition = new ReportDefinition("Embedded SDK Proof", new PageSettings(612,792,48,48,48,48),
        [
            new SectionDefinition("Title", 50, [new TextField("Name", new FieldBounds(0,0,485,32), 17, Bold: true)]),
            new SectionDefinition("Detail", 32, [new TextField("Item", new FieldBounds(0,0,480,25), 11)])
        ]);
        var execution = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
        execution.SetValue("Title", "Name", name);
        execution.PrintSection("Title");
        for (var i = 0; i < 35; i++)
        {
            execution.SetValue("Detail", "Item", $"Item {i + 1} / package-only preview");
            execution.PrintSection("Detail");
        }
        return execution.Finish();
    }

    private void LoadReport(bool viewOnly)
    {
        var report = Compose("Package-only report " + (++_counter));
        var newViewer = new ReportPreviewControl(report, "NuGet SDK sample", viewOnly: viewOnly);
        var previous = _viewer;
        _viewer = newViewer;
        _panel.Content = newViewer;
        previous?.Dispose();
    }

    private void ReleaseViewer()
    {
        var previous = _viewer;
        _viewer = null;
        _panel.Content = null;
        previous?.Dispose();
    }

    /// <summary>Check the package-only embedded control in a live Avalonia UI tree.</summary>
    public string RunSmoke()
    {
        if (_viewer is null || _viewer.PageCount < 2)
            throw new InvalidOperationException("Expected a multi-page preview");
        var original = _viewer;
        original.ShowPage(0);
        original.ZoomMode = "125%";
        if (original.ZoomMode != "125%")
            throw new InvalidOperationException("Zoom selection failed");
        original.ZoomMode = "Fit page";
        original.ShowPage(original.PageCount - 1);
        if (original.DisplayedPageNumber != original.PageCount)
            throw new InvalidOperationException("Last page navigation failed");
        try { original.ShowPage(-1); throw new InvalidOperationException("Invalid page accepted"); }
        catch (ArgumentOutOfRangeException) { }
        _panel.Content = null;
        original.ShowPage(0); // detachment alone must not dispose owned resources
        _panel.Content = original;
        var oldWidth = Width; Width = 765; UpdateLayout();
        if (_panel.Bounds.Width <= 0) throw new InvalidOperationException("Panel resize failed");
        Width = oldWidth;
        LoadReport(false);
        try { original.ShowPage(0); throw new InvalidOperationException("Viewer not disposed"); }
        catch (ObjectDisposedException) { }
        LoadReport(true);
        if (_viewer is null || !_viewer.ViewOnly ||
            _viewer.GetVisualDescendants().OfType<Button>().Any(b =>
            Equals(b.Content, "Print…") || Equals(b.Content, "Save PDF…")))
            throw new InvalidOperationException("View-only output controls present");
        var report = Compose("NuGet PDF binary proof");
        var pdf = Path.Combine(Path.GetTempPath(), "VisualReports-NuGet-Avalonia-" + Guid.NewGuid().ToString("N") + ".pdf");
        try
        {
            using (var file = File.Create(pdf)) PdfWriter.Write(report, file);
            using var check = File.OpenRead(pdf);
            Span<byte> header = stackalloc byte[5];
            if (check.Read(header) != 5 || !header.SequenceEqual("%PDF-"u8))
                throw new InvalidDataException("NuGet PDF output malformed");
        }
        finally { File.Delete(pdf); }
        ReleaseViewer();
        return "PASS NuGet-only Avalonia embedded report, navigation, zoom, host resizing, detach/attach, replace, disposal, view-only, PDF; no source refs";
    }
}
