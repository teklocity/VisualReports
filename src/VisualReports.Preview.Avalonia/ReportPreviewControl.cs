using System.Globalization;
using VisualReports.Printing.Windows;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Rendering.Skia;

namespace VisualReports.Preview.Avalonia;

/// <summary>
/// Bounded decoded-picture cache shared across pages of a single Preview window.
/// Reuses repeated pictures without retaining every unique high-resolution image.
/// Cached bitmaps belong to the window and are disposed when it closes; images that
/// exceed either budget are owned and disposed by their individual page frame.
/// </summary>
public sealed class PreviewBitmapCache : IDisposable
{
    /// <summary>Maximum distinct images retained across page changes.</summary>
    public const int MaximumEntries = 16;
    /// <summary>Maximum total retained decoded pixels (approximately 64 MiB of BGRA pixels).</summary>
    public const long MaximumPixels = 16_000_000;
    private readonly Dictionary<string, Bitmap> _pictures = new(StringComparer.Ordinal);
    private long _pixels;
    private bool _disposed;
    /// <summary>Distinct cached picture count. Zero after disposal.</summary>
    public int CachedCount => _pictures.Count;
    /// <summary>Number of image decoding operations performed through this cache.</summary>
    public long DecodeCount { get; private set; }
    /// <summary>Number of successful cross-page picture reuses.</summary>
    public long HitCount { get; private set; }
    /// <summary>Retained decoded pixel count; zero after disposal.</summary>
    public long RetainedPixels => _pixels;

    internal Bitmap Acquire(string key, Func<Bitmap> decode, out bool retained, out bool newlyRetained)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(decode);
        if (_pictures.TryGetValue(key, out var existing))
        {
            HitCount++;
            retained = true;
            newlyRetained = false;
            return existing;
        }
        var bitmap = decode(); // caller owns bitmap until a successful cache insertion
        DecodeCount++;
        var dimensions = bitmap.PixelSize;
        var count = (long)dimensions.Width * dimensions.Height;
        retained = count > 0 && count <= MaximumPixels - _pixels && _pictures.Count < MaximumEntries;
        newlyRetained = retained;
        if (retained)
        {
            try { _pictures.Add(key, bitmap); }
            catch { bitmap.Dispose(); throw; }
            _pixels += count;
        }
        return bitmap;
    }

    /// <summary>
    /// Undo a new insertion when building a page fails. A failed destination must
    /// not consume the entire cache budget or strand unused decoded bitmaps until
    /// the preview closes. Existing entries and the visible page are untouched.
    /// Only call this for entries inserted by the failed page, not cache hits.
    /// </summary>
    internal void RollBackFailedPageImage(string key, Bitmap insertedBitmap)
    {
        if (!_pictures.TryGetValue(key, out var cached) || !ReferenceEquals(cached, insertedBitmap))
            return;
        _pictures.Remove(key);
        var size = cached.PixelSize;
        _pixels -= (long)size.Width * size.Height;
        cached.Dispose();
    }

    /// <summary>Release every retained decoded image after removing the active page.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var bitmap in _pictures.Values) bitmap.Dispose();
        _pictures.Clear();
        _pixels = 0;
    }
}

/// <summary>Shared page visualization for the designer Preview tab and executed-report print preview.</summary>
/// <remarks>
/// This is a vector UI interpretation of composed page drawing commands. It is not yet a
/// pixel-identical PDF proof or a physical-printer pipeline; render QA remains open.
/// </remarks>
public static class PreviewPageCanvas
{
    private static readonly ConditionalWeakTable<Border, List<Bitmap>> ImageOwnership = new();
    // Direct Standard-14 PDF emits unkerned Tj text with AFM advance widths.
    // Do not add platform/OpenType kerning to its on-screen substitute face.
    private static readonly FontFeatureCollection Standard14NoKerning = FontFeatureCollection.Parse("kern=0");
    /// <summary>OpenType layout settings matching the unkerned built-in PDF advances.</summary>
    public static FontFeatureCollection StandardPdfTextFeatures => Standard14NoKerning;

    /// <summary>Dispose temporary decoded picture buffers when a rendered page leaves the visual tree.</summary>
    public static void DisposePage(Border? frame)
    {
        if (frame is null || !ImageOwnership.TryGetValue(frame, out var images)) return;
        foreach (var bitmap in images) bitmap.Dispose();
        ImageOwnership.Remove(frame);
    }
    /// <summary>Resolve the UI-side substitute for a portable standard PDF family.</summary>
    public static FontFamily Font(StandardFontFamily family) => family switch
    {
        StandardFontFamily.Helvetica => new FontFamily(OperatingSystem.IsWindows() ? "Arial" : "Liberation Sans"),
        StandardFontFamily.Times => new FontFamily(OperatingSystem.IsWindows() ? "Times New Roman" : "Liberation Serif"),
        StandardFontFamily.Courier => new FontFamily(OperatingSystem.IsWindows() ? "Courier New" : "Liberation Mono"),
        _ => throw new ArgumentOutOfRangeException(nameof(family))
    };

