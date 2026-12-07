using Avalonia.Controls;
using VisualReports.Designer.Model;

namespace VisualReports.Designer.Avalonia;

public sealed partial class DesignerWindow
{
    /// <summary>Prove saved pane preferences survive closing/reopening and fit a 960-pixel viewport.</summary>
    /// <remarks>The harness uses an isolated test preference path; this never alters user settings.</remarks>
    public async Task<string> RunWorkspacePaneUiSmokeAsync(string phase)
    {
        if (_workspaceGrid is null) throw new InvalidOperationException("Workspace grid was not initialized.");
        var minimum = WorkspacePaneLayout.Fit(410, 540, 960);
        if (Math.Abs(minimum.Outline + minimum.Inspector - 592) > 0.0001 ||
            minimum.Outline < 175 || minimum.Inspector < 255)
            throw new InvalidOperationException("Fitting two wide sidebars at 960 logical pixels failed.");
        var unchanged = WorkspacePaneLayout.Fit(410, 540, 1550);
        if (unchanged != (410d, 540d))
            throw new InvalidOperationException("Wide window must retain original requested pane widths.");
        var invalid = WorkspacePaneLayout.Fit(double.NaN, double.PositiveInfinity, 960);
        if (!double.IsFinite(invalid.Outline) || !double.IsFinite(invalid.Inspector))
            throw new InvalidOperationException("Non-finite pane preferences must not break sizing.");

        if (phase == "seed")
        {
            _desiredOutlineWidth = 410;
            _desiredInspectorWidth = 540;
        }
        else if (phase == "reload")
        {
            if (Math.Abs(_desiredOutlineWidth - 410) > .01 ||
                Math.Abs(_desiredInspectorWidth - 540) > .01)
                throw new InvalidOperationException("Prior process widths were not restored from preferences.");
        }
        else throw new ArgumentException("Unknown workspace smoke phase.", nameof(phase));

        // The wide preference must not cause the inspector to vanish at a small window.
        Width = 960;
        Height = 600;
        // Native window resizing and ClientSize propagation are asynchronous.
        // Observe the layout AFTER the compositor has processed the resize.
        await Task.Delay(180);
        FitWorkspace();
        await Task.Delay(80);
        if (Math.Abs(ClientSize.Width - 960) > 2)
            throw new InvalidOperationException($"Resize was not applied: {ClientSize.Width:0}.");
        var columns = _workspaceGrid.ColumnDefinitions;
        var available = ClientSize.Width - 16 - 12;
        var visibleCenter = available - columns[0].Width.Value - columns[4].Width.Value;
        if (visibleCenter < 339 || columns[0].Width.Value < 175 || columns[4].Width.Value < 255 ||
            columns[2].ActualWidth < 339 ||
            _workspaceGrid.Bounds.Width > ClientSize.Width - 15)
            throw new InvalidOperationException($"Narrow workspace clipped: viewport {ClientSize.Width:0}, " +
                $"pane widths {columns[0].Width.Value:0}, {columns[4].Width.Value:0}, " +
                $"canvas {visibleCenter:0}, actual center {columns[2].ActualWidth:0}, " +
                $"workspace {_workspaceGrid.Bounds.Width:0}.");
        // Only the transient fitted values shrink, not the persisted user's preference.
        if (Math.Abs(_desiredOutlineWidth - 410) > .01 ||
            Math.Abs(_desiredInspectorWidth - 540) > .01)
            throw new InvalidOperationException("Fitting the viewport overwrote the user's preferred widths.");
        // Expand the window again; this is a viewport-only change, not a
        // persisted splitter drag. Both original wide preferences must return.
        Width = 1550;
        Height = 940;
        await Task.Delay(180);
        FitWorkspace();
        await Task.Delay(60);
        if (Math.Abs(ClientSize.Width - 1550) > 2 ||
            Math.Abs(columns[0].Width.Value - 410) > .1 ||
            Math.Abs(columns[4].Width.Value - 540) > .1)
            throw new InvalidOperationException("Widening the window did not restore saved pane proportions.");
        return $"PASS: {phase}: 960px fitted: outline {minimum.Outline:0.0}, " +
            $"inspector {minimum.Inspector:0.0}, canvas {visibleCenter:0.0}; " +
            "1550px restored: 410/540; preferred widths retained across restart.";
    }
}
