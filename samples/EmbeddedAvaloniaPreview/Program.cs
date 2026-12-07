using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VisualReports.Preview.Avalonia;
using VisualReports.Samples;
using VisualReports.Engine;

// This is intentionally NOT Archy. It proves the open-source native Avalonia
// control can be embedded in an unrelated host window without PreviewWindow.
var firstPublic = args.Length == 2 && args[0] == "--public-data"
    ? PublicDataShowcase.All.Single(s => s.Id == args[1]) : null;
AppBuilder.Configure(() => new EmbeddedPreviewDemoApp(firstPublic))
    .UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);

/// <summary>Independent .NET 10/Avalonia host for the reusable preview control.</summary>
public sealed class EmbeddedPreviewDemoApp(SampleCase? firstPublic = null) : Application
{
    /// <inheritdoc/>
    public override void Initialize() => Styles.Add(new FluentTheme());

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var host = new EmbeddedPreviewHostWindow(firstPublic);
            desktop.MainWindow = host;
            var resultPath = Environment.GetEnvironmentVariable("VR_EMBEDDED_AVALONIA_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(resultPath))
                host.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    try
                    {
                        File.WriteAllText(resultPath, host.RunSmoke());
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(resultPath, "FAIL " + ex);
                    }
                    finally { desktop.Shutdown(); }
                }, DispatcherPriority.Background);
        }
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>Host-owned workspace panel demonstrating viewer replacement and disposal.</summary>
public sealed class EmbeddedPreviewHostWindow : Window
{
    private readonly ContentControl _workspace = new();
    private ReportPreviewControl? _active;
    private int _sampleIndex;

    /// <summary>Create the independent embedded host.</summary>
    public EmbeddedPreviewHostWindow(SampleCase? firstPublic = null)
    {
        Title = "Visual Reports — Native Avalonia Embedded Preview Example";
        Width = 1100;
        Height = 800;
        MinWidth = 680;
        MinHeight = 450;
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10,
            Margin = new Thickness(12, 8) };
        var next = new Button { Content = "Load next report" };
        next.Click += (_, _) => LoadNextReport();
        var restricted = new Button { Content = "Load view-only report" };
        restricted.Click += (_, _) => LoadNextReport(viewOnly: true);
        toolbar.Children.Add(new TextBlock { Text = "HOST APPLICATION  ·  report preview is embedded below",
            VerticalAlignment = VerticalAlignment.Center });
        toolbar.Children.Add(next);
        toolbar.Children.Add(restricted);
        Grid.SetRow(toolbar, 0);
        root.Children.Add(toolbar);
        Grid.SetRow(_workspace, 1);
        root.Children.Add(_workspace);
        Content = root;
        LoadNextReport(initial: firstPublic);
        Closed += (_, _) => ReleaseViewer();
    }

    private void LoadNextReport(bool viewOnly = false, SampleCase? initial = null)
    {
        var sample = initial ?? SampleCatalog.All[_sampleIndex++ % SampleCatalog.All.Count];
        // A real host checks its own permissions before choosing viewOnly.
        var replacement = new ReportPreviewControl(sample.Run(), sample.Title, viewOnly: viewOnly);
        // Host disposes the old viewer after removal. Temporary detachment alone
        // must never invalidate a page store still needed by the host.
        var previous = _active;
        _active = replacement;
        _workspace.Content = replacement;
        previous?.Dispose();
    }

    private void ReleaseViewer()
    {
        var previous = _active;
        _active = null;
        _workspace.Content = null;
        previous?.Dispose();
    }

    /// <summary>GUI smoke exercised in a genuine Avalonia TopLevel and visual tree.</summary>
    public string RunSmoke()
    {
        if (_active is null || _active.PageCount < 1 ||
            _workspace.Content is not ReportPreviewControl)
            throw new InvalidOperationException("No in-process embedded viewer was loaded.");
        var first = _active;
        first.ShowPage(0);
        first.ZoomMode = "125%";
        if (first.ZoomMode != "125%")
            throw new InvalidOperationException("Embedding host could not set the preview zoom.");
        first.ZoomMode = "Fit page";
        var count = first.PageCount;
        foreach (var badIndex in new[] { -1, count })
        {
            try
            {
                first.ShowPage(badIndex);
                throw new InvalidOperationException("Invalid page index was accepted.");
            }
            catch (ArgumentOutOfRangeException) { }
        }
        // Temporary host detachment must not accidentally dispose the page store.
        _workspace.Content = null;
        first.ShowPage(0);
        _workspace.Content = first;
        if (count > 1)
            first.ShowPage(count - 1);
        if (first.DisplayedPageNumber != (count > 1 ? count : 1))
            throw new InvalidOperationException("Page navigation failed within embedded view.");
        var before = Width;
        Width = 760;
        UpdateLayout();
        if (!(_workspace.Bounds.Width > 0))
            throw new InvalidOperationException("Embedded workspace failed to resize.");
        Width = before;
        LoadNextReport();
        if (_active is null || ReferenceEquals(first, _active))
            throw new InvalidOperationException("Embedded viewer replacement did not occur.");
        try { first.ShowPage(0); throw new InvalidOperationException("Disposed viewer still accepted navigation."); }
        catch (ObjectDisposedException) { }
        LoadNextReport(viewOnly: true);
        if (_active is null || !_active.ViewOnly || _active.GetVisualDescendants().OfType<Button>().Any(button =>
                Equals(button.Content, "Print…") || Equals(button.Content, "Save PDF…")))
            throw new InvalidOperationException("View-only preview exposed an output action.");
        ReleaseViewer();
        // Exactly-once ownership transfer for a report backed by the engine's page store.
        var store = new HybridPageStore(memoryBudgetBytes: 1);
        store.WritePage(new ComposedPage(612, 792, new DrawOperation[]
        {
            new DrawText("OWNED PAGE STORE", 32, 60, 16)
        }));
        var releases = 0;
        var owned = new ReportPreviewControl(store.AsComposedReport(), "Owned store", ownedPageStore: store);
        owned.OwnedPageStoreReleased += (_, _) => releases++;
        _workspace.Content = owned;
        owned.ShowPage(0);
        _workspace.Content = null;
        owned.Dispose();
        owned.Dispose();
        if (releases != 1)
            throw new InvalidOperationException("Owned page store was not released exactly once.");
        try { _ = store.PageCount; throw new InvalidOperationException("Disposed store still accepted access."); }
        catch (ObjectDisposedException) { }
        try
        {
            _ = new ReportPreviewControl(new ComposedReport(Array.Empty<ComposedPage>()), "Empty");
            throw new InvalidOperationException("Empty report was accepted.");
        }
        catch (ArgumentException) { }
        return "PASS embedded Avalonia UserControl (not PreviewWindow), navigation, resizing, report switching, view-only output protection, detach/attach, invalid/empty pages, exactly-once owned store disposal";
    }
}