    /// <summary>Render composed-page drawing operations into an Avalonia canvas.</summary>
    public static Border CreatePage(ComposedPage page, PreviewBitmapCache? sharedPictures = null)
    {
        var images = new List<Bitmap>();
        var newlyRetained = new List<(string Key, Bitmap Image)>();
        var picturesByContent = new Dictionary<string, Bitmap>(StringComparer.Ordinal);
        var canvas = new Canvas { Width = page.Width, Height = page.Height, Background = Brushes.White };
        try
        {
        foreach (var op in page.Operations)
        {
            switch (op)
            {
                case DrawText t:
                    var label = new TextBlock
                    {
                        Text = t.Text, FontSize = t.FontSize, FontFamily = t.FontName is null ? Font(t.FontFamily) : new FontFamily(t.FontName),
                        Foreground = new SolidColorBrush(Color.FromRgb(t.ForeColor.R, t.ForeColor.G, t.ForeColor.B)),
                        FontWeight = t.Bold ? FontWeight.Bold : FontWeight.Normal,
                        FontStyle = t.Italic ? FontStyle.Italic : FontStyle.Normal
                    };
                    if (t.FontName is null) label.FontFeatures = Standard14NoKerning;
                    // A PDF DrawText Y coordinate is a *baseline*, not the top of a
                    // font-size-high box. Font ascent differs across faces/styles and
                    // platforms. Align using Avalonia's actual first-line baseline
                    // instead of assuming that ascent == font size (which visibly
                    // displaced text and underlines in the PDF-vs-preview comparison).
                    label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    var firstLineBaseline = label.TextLayout.Baseline;
                    if (!double.IsFinite(firstLineBaseline) || firstLineBaseline < 0)
                        throw new InvalidOperationException("Invalid preview font baseline metrics.");
                    if (t.RotationDegrees != 0)
                    {
                        label.RenderTransform = new RotateTransform(t.RotationDegrees);
                        label.RenderTransformOrigin = new RelativePoint(0, firstLineBaseline, RelativeUnit.Absolute);
                    }
                    Canvas.SetLeft(label, t.X);
                    Canvas.SetTop(label, t.BaselineY - firstLineBaseline);
                    canvas.Children.Add(label);
                    break;
                case DrawLine l:
                    StrokeVisuals.AddLine(canvas, l.X1, l.Y1, l.X2, l.Y2, l.Color, l.StrokeWidth, l.Style);
                    break;
                case DrawRectangle r:
                    StrokeVisuals.AddRectangle(canvas, r.X, r.Y, r.Width, r.Height,
                        r.BorderColor, r.StrokeWidth, r.Style);
                    break;
                case DrawFilledRectangle fill:
                    var bar = new Border { Width = fill.Width, Height = fill.Height,
                        Background = new SolidColorBrush(Color.FromRgb(fill.Color.R, fill.Color.G, fill.Color.B)) };
                    Canvas.SetLeft(bar, fill.X); Canvas.SetTop(bar, fill.Y); canvas.Children.Add(bar);
                    break;
                case DrawFilledPolygon polygon:
                    canvas.Children.Add(new global::Avalonia.Controls.Shapes.Polygon
                    {
                        Points = new Points(polygon.Vertices.Select(v => new Point(v.X, v.Y))),
                        Fill = new SolidColorBrush(Color.FromRgb(polygon.Color.R, polygon.Color.G, polygon.Color.B))
                    });
                    break;
                case DrawPicture pic:
                    var pictureKey = pic.Data.MediaType + ":" + Convert.ToHexString(SHA256.HashData(pic.Data.Content.Span));
                    if (!picturesByContent.TryGetValue(pictureKey, out var bitmap))
                    {
                        Bitmap DecodePicture()
                        {
                            using var source = new MemoryStream(pic.Data.Content.ToArray(), writable: false);
                            return new Bitmap(source);
                        }
                        bool retained = false;
                        bool added = false;
                        bitmap = sharedPictures is null
                            ? DecodePicture()
                            : sharedPictures.Acquire(pictureKey, DecodePicture, out retained, out added);
                        if (added) newlyRetained.Add((pictureKey, bitmap));
                        if (sharedPictures is null || !retained) images.Add(bitmap);
                        picturesByContent.Add(pictureKey, bitmap);
                    }
                    var image = new Image { Source = bitmap, Width = pic.Width, Height = pic.Height,
                        Stretch = Stretch.Fill };
                    if (pic.ClipY is { } clipY && pic.ClipHeight is { } clipHeight)
                    {
                        var viewport = new Canvas { Width = pic.Width, Height = clipHeight,
                            ClipToBounds = true };
                        Canvas.SetLeft(image, 0);
                        Canvas.SetTop(image, pic.Y - clipY);
                        viewport.Children.Add(image);
                        Canvas.SetLeft(viewport, pic.X);
                        Canvas.SetTop(viewport, clipY);
                        canvas.Children.Add(viewport);
                    }
                    else
                    {
                        Canvas.SetLeft(image, pic.X);
                        Canvas.SetTop(image, pic.Y);
                        canvas.Children.Add(image);
                    }
                    break;
                default: throw new NotSupportedException($"Preview does not support {op.GetType().Name}.");
            }
        }
        var frame = new Border
        {
            Child = canvas, Width = page.Width, Height = page.Height,
            BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
            Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left
        };
        ImageOwnership.Add(frame, images);
        return frame;
        }
        catch
        {
            // A failed page construction must not strand decoded native resources.
            foreach (var bitmap in images) bitmap.Dispose();
            if (sharedPictures is not null)
                foreach (var (key, bitmap) in newlyRetained)
                    sharedPictures.RollBackFailedPageImage(key, bitmap);
            throw;
        }
    }
}

