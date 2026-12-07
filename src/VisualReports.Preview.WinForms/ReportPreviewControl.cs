using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Printing.Windows;
using VisualReports.Rendering.Skia;

namespace VisualReports.Preview.WinForms;

/// <summary>Status of a native WinForms preview operation; the host controls report authorization.</summary>
public sealed class PreviewStatusChangedEventArgs(string message) : EventArgs
{
    /// <summary>User-facing status message.</summary>
    public string Message { get; } = message;
}

/// <summary>
/// Native Windows Forms viewer of already-composed immutable Visual Reports pages.
/// Embeds in an existing Form/Panel; does not depend on Avalonia or the Designer.
/// </summary>
/// <remarks>
/// Construct and interact on the Windows UI/STA thread. The caller must dispose the viewer
/// on permanent removal. If <c>ownedPageStore</c> is passed, its ownership
/// transfers to the viewer and it is released once all active PDF/print workers have ended.
/// Preview images are bounded to a single page. Print/PDF actions never rerun report sections.
/// </remarks>
public sealed class ReportPreviewControl : UserControl
{
    private readonly ComposedReport _report;
    private readonly string _title;
    private readonly bool _viewOnly;
    private readonly bool _hasInstalledFonts;
    private readonly object _gate = new();
    private IDisposable? _ownedPageStore;
    private CancellationTokenSource? _activeCancellation;
    private bool _disposed;
    private bool _busy;
    private int _index;
    private Bitmap? _bitmap;
    private string _statusText = "Ready";

