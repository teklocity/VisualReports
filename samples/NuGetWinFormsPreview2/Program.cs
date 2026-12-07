using System.Drawing;
using System.Windows.Forms;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Preview.WinForms;

namespace VisualReports.Example.NuGetWinFormsPreview;

// This demonstration must build using .nupkg binaries only; it does not need Visual Reports
// Designer, a standalone installer, an Avalonia UI host, or any TEKlocity proprietary source.
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new NuGetPreviewHost());
    }
}

internal sealed class NuGetPreviewHost : Form
{
    private readonly Panel _workspace = new() { Dock = DockStyle.Fill };
    private readonly Label _hostStatus = new() { AutoSize = true, Text = "Preview ready" };
    private ReportPreviewControl? _preview;
    private int _reportNumber;

    internal NuGetPreviewHost()
    {
        Text = "Visual Reports — NuGet-only native WinForms Preview";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 1120;
        Height = 820;
        MinimumSize = new Size(700, 500);
        AutoScaleMode = AutoScaleMode.Font;

        var commands = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false };
        var next = new Button { Text = "Next report", AutoSize = true, AccessibleName = "Load another report" };
        var viewOnly = new Button { Text = "View-only", AutoSize = true, AccessibleName = "Load a view-only report" };
        var separate = new Button { Text = "Separate preview", AutoSize = true, AccessibleName = "Open native WinForms preview form" };
        next.Click += (_, _) => LoadReport(false);
        viewOnly.Click += (_, _) => LoadReport(true);
        separate.Click += (_, _) =>
        {
            using var form = new ReportPreviewForm(ComposeReport(++_reportNumber), "SDK stand-alone Preview");
            form.ShowDialog(this);
        };
        commands.Controls.AddRange([next, viewOnly, separate, _hostStatus]);
        Controls.Add(_workspace);
        Controls.Add(commands);
        LoadReport(false);
        FormClosed += (_, _) => Release();

        var evidenceFile = Environment.GetEnvironmentVariable("VR_NUGET_WINFORMS_SMOKE_OUTPUT");
        if (!string.IsNullOrWhiteSpace(evidenceFile))
            Shown += (_, _) => BeginInvoke(new Action(() =>
            {
                try { File.WriteAllText(evidenceFile, RunFocusedSmoke()); }
                catch (Exception ex) { File.WriteAllText(evidenceFile, "FAIL " + ex); }
                finally { Close(); }
            }));
    }

    private static ComposedReport ComposeReport(int reportNumber)
    {
        var definition = new ReportDefinition("NuGet-only preview", new PageSettings(612, 792, 48, 48, 48, 48),
        [
            new SectionDefinition("Header", 58,
                [new TextField("Title", new FieldBounds(0, 2, 475, 32), 18, Bold: true)]),
            new SectionDefinition("Detail", 40,
                [new TextField("Row", new FieldBounds(0, 0, 475, 24), 11)])
        ]);
        var run = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn());
        run.SetValue("Header", "Title", "Native WinForms SDK proof " + reportNumber);
        run.PrintSection("Header");
        foreach (var label in new[] { "Report composed by host", "Pages rendered by Visual Reports", "No Designer installation or source dependency" })
        {
            run.SetValue("Detail", "Row", label);
            run.PrintSection("Detail");
        }
        return run.Finish();
    }

    private void LoadReport(bool viewOnly)
    {
        var nextNumber = ++_reportNumber;
        var replacement = new ReportPreviewControl(ComposeReport(nextNumber), "SDK report " + nextNumber,
            viewOnly: viewOnly);
        replacement.StatusChanged += (_, e) =>
        {
            if (!IsDisposed) _hostStatus.Text = e.Message;
        };
        var previous = _preview;
        _preview = replacement;
        _workspace.Controls.Clear();
        _workspace.Controls.Add(replacement);
        previous?.Dispose();
    }

    private string RunFocusedSmoke()
    {
        var original = _preview ?? throw new InvalidOperationException("No NuGet-only preview mounted.");
        if (original.PageCount < 1) throw new InvalidOperationException("No report page.");
        original.ShowPage(0);
        original.ZoomMode = "125%";
        if (original.ZoomMode != "125%") throw new InvalidOperationException("Zoom contract failed.");
        try { original.ShowPage(-1); throw new InvalidOperationException("Invalid index accepted."); }
        catch (ArgumentOutOfRangeException) { }
        LoadReport(viewOnly: true);
        var current = _preview ?? throw new InvalidOperationException("Report replacement failed.");
        if (!current.ViewOnly || ReferenceEquals(original, current))
            throw new InvalidOperationException("View-only/report replacement contract failed.");
        try { original.ShowPage(0); throw new InvalidOperationException("Disposed viewer accepted navigation."); }
        catch (ObjectDisposedException) { }
        try { current.SavePdfAsync().GetAwaiter().GetResult();
            throw new InvalidOperationException("View-only PDF export was allowed."); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("disabled", StringComparison.Ordinal)) { }
        try { current.PrintAsync().GetAwaiter().GetResult();
            throw new InvalidOperationException("View-only printing was allowed."); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("disabled", StringComparison.Ordinal)) { }
        return "PASS native WinForms NuGet-only embedded control, report composition, navigation, zoom, host switching, disposal, view-only authority. NO PRINT JOB SUBMITTED.";
    }

    private void Release()
    {
        var old = _preview;
        _preview = null;
        _workspace.Controls.Clear();
        old?.Dispose();
    }
}