/// <summary>Host-readable preview operation message, independent of host domain models.</summary>
public sealed class PreviewStatusChangedEventArgs(string message) : EventArgs
{
    /// <summary>Message shown in the Preview's accessible status area.</summary>
    public string Message { get; } = message;
}

/// <summary>Native Avalonia preview for an already composed report, embeddable inside any Avalonia host.</summary>
/// <remarks>
/// Navigation, zoom, PDF export and Windows native printer output are available.
/// Printing and export use an attached Avalonia TopLevel for dialogs. Report content and
/// page-store ownership remain entirely independent of host application models.
/// </remarks>
public sealed class ReportPreviewControl : UserControl, IDisposable
{
    private readonly ComposedReport _report;
    private readonly IDisposable? _ownedPageStore;
    private readonly TextBlock _pageLabel = new() { VerticalAlignment = VerticalAlignment.Center,
        FontWeight = FontWeight.SemiBold, MinWidth = 95, TextAlignment = TextAlignment.Center };
    private readonly Button _previous = new() { Content = "◀ Previous", MinWidth = 95 };
    private readonly Button _next = new() { Content = "Next ▶", MinWidth = 85 };
    private readonly ComboBox _zoomPicker = new() { MinWidth = 112 };
    private readonly ScrollViewer _viewport = new()
    {
        HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
    };
    private readonly Canvas _pageHost = new() { HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top };
    private Border? _currentPage;
    private Bitmap? _fontProofBitmap;
    private readonly PreviewBitmapCache _sharedPictures = new();
    private const string PreviewHelp = "Preview of application-composed report pages. Print to an installed Windows printer or save PDF.";
    private readonly Button _print = new() { Content = "Print…", MinWidth = 82 };
    private readonly Button _savePdf = new() { Content = "Save PDF…", MinWidth = 100 };
    private readonly Button _cancelPrint = new() { Content = "Cancel operation", IsVisible = false };
    private readonly ComboBox _printerPicker = new() { MinWidth = 175, MaxWidth = 275, IsEnabled = false };
    private readonly Button _refreshPrinters = new() { Content = "Refresh", MinWidth = 65 };
    private readonly TextBlock _printerStatus = new() { Text = "Printers: checking…", FontSize = 11,
        VerticalAlignment = VerticalAlignment.Center };
    private readonly bool _viewOnly;
    private bool _previewClosed;
    private bool _ownedPageStoreReleased;
    /// <summary>
    /// Raised on the UI thread when this Preview has released its owned page store,
    /// including after an active printer worker exits following Preview closure.
    /// </summary>
    public event EventHandler? OwnedPageStoreReleased;
    private void ReleaseOwnedPageStore()
    {
        if (_ownedPageStoreReleased) return;
        // Set before disposal: a throwing page-store must not be disposed twice.
        _ownedPageStoreReleased = true;
        try { _ownedPageStore?.Dispose(); }
        finally { OwnedPageStoreReleased?.Invoke(this, EventArgs.Empty); }
    }
    private readonly CheckBox _currentPageOnly = new() { Content = "Current page only", VerticalAlignment = VerticalAlignment.Center };
    private CancellationTokenSource? _printCancellation;
    private CancellationTokenSource? _pdfCancellation;
    private bool _printDialogOpen;
    private bool _pdfDialogOpen;
    private readonly string _documentTitle;
    // Avoid suggesting that platform substitute fonts have exact Standard-14 glyph metrics.
    private const string StandardFontSubstitutionNotice = " PDF uses built-in font advances; the on-screen preview substitutes installed fonts, so text spacing can differ.";
    private string _helpText = PreviewHelp;
    private readonly TextBlock _previewFeedback = new()
    {
        Text = PreviewHelp, FontSize = 11, Foreground = Brushes.DimGray,
        Margin = new Thickness(15, 8), TextWrapping = TextWrapping.Wrap
    };
    private readonly CheckBox _fontProof = new() { Content = "PDF font proof", VerticalAlignment = VerticalAlignment.Center };
    private readonly bool _hasInstalledFonts;
    private int _index;
    private bool _ready;

