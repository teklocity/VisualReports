using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using VisualReports.Preview.Avalonia;
using VisualReports.Samples;

// Headless, dependency-light qualification of the exact Dashboard stress fixtures.
// This intentionally does not substitute for native Windows Preview acceptance.
if (args.Length == 1 && args[0] == "--verify-large-preview")
{
    foreach (var sample in LargePreviewQualificationSamples.All)
    {
        var expected = sample.Id.EndsWith("5000", StringComparison.Ordinal) ? 5_000 : 1_000;
        string? tempPath;
        using (var store = new VisualReports.Engine.HybridPageStore())
        {
            var actual = sample.RunTo(store);
            if (actual != expected || store.PageCount != expected || !store.IsDiskBacked)
                throw new InvalidOperationException($"{sample.Id}: page count/disk-spill verification failed");
            tempPath = store.TemporaryFilePath;
            if (string.IsNullOrWhiteSpace(tempPath) || !File.Exists(tempPath))
                throw new InvalidOperationException($"{sample.Id}: missing spill file");
            foreach (var pageNumber in new[] { 1, expected / 2, expected, 2, expected - 1, 1 })
            {
                var texts = store.GetPage(pageNumber - 1).Operations
                    .OfType<VisualReports.Engine.DrawText>().Select(op => op.Text);
                if (!texts.Any(t => t.Contains($"PAGE-ID: LP-{expected}-{pageNumber:00000}", StringComparison.Ordinal)))
                    throw new InvalidOperationException($"{sample.Id}: page {pageNumber} did not replay exactly");
            }
            if (store.CachedPageCount > 32 ||
                store.RetainedPageBytes > VisualReports.Engine.HybridPageStore.DefaultMemoryBudgetBytes)
                throw new InvalidOperationException($"{sample.Id}: decoded page cache exceeded the limit");
            Console.WriteLine($"PASS {sample.Id}: {actual:N0} pages, disk-backed, {store.TemporaryFileBytes / 1048576d:N1} MiB, bounded cache");
        }
        if (File.Exists(tempPath))
            throw new InvalidOperationException($"{sample.Id}: temporary file survived disposal: {tempPath}");
        Console.WriteLine($"PASS {sample.Id}: temporary file cleaned");
    }
    return;
}

// Default: historical sample-dashboard behavior: choose and run reports interactively.
// Optional sample ID keeps the direct-preview command used by existing developer tutorials.
// Neither path creates a PDF unless the user explicitly selects Save PDF in Preview.
var requested = args.FirstOrDefault();
SampleCase? firstSample = null;
if (!string.IsNullOrWhiteSpace(requested) && requested is not "--dashboard")
{
    firstSample = SampleCatalog.All.Concat(PublicDataShowcase.All).FirstOrDefault(s => s.Id.Equals(requested, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unknown sample '{requested}'. Choices: " +
            string.Join(", ", SampleCatalog.All.Concat(PublicDataShowcase.All).Select(s => s.Id)));
}
AppBuilder.Configure(() => new PreviewDemoApp(firstSample))
    .UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);

/// <summary>Sample launcher hosting the reusable preview window; no automatic PDF export.</summary>
public sealed class PreviewDemoApp(SampleCase? firstSample) : Application
{
    /// <inheritdoc />
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        AppearancePreferences.Apply(this, AppearancePreferences.Load());
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = firstSample is null
                ? new SampleDashboardWindow()
                : new ReportPreviewWindow(firstSample.Run(), firstSample.Title);
            var actualDataSmoke = Environment.GetEnvironmentVariable("VR_PUBLIC_DATA_ACTUAL_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(actualDataSmoke) && desktop.MainWindow is SampleDashboardWindow actualDashboard)
                actualDashboard.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(actualDataSmoke, await actualDashboard.RunActualPublicDataSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(actualDataSmoke, "FAIL: " + ex); }
                    finally { desktop.Shutdown(); }
                }, Avalonia.Threading.DispatcherPriority.Background);
            var publicDataSmoke = Environment.GetEnvironmentVariable("VR_PUBLIC_DATA_UNAVAILABLE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(publicDataSmoke) && desktop.MainWindow is SampleDashboardWindow publicDashboard)
                publicDashboard.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(publicDataSmoke, await publicDashboard.RunPublicDataUnavailableSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(publicDataSmoke, "FAIL: " + ex); }
                    finally { desktop.Shutdown(); }
                }, Avalonia.Threading.DispatcherPriority.Background);
            var largeSmokePath = Environment.GetEnvironmentVariable("VR_SAMPLE_DASHBOARD_LARGE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(largeSmokePath) && desktop.MainWindow is SampleDashboardWindow largeDashboard)
                largeDashboard.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(largeSmokePath, await largeDashboard.RunLargePreviewUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(largeSmokePath, "FAIL: " + ex); }
                    finally { desktop.Shutdown(); }
                }, Avalonia.Threading.DispatcherPriority.Background);
            var appearanceSmoke = Environment.GetEnvironmentVariable("VR_SAMPLE_DASHBOARD_APPEARANCE_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(appearanceSmoke) && desktop.MainWindow is SampleDashboardWindow appearanceDashboard)
                appearanceDashboard.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(appearanceSmoke, await appearanceDashboard.RunAppearanceUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(appearanceSmoke, "FAIL: " + ex); }
                    finally { desktop.Shutdown(); }
                }, Avalonia.Threading.DispatcherPriority.Background);
            var smokePath = Environment.GetEnvironmentVariable("VR_SAMPLE_DASHBOARD_SMOKE_OUTPUT");
            if (!string.IsNullOrWhiteSpace(smokePath) && desktop.MainWindow is SampleDashboardWindow dashboard)
                dashboard.Opened += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(async () =>
                {
                    try { File.WriteAllText(smokePath, await dashboard.RunDashboardUiSmokeAsync()); }
                    catch (Exception ex) { File.WriteAllText(smokePath, "FAIL: " + ex); }
                    finally { desktop.Shutdown(); }
                }, Avalonia.Threading.DispatcherPriority.Background);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