    private readonly ToolStrip _toolbar = new() { GripStyle = ToolStripGripStyle.Hidden, CanOverflow = true };
    private readonly ToolStripButton _previous = new("Previous") { AccessibleName = "Previous report page" };
    private readonly ToolStripButton _next = new("Next") { AccessibleName = "Next report page" };
    private readonly ToolStripLabel _pageLabel = new("Page") { AccessibleName = "Current report page" };
    private readonly ToolStripComboBox _zoom = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100, AccessibleName = "Preview zoom" };
    private readonly ToolStripButton _currentPageOnly = new("Current page") { CheckOnClick = true, AccessibleName = "Print current report page only" };
    private readonly ToolStripButton _save = new("Save PDF…") { AccessibleName = "Save report as PDF" };
    private readonly ToolStripButton _print = new("Print…") { AccessibleName = "Print report" };
    private readonly ToolStripButton _cancel = new("Cancel job") { AccessibleName = "Cancel active report operation", Enabled = false };
    private readonly StatusStrip _statusBar = new();
    private readonly ToolStripStatusLabel _statusLabel = new("Ready") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Panel _viewport = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = SystemColors.ControlDark };
    private readonly PictureBox _pagePicture = new() { SizeMode = PictureBoxSizeMode.StretchImage, BackColor = Color.White, AccessibleName = "Rendered report page" };

    /// <summary>Create an embeddable WinForms Preview of the completed report.</summary>
    /// <param name="report">Immutable previously composed pages; zero-page reports are refused.</param>
    /// <param name="title">Human-facing report title and Windows printer-job title.</param>
    /// <param name="ownedPageStore">Optional page-store whose disposal is transferred to this viewer.</param>
    /// <param name="usesInstalledFonts">Pass known font usage to avoid scanning a disk-backed report twice.</param>
    /// <param name="viewOnly">Disables both PDF and print commands, including direct API calls.</param>
    public ReportPreviewControl(ComposedReport report, string title, IDisposable? ownedPageStore = null,
        bool? usesInstalledFonts = null, bool viewOnly = false)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (report.Pages.Count == 0) throw new ArgumentException("Report contains no pages.", nameof(report));
        _report = report;
        _title = title;
        _viewOnly = viewOnly;
        _ownedPageStore = ownedPageStore;
        _hasInstalledFonts = usesInstalledFonts ?? report.Pages.Any(page =>
            page.Operations.Any(op => op is DrawText { FontName: not null }));
        Dock = DockStyle.Fill;
        AutoScaleMode = AutoScaleMode.Font;
        AccessibleName = $"Visual Reports preview: {title}";
        AccessibleDescription = "Use Ctrl+Page Up or Ctrl+Page Down to navigate report pages.";
        TabStop = true;

        _zoom.Items.AddRange(["Fit page", "Fit width", "75%", "100%", "125%", "150%", "200%"]);
        _zoom.SelectedIndex = 0;
        _toolbar.Items.AddRange([_previous, _next, _pageLabel,
            new ToolStripSeparator(), new ToolStripLabel("Zoom"), _zoom]);
        if (!viewOnly)
        {
            _toolbar.Items.Add(new ToolStripSeparator());
            _toolbar.Items.AddRange([_currentPageOnly, _save, _print, _cancel]);
        }
        _toolbar.Dock = DockStyle.Top;
        _statusBar.Items.Add(_statusLabel);
        _statusBar.Dock = DockStyle.Bottom;
        _viewport.Controls.Add(_pagePicture);
        Controls.Add(_viewport);
        Controls.Add(_statusBar);
        Controls.Add(_toolbar);
        _previous.Click += (_, _) => NavigateSafely(_index - 1);
        _next.Click += (_, _) => NavigateSafely(_index + 1);
        _zoom.SelectedIndexChanged += (_, _) => ApplyZoom();
        _save.Click += async (_, _) => await SavePdfFromButtonAsync();
        _print.Click += async (_, _) => await PrintFromButtonAsync();
        _cancel.Click += (_, _) => CancelCurrentOperation();
        _viewport.Resize += (_, _) => ApplyZoom();
        _pagePicture.TabStop = false;
        ShowPage(0);
    }

    /// <summary>Raised on UI-visible status changes. Hosts may display this in their own status bar.</summary>
    public event EventHandler<PreviewStatusChangedEventArgs>? StatusChanged;

    /// <summary>Raised once after the explicitly owned page store has been disposed.</summary>
    /// <remarks>May be raised on a worker thread when disposal follows an active print/export.</remarks>
    public event EventHandler? OwnedPageStoreReleased;

    /// <summary>Number of immutable report pages.</summary>
    public int PageCount => _report.Pages.Count;
    /// <summary>One-based displayed report page.</summary>
    public int DisplayedPageNumber => _index + 1;
    /// <summary>Whether the host has prohibited all output operations.</summary>
    public bool ViewOnly => _viewOnly;
    /// <summary>Last operation status message.</summary>
    public string Status => _statusText;
    /// <summary>Current zoom setting.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string ZoomMode
    {
        get => _zoom.SelectedItem?.ToString() ?? "Fit page";
        set
        {
            ThrowIfClosed();
            if (!_zoom.Items.Contains(value)) throw new ArgumentOutOfRangeException(nameof(value));
            _zoom.SelectedItem = value;
        }
    }

    /// <summary>Show a zero-based page using shared Skia rendering; old image survives failed replacement.</summary>
    public void ShowPage(int pageIndex)
    {
        ThrowIfClosed();
        if (pageIndex < 0 || pageIndex >= _report.Pages.Count)
            throw new ArgumentOutOfRangeException(nameof(pageIndex));
        lock (_gate)
            if (_busy) throw new InvalidOperationException("Wait for the active PDF or print operation to finish.");
        // Decode only one page. No loop over the entire disk-backed report.
        using var metrics = new SkiaMixedTextMetrics();
        var bytes = SkiaPreviewRenderer.RenderPng(_report.Pages[pageIndex], metrics, dpi: 144);
        using var buffer = new MemoryStream(bytes, writable: false);
        using var decoded = Image.FromStream(buffer);
        var replacement = new Bitmap(decoded); // independent of temporary PNG stream
        var retired = _bitmap;
        _bitmap = replacement;
        _pagePicture.Image = replacement;
        _index = pageIndex;
        _pageLabel.Text = $"Page {_index + 1} of {_report.Pages.Count}";
        _pageLabel.AccessibleName = $"Report page {_index + 1} of {_report.Pages.Count}";
        _previous.Enabled = _index > 0;
        _next.Enabled = _index + 1 < _report.Pages.Count;
        ApplyZoom();
        _viewport.AutoScrollPosition = Point.Empty;
        retired?.Dispose();
        SetStatus("Ready");
    }

    /// <summary>Scope preview keyboard shortcuts to focus inside this viewer, not the host form.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (ContainsFocus && !_disposed)
        {
            switch (keyData)
            {
                case Keys.Control | Keys.PageUp:
                    NavigateSafely(Math.Max(0, _index - 1));
                    return true;
                case Keys.Control | Keys.PageDown:
                    NavigateSafely(Math.Min(PageCount - 1, _index + 1));
                    return true;
                case Keys.Control | Keys.Home:
                    NavigateSafely(0);
                    return true;
                case Keys.Control | Keys.End:
                    NavigateSafely(PageCount - 1);
                    return true;
                case Keys.Control | Keys.P when !_viewOnly:
                    _ = PrintFromButtonAsync();
                    return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void NavigateSafely(int pageIndex)
    {
        try { ShowPage(pageIndex); }
        catch (Exception ex) { SetStatus($"Unable to navigate: {ex.Message}"); }
    }

    private void ApplyZoom()
    {
        if (_bitmap is null || _disposed) return;
        var page = _report.Pages[_index];
        var logicalDpi = Math.Max(96, DeviceDpi);
        var baseWidth = page.Width * logicalDpi / 72.0;
        var baseHeight = page.Height * logicalDpi / 72.0;
        var availableWidth = Math.Max(120, _viewport.ClientSize.Width - 26);
        var availableHeight = Math.Max(120, _viewport.ClientSize.Height - 26);
        var choice = ZoomMode;
        var scale = choice switch
        {
            "Fit page" => Math.Min(availableWidth / baseWidth, availableHeight / baseHeight),
            "Fit width" => availableWidth / baseWidth,
            _ => double.Parse(choice.TrimEnd('%'), CultureInfo.InvariantCulture) / 100.0
        };
        scale = Math.Clamp(scale, 0.20, 3.0);
        _pagePicture.Size = new Size(Math.Max(1, checked((int)Math.Round(baseWidth * scale))),
            Math.Max(1, checked((int)Math.Round(baseHeight * scale))));
        _viewport.AutoScrollMinSize = _pagePicture.Size;
    }

    /// <summary>Save with a WinForms-owned file dialog and atomic local replacement.</summary>
    /// <returns>False if the user cancels the destination dialog.</returns>
    public async Task<bool> SavePdfAsync()
    {
        ThrowIfClosed();
        if (_viewOnly) throw new InvalidOperationException("This host disabled report export.");
        EnsureIdle();
        var owner = FindForm() ?? throw new InvalidOperationException("Attach Preview to a Windows Form before exporting.");
        using var chooser = new SaveFileDialog
        {
            Title = "Save Visual Reports PDF", Filter = "PDF document (*.pdf)|*.pdf",
            AddExtension = true, DefaultExt = "pdf", OverwritePrompt = true,
            FileName = "visual-report.pdf"
        };
        if (chooser.ShowDialog(owner) != DialogResult.OK) return false;
        var token = StartWork();
        SetStatus("Exporting PDF…");
        try
        {
            await Task.Run(() => LocalAtomicFile.WriteAsync(chooser.FileName, stream =>
            {
                token.ThrowIfCancellationRequested();
                if (_hasInstalledFonts)
                {
                    using var metrics = new SkiaMixedTextMetrics();
                    SkiaPdfWriter.Write(_report, stream, metrics, token);
                }
                else PdfWriter.Write(_report, stream, token);
                return Task.CompletedTask;
            }, token), token).ConfigureAwait(false);
            PostStatus("PDF saved successfully.");
            return true;
        }
        catch (OperationCanceledException)
        {
            PostStatus("PDF export cancelled; original file preserved.");
            throw;
        }
        catch (Exception ex)
        {
            PostStatus($"PDF export failed: {ex.Message}");
            throw;
        }
        finally { FinishWork(); }
    }

    /// <summary>Print via the existing Win32 printer dialog/driver and the existing guarded GDI printer service.</summary>
    /// <returns>False if the operator cancels printer selection.</returns>
    public async Task<bool> PrintAsync()
    {
        ThrowIfClosed();
        if (_viewOnly) throw new InvalidOperationException("This host disabled report printing.");
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Direct printing requires Windows.");
        EnsureIdle();
        var owner = FindForm() ?? throw new InvalidOperationException("Attach Preview to a Windows Form before printing.");
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("The WinForms Preview must run its printer dialog on an STA UI thread.");
        // The native dialog returns a disposable, validated device context. The existing
        // print service retains its Microsoft Print-to-PDF protective limit.
        using var job = WindowsPrinterService.ShowDialog(owner.Handle, _report.Pages.Count,
            _index + 1, _currentPageOnly.Checked, _title);
        if (job is null) return false;
        var token = StartWork();
        var progress = new Progress<int>(page => PostStatus($"Spooling page {page}…"));
        PostStatus("Preparing Windows print job…");
        try
        {
            await Task.Run(() => job.Print(_report, token, progress), token).ConfigureAwait(false);
            PostStatus("Print job submitted. Physical completion is not confirmed.");
            return true;
        }
        catch (OperationCanceledException)
        {
            PostStatus("Printing cancelled; pending spool job aborted.");
            throw;
        }
        catch (Exception ex)
        {
            PostStatus($"Unable to print: {ex.Message}");
            throw;
        }
        finally { FinishWork(); }
    }

    /// <summary>Cancel the active PDF/print operation; safe after the host begins closing.</summary>
    public void CancelCurrentOperation()
    {
        lock (_gate) _activeCancellation?.Cancel();
    }

    private async Task SavePdfFromButtonAsync()
    {
        try { await SavePdfAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { PostStatus($"PDF export failed: {ex.Message}"); }
    }

    private async Task PrintFromButtonAsync()
    {
        try { await PrintAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { PostStatus($"Print failed: {ex.Message}"); }
    }

    private void EnsureIdle()
    {
        lock (_gate)
            if (_busy) throw new InvalidOperationException("Another report operation is already running.");
    }

    private CancellationToken StartWork()
    {
        lock (_gate)
        {
            ThrowIfClosed();
            if (_busy) throw new InvalidOperationException("Another report operation is still running.");
            _activeCancellation = new CancellationTokenSource();
            _busy = true;
            SetOutputButtons(false);
            return _activeCancellation.Token;
        }
    }

    private void FinishWork()
    {
        CancellationTokenSource? completed;
        bool release;
        lock (_gate)
        {
            completed = _activeCancellation;
            _activeCancellation = null;
            _busy = false;
            release = _disposed;
        }
        completed?.Dispose();
        if (release) ReleaseOwnedPageStore();
        else PostToUi(() => SetOutputButtons(true));
    }

    private void SetOutputButtons(bool idle)
    {
        if (_disposed) return;
        _save.Enabled = idle && !_viewOnly;
        _print.Enabled = idle && !_viewOnly;
        _cancel.Enabled = !idle && !_viewOnly;
        _previous.Enabled = idle && _index > 0;
        _next.Enabled = idle && _index < _report.Pages.Count - 1;
    }

    private void SetStatus(string message)
    {
        _statusText = message;
        if (!_disposed)
        {
            _statusLabel.Text = message;
            StatusChanged?.Invoke(this, new PreviewStatusChangedEventArgs(message));
        }
    }

    private void PostStatus(string message)
    {
        _statusText = message;
        PostToUi(() => SetStatus(message));
    }

    private void PostToUi(Action action)
    {
        if (_disposed || !IsHandleCreated) return;
        try { BeginInvoke(new Action(() => { if (!_disposed) action(); })); }
        catch (InvalidOperationException) { } // also covers ObjectDisposedException; host is closing
    }

    private void ThrowIfClosed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private void ReleaseOwnedPageStore()
    {
        var owned = Interlocked.Exchange(ref _ownedPageStore, null);
        if (owned is null) return;
        try { owned.Dispose(); }
        finally { OwnedPageStoreReleased?.Invoke(this, EventArgs.Empty); }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            CancelCurrentOperation();
            _pagePicture.Image = null;
            _bitmap?.Dispose();
            _bitmap = null;
            bool release;
            lock (_gate) release = !_busy;
            if (release) ReleaseOwnedPageStore();
        }
        base.Dispose(disposing);
    }
}