    /// <summary>Display an immutable report returned by the application's PrintSection execution.</summary>
    public ReportPreviewControl(ComposedReport report, string title,
        IDisposable? ownedPageStore = null, bool? usesInstalledFonts = null,
        bool showCloseButton = false, bool viewOnly = false)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Pages.Count == 0) throw new ArgumentException("Preview requires at least one composed page.");
        _report = report;
        _viewOnly = viewOnly;
        _ownedPageStore = ownedPageStore;
        _documentTitle = title;
        _hasInstalledFonts = usesInstalledFonts ?? report.Pages.SelectMany(p => p.Operations)
            .OfType<DrawText>().Any(t => t.FontName is not null);
        _helpText = _hasInstalledFonts ? PreviewHelp : PreviewHelp + StandardFontSubstitutionNotice;
        _previewFeedback.Text = _helpText;
        _previewFeedback.PropertyChanged += (_, change) =>
        {
            if (!_previewClosed && change.Property == TextBlock.TextProperty)
                StatusChanged?.Invoke(this, new PreviewStatusChangedEventArgs(_previewFeedback.Text ?? ""));
        };
        Background = new SolidColorBrush(Color.Parse("#F2F5F9"));
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        // The preview must remain usable at the 680-DIP minimum window width and
        // at enlarged Windows DPI/text scale. A horizontal StackPanel silently
        // clipped Save PDF / Close when the controls exceeded the window width.
        // WrapPanel participates in measurement and increases the Auto toolbar
        // row height instead of truncating critical commands off-screen.
        var controls = new WrapPanel { Orientation = Orientation.Horizontal,
            ItemSpacing = 9, LineSpacing = 6, Margin = new Thickness(15, 9),
            VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_previous, "Previous report page");
        // The accessible name is updated with the actual page number on each navigation.
        // A static "Current report page" name hides the page number from UIA readers.
        AutomationProperties.SetName(_pageLabel, "Report page loading");
        AutomationProperties.SetLiveSetting(_pageLabel, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(_next, "Next report page");
        AutomationProperties.SetName(_zoomPicker, "Preview zoom");
        AutomationProperties.SetName(_viewport, "Report page viewport");
        AutomationProperties.SetName(_fontProof, "PDF font proof mode");
        ToolTip.SetTip(_previous, "Previous report page (Ctrl+Page Up)");
        ToolTip.SetTip(_next, "Next report page (Ctrl+Page Down)");
        _previous.Click += (_, _) => TryShowPage(Math.Max(0, _index - 1));
        _next.Click += (_, _) => TryShowPage(Math.Min(_report.Pages.Count - 1, _index + 1));
        // Keyboard navigation is handled only with Ctrl so ordinary Page Up/Down
        // continues to scroll within an enlarged report page. Do not steal
        // keyboard events already handled by popup controls (e.g. Zoom combo).
        KeyDown += OnNavigationKeyDown;
        controls.Children.Add(_previous); controls.Children.Add(_pageLabel); controls.Children.Add(_next);
        controls.Children.Add(new Border { Width = 1, Height = 25, Background = Brushes.LightGray, Margin = new Thickness(8, 0) });
        controls.Children.Add(new TextBlock { Text = "Zoom", VerticalAlignment = VerticalAlignment.Center });
        foreach (var zoom in new[] { "Fit page", "Fit width", "75%", "100%", "125%", "150%", "200%" })
            _zoomPicker.Items.Add(zoom);
        _zoomPicker.SelectedIndex = 0;
        _zoomPicker.SelectionChanged += (_, _) => ApplyZoom();
        controls.Children.Add(_zoomPicker);
        // Only mixed installed-font reports use the experimental Skia PDF renderer.
        // Let the user compare the normal interactive preview with the same Skia paint
        // path that produces the PDF. Standard-14 direct PDF is NOT a Skia font proof.
        _fontProof.IsVisible = _hasInstalledFonts;
        _fontProof.IsChecked = _hasInstalledFonts;
        _fontProof.PropertyChanged += (_, change) =>
        {
            if (!_ready || change.Property != global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty)
                return;
            try
            {
                ShowPageCore(_index, preserveViewport: true);
                _previewFeedback.Text = _helpText;
            }
            catch (Exception ex)
            {
                // The previous page remains intact. Restore the checkbox to match
                // the image currently displayed without recursively rebuilding it.
                _ready = false;
                try { _fontProof.IsChecked = _fontProofBitmap is not null; }
                finally { _ready = true; }
                _previewFeedback.Text = $"Unable to change PDF font proof: {ex.Message}";
            }
        };
        controls.Children.Add(_fontProof);
        // Installed Windows queues are discovered independently of the retired
        // Preview PrintDlgW path; the selected queue is passed to Print Settings.
        AutomationProperties.SetName(_printerPicker, "Installed Windows printer queues");
        AutomationProperties.SetName(_refreshPrinters, "Refresh available Windows printers");
        ToolTip.SetTip(_printerPicker, "Installed local and connected Windows printer queues");
        _refreshPrinters.IsEnabled = OperatingSystem.IsWindows();
        _refreshPrinters.Click += async (_, _) => await RefreshPrintersAsync();
        if (!viewOnly)
        {
            controls.Children.Add(new TextBlock { Text = "Printer", VerticalAlignment = VerticalAlignment.Center });
            controls.Children.Add(_printerPicker);
            controls.Children.Add(_refreshPrinters);
            controls.Children.Add(_printerStatus);
        }
        AutomationProperties.SetName(_print, "Print report to a Windows printer");
        AutomationProperties.SetName(_cancelPrint, "Cancel active PDF export or printer job");
        AutomationProperties.SetName(_currentPageOnly, "Print only current preview page");
        ToolTip.SetTip(_print, OperatingSystem.IsWindows()
            ? "Choose a printer, pages and copies; Printer properties configures this job (Ctrl+P)."
            : "Direct physical printing requires Windows");
        _print.IsEnabled = OperatingSystem.IsWindows() && !viewOnly;
        _print.Click += async (_, _) => await PrintAsync();
        _cancelPrint.Click += (_, _) => CancelCurrentOperation();
        if (!viewOnly)
        {
            controls.Children.Add(_print);
            controls.Children.Add(_currentPageOnly);
            controls.Children.Add(_cancelPrint);
        }
        AutomationProperties.SetName(_savePdf, "Save executed report as PDF");
        _savePdf.Click += async (_, _) =>
        {
            try
            {
                if (await SavePdfAsync() && !_previewClosed) _previewFeedback.Text = "PDF saved successfully.";
            }
            catch (OperationCanceledException)
            {
                if (!_previewClosed) _previewFeedback.Text = "PDF export cancelled; original file preserved.";
            }
            catch (Exception ex)
            {
                // Async event exceptions must be surfaced in the UI, not dropped on
                // the dispatcher or mistaken for a successful export.
                if (!_previewClosed) _previewFeedback.Text = $"PDF export failed: {ex.Message}";
            }
        };
        if (!viewOnly) controls.Children.Add(_savePdf);
        var close = new Button { Content = "Close", MinWidth = 75 };
        AutomationProperties.SetName(close, "Close report preview");
        close.IsVisible = showCloseButton;
        close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
        controls.Children.Add(close);
        Grid.SetRow(controls, 0); root.Children.Add(controls);
        var viewer = new Border { Background = new SolidColorBrush(Color.Parse("#DEE5ED")), Padding = new Thickness(20) };
        _viewport.Content = _pageHost;
        viewer.Child = _viewport; Grid.SetRow(viewer, 1); root.Children.Add(viewer);
        Grid.SetRow(_previewFeedback, 2); root.Children.Add(_previewFeedback);
        Content = root;
        // Only the Preview chrome follows Light/Dark. Never recolor the report page.
        ActualThemeVariantChanged += (_, _) => RefreshAppearanceChrome();
        RefreshAppearanceChrome();
        _viewport.SizeChanged += (_, _) => ApplyZoom();
        _ready = true;
        if (OperatingSystem.IsWindows() && !viewOnly)
            AttachedToVisualTree += async (_, _) => await RefreshPrintersAsync();
        else if (!viewOnly) _printerStatus.Text = "Printing requires Windows";
        try { ShowPage(0); }
        catch { _sharedPictures.Dispose(); throw; }
    }

    /// <summary>Request that an embedding host close the preview; never closes the host window automatically.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Notification of printer, navigation or PDF status changes for an embedding host.</summary>
    public event EventHandler<PreviewStatusChangedEventArgs>? StatusChanged;

    /// <summary>Current status message, suitable for a host status bar.</summary>
    public string Status => _previewFeedback.Text ?? "";

    /// <summary>When true, print and PDF operations cannot be initiated by the control.</summary>
    public bool ViewOnly => _viewOnly;

    /// <summary>Selected zoom mode; one of Fit page, Fit width, 75%, 100%, 125%, 150%, 200%.</summary>
    public string ZoomMode
    {
        get => _zoomPicker.SelectedItem as string ?? "Fit page";
        set
        {
            ObjectDisposedException.ThrowIf(_previewClosed, this);
            if (!_zoomPicker.Items.OfType<string>().Contains(value, StringComparer.Ordinal))
                throw new ArgumentOutOfRangeException(nameof(value), "Unsupported preview zoom mode.");
            _zoomPicker.SelectedItem = value;
        }
    }

    /// <summary>Dispose the viewer's page buffers and eventually its explicitly owned page store.</summary>
    /// <remarks>The host MUST dispose the control when removing it permanently. Temporary detachment is safe.
    /// Running PDF exports and native print jobs are cancelled and retain the store until their workers exit.</remarks>
    public void Dispose()
    {
        if (_previewClosed) return;
        _previewClosed = true;
        CancelCurrentOperation();
        _pageHost.Children.Clear();
        if (_currentPage is not null) PreviewPageCanvas.DisposePage(_currentPage);
        _fontProofBitmap?.Dispose();
        _fontProofBitmap = null;
        _sharedPictures.Dispose();
        if (_printCancellation is null && _pdfCancellation is null) ReleaseOwnedPageStore();
    }

    /// <summary>Request cooperative cancellation of an active PDF export or native Windows print job.</summary>
    public void CancelCurrentOperation()
    {
        _printCancellation?.Cancel();
        _pdfCancellation?.Cancel();
    }

    private void RefreshAppearanceChrome()
    {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        Background = new SolidColorBrush(Color.Parse(dark ? "#171D26" : "#F2F5F9"));
        // _viewport owns immutable white report pages, with report-defined chart colors.
        if (Content is Control root) ThemeChrome.Apply(root, dark, _viewport);
    }

    /// <summary>Number of pages composed by the application's report execution.</summary>
    public int PageCount => _report.Pages.Count;
    /// <summary>Diagnostic only: number of decoded pictures during page navigation.</summary>
    public long DecodedPreviewPicturesForDiagnostics => _sharedPictures.DecodeCount;
    /// <summary>Diagnostic only: cross-page picture-cache hits.</summary>
    public long ReusedPreviewPicturesForDiagnostics => _sharedPictures.HitCount;
    /// <summary>Diagnostic only: retained shared picture count.</summary>
    public int CachedPreviewPicturesForDiagnostics => _sharedPictures.CachedCount;
    /// <summary>Diagnostic only: cached decoded pixel count.</summary>
    public long CachedPreviewPixelsForDiagnostics => _sharedPictures.RetainedPixels;
    /// <summary>One-based displayed page number.</summary>
    public int DisplayedPageNumber => _index + 1;
    /// <summary>Whether this report offers a Skia font proof matching its experimental PDF backend.</summary>
    public bool HasPdfFontProof => _hasInstalledFonts;
    /// <summary>Control the optional font-aware PDF proof view; standard PDF reports cannot enable it.</summary>
    public bool PdfFontProofEnabled
    {
        get => _fontProof.IsChecked == true;
        set
        {
            if (value && !_hasInstalledFonts)
                throw new InvalidOperationException("Font-aware PDF proof requires a report containing installed fonts.");
            _fontProof.IsChecked = value;
        }
    }
    /// <summary>Navigate programmatically for regression tests and accessibility adapters.</summary>
    public void ShowPage(int pageIndex)
    {
        ObjectDisposedException.ThrowIf(_previewClosed, this);
        ShowPageCore(pageIndex, preserveViewport: false);
    }

    /// <summary>
    /// Build the replacement before removing the current page. A corrupt picture or
    /// unavailable font must not blank a previously valid preview. Switching between
    /// regular and PDF-font proof modes also keeps the zoomed scroll position.
    /// </summary>
    private void ShowPageCore(int pageIndex, bool preserveViewport)
    {
        if (pageIndex < 0 || pageIndex >= _report.Pages.Count)
            throw new ArgumentOutOfRangeException(nameof(pageIndex));
        var page = _report.Pages[pageIndex];
        var priorOffset = _viewport.Offset;

        Border? replacement = null;
        Bitmap? proofBitmap = null;
        try
        {
            if (_hasInstalledFonts && _fontProof.IsChecked == true)
            {
                using var metrics = new SkiaMixedTextMetrics();
                using var encoded = new MemoryStream(SkiaPreviewRenderer.RenderPng(page, metrics, dpi: 144), writable: false);
                proofBitmap = new Bitmap(encoded);
                replacement = new Border
                {
                    Child = new Image { Source = proofBitmap, Width = page.Width, Height = page.Height,
                        Stretch = Stretch.Fill },
                    Width = page.Width, Height = page.Height,
                    BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Background = Brushes.White
                };
            }
            else replacement = PreviewPageCanvas.CreatePage(page, _sharedPictures);
        }
        catch
        {
            // Page preparation failed; the previously selected page stays visible.
            if (replacement is not null) PreviewPageCanvas.DisposePage(replacement);
            proofBitmap?.Dispose();
            throw;
        }

        // A replacement is available: only now retire the old page and its resources.
        var oldPage = _currentPage;
        var oldProofBitmap = _fontProofBitmap;
        _pageHost.Children.Clear();
        _pageHost.Children.Add(replacement);
        _currentPage = replacement;
        _fontProofBitmap = proofBitmap;
        _index = pageIndex;
        _pageLabel.Text = $"Page {_index + 1} of {_report.Pages.Count}";
        AutomationProperties.SetName(_pageLabel, $"Report page {_index + 1} of {_report.Pages.Count}");
        _previous.IsEnabled = _index > 0;
        _next.IsEnabled = _index + 1 < _report.Pages.Count;
        ApplyZoom();
        _viewport.Offset = preserveViewport ? priorOffset : new Vector(0, 0);
        if (oldPage is not null) PreviewPageCanvas.DisposePage(oldPage);
        oldProofBitmap?.Dispose();
    }

    /// <summary>
    /// Windows-friendly keyboard navigation without interfering with native page
    /// scrolling or the Zoom dropdown: Ctrl+Page Up/Down moves one report page,
    /// Ctrl+Home/End jumps to first/last, and Escape closes Preview.
    /// </summary>
    private void OnNavigationKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        if (e.KeyModifiers == KeyModifiers.Control)
        {
            switch (e.Key)
            {
                case Key.P when !_viewOnly:
                    e.Handled = true;
                    _ = PrintAsync();
                    return;
                case Key.PageUp:
                    if (_index > 0) TryShowPage(_index - 1);
                    e.Handled = true;
                    return;
                case Key.PageDown:
                    if (_index + 1 < _report.Pages.Count) TryShowPage(_index + 1);
                    e.Handled = true;
                    return;
                case Key.Home:
                    if (_index > 0) TryShowPage(0);
                    e.Handled = true;
                    return;
                case Key.End:
                    if (_index + 1 < _report.Pages.Count) TryShowPage(_report.Pages.Count - 1);
                    e.Handled = true;
                    return;
            }
        }
        else if (e.KeyModifiers == KeyModifiers.None && e.Key == Key.Escape && CloseRequested is not null)
        {
            e.Handled = true;
            if (CloseRequested is not null)
            {
                CloseRequested.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Handle UI page navigation without clearing a valid page on decode failures.</summary>
    private void TryShowPage(int pageIndex)
    {
        try
        {
            ShowPage(pageIndex);
            _previewFeedback.Text = _helpText;
        }
        catch (Exception ex)
        {
            _previewFeedback.Text = $"Unable to display page {pageIndex + 1}: {ex.Message}";
        }
    }

    private void ApplyZoom()
    {
        if (!_ready || _currentPage is null) return;
        var page = _report.Pages[_index];
        var availableWidth = Math.Max(150, _viewport.Bounds.Width - 50);
        var availableHeight = Math.Max(150, _viewport.Bounds.Height - 50);
        var selected = _zoomPicker.SelectedItem as string ?? "Fit page";
        double scale = selected switch
        {
            "Fit page" => Math.Min(availableWidth / page.Width, availableHeight / page.Height),
            "Fit width" => availableWidth / page.Width,
            _ => double.Parse(selected.TrimEnd('%'), CultureInfo.InvariantCulture) / 100.0
        };
        scale = Math.Clamp(scale, 0.20, 3);
        _currentPage.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
        _currentPage.RenderTransform = new ScaleTransform(scale, scale);
        _pageHost.Width = page.Width * scale;
        _pageHost.Height = page.Height * scale;
    }

    /// <summary>Refresh installed Windows print queues without blocking the Preview UI.</summary>
    private async Task RefreshPrintersAsync()
    {
        if (!OperatingSystem.IsWindows() || _previewClosed || _viewOnly) return;
        _refreshPrinters.IsEnabled = false;
        _printerPicker.IsEnabled = false;
        _printerStatus.Text = "Printers: checking…";
        var previous = (_printerPicker.SelectedItem as InstalledPrinter)?.Name;
        try
        {
            var printers = await Task.Run(InstalledPrinterCatalog.GetInstalledPrinters);
            if (_previewClosed) return;
            _printerPicker.ItemsSource = printers;
            _printerPicker.SelectedItem = printers.FirstOrDefault(p =>
                string.Equals(p.Name, previous, StringComparison.OrdinalIgnoreCase))
                ?? printers.FirstOrDefault();
            _printerPicker.IsEnabled = printers.Count > 0;
            _printerStatus.Text = printers.Count == 0 ? "No installed printer queues found"
                : $"{printers.Count} printer{(printers.Count == 1 ? "" : "s")} found";
            if (printers.Count == 0)
                _previewFeedback.Text = "Windows reports no installed print queues. Check Windows Settings > Printers & scanners.";
        }
        catch (Exception ex)
        {
            if (_previewClosed) return;
            _printerPicker.ItemsSource = Array.Empty<InstalledPrinter>();
            _printerStatus.Text = "Printer discovery failed";
            _previewFeedback.Text = $"Unable to discover installed printers: {ex.Message}. Refresh printer queues before printing.";
        }
        finally
        {
            if (!_previewClosed && _printCancellation is null && _pdfCancellation is null)
                _refreshPrinters.IsEnabled = true;
        }
    }

    /// <summary>
    /// Print options use an Avalonia-owned modal window rather than the blocking Win32
    /// PrintDlgW inside a Preview window. All driver and GDI work runs on a worker thread;
    /// Preview stays responsive and cancellation can be requested during spooling.
    /// </summary>
    private async Task PrintAsync()
    {
        if (_viewOnly || _previewClosed || _printCancellation is not null || _pdfCancellation is not null
            || _printDialogOpen || _pdfDialogOpen) return;
        if (!OperatingSystem.IsWindows())
        {
            _previewFeedback.Text = "Direct printing is currently supported only on Windows.";
            return;
        }
        CancellationTokenSource? cancellation = null;
        try
        {
            var printers = (_printerPicker.ItemsSource as IEnumerable<InstalledPrinter>)?.ToArray()
                ?? Array.Empty<InstalledPrinter>();
            if (printers.Length == 0)
            {
                _previewFeedback.Text = "No installed printer is available. Click Refresh and check Windows Printers & scanners.";
                return;
            }
            var dialog = new PrintSetupWindow(printers, _printerPicker.SelectedItem as InstalledPrinter,
                _report.Pages.Count, _index + 1, _currentPageOnly.IsChecked == true);
            _printDialogOpen = true;
            _print.IsEnabled = false;
            _savePdf.IsEnabled = false;
            _previewFeedback.Text = "Select printer, page range and copies.";
            PrintSetupSelection? selection;
            try
            {
                var owner = TopLevel.GetTopLevel(this) as Window;
                if (owner is null) throw new InvalidOperationException("Print Setup needs an attached Avalonia Window owner.");
                selection = await dialog.ShowDialog<PrintSetupSelection?>(owner);
            }
            finally
            {
                _printDialogOpen = false;
                if (_printCancellation is null && !_previewClosed)
                {
                    _print.IsEnabled = true;
                    _savePdf.IsEnabled = true;
                }
            }
            if (_previewClosed) return;
            if (selection is null)
            {
                _previewFeedback.Text = "Printing cancelled before submission.";
                return;
            }
            // The confirmed Print Settings queue is authoritative, including when
            // changed inside the dialog; keep the toolbar aligned with actual spool.
            _printerPicker.SelectedItem = printers.First(p =>
                string.Equals(p.Name, selection.Printer.Name, StringComparison.OrdinalIgnoreCase));
            cancellation = new CancellationTokenSource();
            _printCancellation = cancellation;
            _print.IsEnabled = false;
            _savePdf.IsEnabled = false;
            _printerPicker.IsEnabled = false;
            _refreshPrinters.IsEnabled = false;
            _cancelPrint.IsVisible = true;
            _currentPageOnly.IsEnabled = false;
            _previewFeedback.Text = $"Preparing {selection.Pages.ToPage - selection.Pages.FromPage + 1} page(s) " +
                $"for {selection.Printer.Name}…";
            var activeCancellation = cancellation;
            var expected = checked((selection.Pages.ToPage - selection.Pages.FromPage + 1) * selection.Copies);
            var progress = new Progress<int>(page =>
            {
                if (ReferenceEquals(_printCancellation, activeCancellation) && !_previewClosed)
                    _previewFeedback.Text = $"Spooling page {page} of {expected}…";
            });
            var selectedPrinter = selection.Printer.Name;
            await Task.Run(() =>
            {
                using var job = WindowsPrinterService.CreateForPrinter(selectedPrinter, selection.Pages,
                    _documentTitle, selection.Copies, selection.Preferences);
                job.Print(_report, cancellation.Token, progress);
            });
            if (!_previewClosed)
                _previewFeedback.Text = $"Print job submitted to {selectedPrinter}. " +
                    "Physical printer completion is not yet confirmed.";
        }
        catch (OperationCanceledException)
        {
            if (!_previewClosed) _previewFeedback.Text = "Printing cancelled. The pending printer job was aborted.";
        }
        catch (Exception ex)
        {
            if (!_previewClosed) _previewFeedback.Text = $"Unable to print: {ex.Message}";
        }
        finally
        {
            if (ReferenceEquals(_printCancellation, cancellation)) _printCancellation = null;
            cancellation?.Dispose();
            if (_previewClosed) ReleaseOwnedPageStore();
            if (!_previewClosed)
            {
                _print.IsEnabled = OperatingSystem.IsWindows();
                _savePdf.IsEnabled = true;
                _printerPicker.IsEnabled = _printerPicker.SelectedItem is InstalledPrinter;
                _refreshPrinters.IsEnabled = OperatingSystem.IsWindows();
                _cancelPrint.IsVisible = false;
                _currentPageOnly.IsEnabled = true;
            }
        }
    }

    /// <summary>Export from an attached Avalonia host, retaining the report store until the worker exits.</summary>
    private async Task<bool> SavePdfAsync()
    {
        if (_viewOnly || _previewClosed || _printCancellation is not null || _pdfCancellation is not null
            || _printDialogOpen || _pdfDialogOpen) return false;
        _pdfDialogOpen = true;
        _savePdf.IsEnabled = false;
        try
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider
                ?? throw new InvalidOperationException("PDF export requires an attached Avalonia top-level window.");
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save executed Visual Reports PDF", DefaultExtension = "pdf",
                SuggestedFileName = "sample-report.pdf",
                FileTypeChoices = [new FilePickerFileType("PDF document") { Patterns = ["*.pdf"] }]
            });
            if (file is null || _previewClosed) return false;
            using var cancellation = new CancellationTokenSource();
            _pdfCancellation = cancellation;
            var token = cancellation.Token;
            // Prevent a second output operation from reading the disk-backed report
            // concurrently, or attempting to use resources the host is disposing.
            _print.IsEnabled = false;
            _printerPicker.IsEnabled = false;
            _refreshPrinters.IsEnabled = false;
            _cancelPrint.IsVisible = true;
            _previewFeedback.Text = "Exporting PDF…";
            try
            {
                void WritePdf(Stream destination)
                {
                    token.ThrowIfCancellationRequested();
                    if (_hasInstalledFonts)
                    {
                        using var metrics = new SkiaMixedTextMetrics();
                        SkiaPdfWriter.Write(_report, destination, metrics, token);
                    }
                    else PdfWriter.Write(_report, destination, token);
                }
                if (file.Path.IsFile)
                {
                    // Writing is off the UI thread; only a completely generated file
                    // may replace the destination. Cancellation deletes the temp sibling.
                    await Task.Run(() => LocalAtomicFile.WriteAsync(file.Path.LocalPath, stream =>
                    {
                        WritePdf(stream);
                        return Task.CompletedTask;
                    }, token), token);
                }
                else
                {
                    // Non-local providers cannot promise an atomic commit. Keep a
                    // disk-backed staging file and cancel before touching the provider.
                    var stagingPath = Path.Combine(Path.GetTempPath(),
                        "VisualReports-Export-" + Guid.NewGuid().ToString("N") + ".pdf");
                    await using var staged = new FileStream(stagingPath, FileMode.CreateNew,
                        FileAccess.ReadWrite, FileShare.None, 64 * 1024,
                        FileOptions.DeleteOnClose | FileOptions.SequentialScan);
                    await Task.Run(() => WritePdf(staged), token);
                    token.ThrowIfCancellationRequested();
                    staged.Position = 0;
                    await using var stream = await file.OpenWriteAsync();
                    token.ThrowIfCancellationRequested();
                    if (stream.CanSeek) stream.SetLength(0);
                    await staged.CopyToAsync(stream, token);
                    await stream.FlushAsync(token);
                }
                token.ThrowIfCancellationRequested();
                return true;
            }
            catch (OperationCanceledException)
            {
                if (!_previewClosed) _previewFeedback.Text = "PDF export cancelled; original file preserved if local.";
                return false;
            }
            finally
            {
                _pdfCancellation = null;
                if (_previewClosed)
                {
                    if (_printCancellation is null) ReleaseOwnedPageStore();
                }
                else
                {
                    _print.IsEnabled = OperatingSystem.IsWindows();
                    _printerPicker.IsEnabled = OperatingSystem.IsWindows() &&
                        _printerPicker.SelectedItem is InstalledPrinter;
                    _refreshPrinters.IsEnabled = OperatingSystem.IsWindows();
                    _cancelPrint.IsVisible = false;
                }
            }
        }
        finally
        {
            _pdfDialogOpen = false;
            if (!_previewClosed) _savePdf.IsEnabled = true;
        }
    }
}
