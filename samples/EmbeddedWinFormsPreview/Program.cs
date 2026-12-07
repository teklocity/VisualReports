using System.Drawing;
using System.Windows.Forms;
using VisualReports.Preview.WinForms;
using VisualReports.Engine;
using VisualReports.Samples;

namespace VisualReports.Example.EmbeddedWinForms;

/// <summary>Independent native WinForms host; contains no Avalonia and no Archy dependencies.</summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var firstPublic = args.Length == 2 && args[0] == "--public-data"
            ? PublicDataShowcase.All.Single(s => s.Id == args[1]) : null;
        Application.Run(new EmbeddedPreviewHost(firstPublic));
    }
}

internal sealed class EmbeddedPreviewHost : Form
{
    private readonly Panel _workspace = new() { Dock = DockStyle.Fill };
    private ReportPreviewControl? _viewer;
    private int _nextSample;
    // The sample host owns the in-memory composed pages; both viewers borrow them.
    private (ComposedReport Report, string Title, bool ViewOnly)? _currentReport;

    internal EmbeddedPreviewHost(SampleCase? firstPublic = null)
    {
        Text = "Visual Reports — Native WinForms Embedded Preview Demonstration";
        Width = 1100;
        Height = 820;
        MinimumSize = new Size(700, 500);
        AutoScaleMode = AutoScaleMode.Font;
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, AutoSize = false };
        var normal = new Button { Text = "Load next report", AutoSize = true, AccessibleName = "Load next report" };
        var viewOnly = new Button { Text = "Load view-only", AutoSize = true, AccessibleName = "Load view-only report" };
        var standalone = new Button { Text = "Open standalone WinForms Preview", AutoSize = true };
        normal.Click += (_, _) => LoadNext(false);
        viewOnly.Click += (_, _) => LoadNext(true);
        standalone.Click += (_, _) =>
        {
            using var form = CreateStandalonePreview();
            form.ShowDialog(this);
        };
        actions.Controls.AddRange([normal, viewOnly, standalone]);
        Controls.Add(_workspace);
        Controls.Add(actions);
        LoadNext(false, firstPublic);
        FormClosed += (_, _) => ReleasePreview();
        // Optional Windows-only automated GUI qualification. Requires a real Form handle,
        // message loop and installed Windows Desktop runtime; not a Linux headless test.
        // Independent optional lifecycle smoke. Never launches PDF/printer dialogs or prints.
        // It requires the actual native Windows message loop and installed WinForms runtime.
        var lifecyclePath = Environment.GetEnvironmentVariable("VR_WINFORMS_LIFECYCLE_SMOKE_OUTPUT");
        var smokePath = Environment.GetEnvironmentVariable("VR_EMBEDDED_WINFORMS_SMOKE_OUTPUT");
        if (!string.IsNullOrWhiteSpace(lifecyclePath))
            Shown += (_, _) => BeginInvoke(new Action(() =>
            {
                try { File.WriteAllText(lifecyclePath, RunLifecycleSmoke()); }
                catch (Exception ex) { File.WriteAllText(lifecyclePath, "FAIL " + ex); }
                finally { Close(); }
            }));
        else if (!string.IsNullOrWhiteSpace(smokePath))
            Shown += (_, _) => BeginInvoke(new Action(() =>
            {
                try { File.WriteAllText(smokePath, RunSmoke()); }
                catch (Exception ex) { File.WriteAllText(smokePath, "FAIL " + ex); }
                finally { Close(); }
            }));
    }

    private void LoadNext(bool viewOnly, SampleCase? initial = null)
    {
        var sample = initial ?? SampleCatalog.All[_nextSample++ % SampleCatalog.All.Count];
        var report = sample.Run();
        var replacement = new ReportPreviewControl(report, sample.Title, viewOnly: viewOnly);
        var previous = _viewer;
        _viewer = replacement;
        _workspace.Controls.Clear();
        _workspace.Controls.Add(replacement);
        _currentReport = (report, sample.Title, viewOnly);
        previous?.Dispose();
    }

    private ReportPreviewForm CreateStandalonePreview()
    {
        if (_currentReport is not { } current)
            throw new InvalidOperationException("No active report to preview.");
        return new ReportPreviewForm(current.Report, current.Title, viewOnly: current.ViewOnly);
    }

    // Construct the same form used by the button without blocking the automated smoke
    // on a modal dialog. This exercises the real native control and initial rendering.
    private void AssertStandaloneMatches()
    {
        if (_viewer is null || _currentReport is not { } current)
            throw new InvalidOperationException("No current report for standalone qualification.");
        var cursor = _nextSample;
        using var form = CreateStandalonePreview();
        if (form.Text != $"Visual Reports — Print Preview — {current.Title}" ||
            form.Preview.PageCount != _viewer.PageCount ||
            form.Preview.ViewOnly != _viewer.ViewOnly || _nextSample != cursor)
            throw new InvalidOperationException("Standalone preview did not match the embedded report or permissions.");
    }

    private string RunSmoke()
    {
        if (_viewer is null || _viewer.PageCount < 1)
            throw new InvalidOperationException("No embedded native WinForms viewer.");
        var original = _viewer;
        AssertStandaloneMatches();
        original.ShowPage(0);
        original.ZoomMode = "125%";
        if (original.ZoomMode != "125%")
            throw new InvalidOperationException("Zoom selection did not persist.");
        try { original.ShowPage(-1); throw new InvalidOperationException("Negative page index accepted."); }
        catch (ArgumentOutOfRangeException) { }
        try { original.ShowPage(original.PageCount); throw new InvalidOperationException("Outside page index accepted."); }
        catch (ArgumentOutOfRangeException) { }
        LoadNext(true);
        if (_viewer is null || !_viewer.ViewOnly || ReferenceEquals(original, _viewer))
            throw new InvalidOperationException("Report replacement or view-only contract failed.");
        AssertStandaloneMatches();
        try { original.ShowPage(0); throw new InvalidOperationException("Disposed viewer still navigated."); }
        catch (ObjectDisposedException) { }
        try { _viewer.SavePdfAsync().GetAwaiter().GetResult();
            throw new InvalidOperationException("View-only PDF export was permitted."); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("disabled", StringComparison.Ordinal)) { }
        try { _viewer.PrintAsync().GetAwaiter().GetResult();
            throw new InvalidOperationException("View-only print was permitted."); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("disabled", StringComparison.Ordinal)) { }
        return "PASS native WinForms hosted control, navigation, zoom, invalid-page guard, report replacement, disposal, view-only output authority, standalone current report and permission parity";
    }

    // Exercised only on Windows by VR_WINFORMS_LIFECYCLE_SMOKE_OUTPUT. This deliberately
    // uses the real WinForms parent/child control hierarchy and real Skia preview renderer.
    // A count-only store checks ownership transfer without touching disk or printer queues.
    private string RunLifecycleSmoke()
    {
        ReleasePreview();
        const int cycles = 20;
        for (var iteration = 0; iteration < cycles; iteration++)
        {
            // Use one stable, previously accepted sample: this is a viewer lifecycle test,
            // not a broad gallery/export requalification.
            var item = SampleCatalog.All[0];
            var store = new DisposeTracker();
            var viewer = new ReportPreviewControl(item.Run(), item.Title,
                ownedPageStore: store, viewOnly: iteration % 2 == 0);
            var releasedEvents = 0;
            viewer.OwnedPageStoreReleased += (_, _) => releasedEvents++;
            _workspace.Controls.Add(viewer);
            if (string.IsNullOrWhiteSpace(viewer.AccessibleName) || viewer.PageCount == 0)
                throw new InvalidOperationException($"Cycle {iteration}: preview accessibility/page metadata missing.");
            viewer.ShowPage(0);
            viewer.ZoomMode = "Fit width";
            if (viewer.ZoomMode != "Fit width" || viewer.ViewOnly != (iteration % 2 == 0))
                throw new InvalidOperationException($"Cycle {iteration}: zoom/host output restriction changed.");
            // Verify both explicit disposal and host detachment, without depending on GC.
            _workspace.Controls.Remove(viewer);
            viewer.Dispose();
            viewer.Dispose(); // idempotence under normal repeated host disposal
            if (store.DisposalCount != 1 || releasedEvents != 1)
                throw new InvalidOperationException($"Cycle {iteration}: page-store ownership released {store.DisposalCount} times / {releasedEvents} events.");
            try
            {
                viewer.ShowPage(0);
                throw new InvalidOperationException($"Cycle {iteration}: disposed preview allowed navigation.");
            }
            catch (ObjectDisposedException) { }
        }
        // Restoration of the normal host path after repeated mounting and removal.
        LoadNext(false);
        if (_viewer is null || _viewer.IsDisposed || _viewer.PageCount < 1)
            throw new InvalidOperationException("Normal preview failed after repeated host detach and disposal.");
        return $"PASS native WinForms {cycles} mounted viewer/disposal cycles; accessible name, page access, zoom, view-only state, single owned-store release, disposed-entry guard, normal host restoration. NO PRINT JOB SUBMITTED.";
    }

    private sealed class DisposeTracker : IDisposable
    {
        private int _disposalCount;
        internal int DisposalCount => System.Threading.Volatile.Read(ref _disposalCount);
        public void Dispose() => System.Threading.Interlocked.Increment(ref _disposalCount);
    }

    private void ReleasePreview()
    {
        var previous = _viewer;
        _viewer = null;
        _currentReport = null;
        _workspace.Controls.Clear();
        previous?.Dispose();
    }
}
