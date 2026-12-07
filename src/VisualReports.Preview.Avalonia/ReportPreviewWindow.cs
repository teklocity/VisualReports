using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using VisualReports.Engine;

namespace VisualReports.Preview.Avalonia;

/// <summary>
/// Compatibility window for the native Avalonia preview: old callers still create this
/// standalone Window, while other applications embed <see cref="ReportPreviewControl"/>.
/// </summary>
public sealed class ReportPreviewWindow : Window
{
    private readonly ReportPreviewControl _viewer;

    /// <summary>Display an immutable report returned by the application's PrintSection execution.</summary>
    public ReportPreviewWindow(ComposedReport report, string title,
        IDisposable? ownedPageStore = null, bool? usesInstalledFonts = null)
    {
        _viewer = new ReportPreviewControl(report, title, ownedPageStore, usesInstalledFonts,
            showCloseButton: true);
        Title = $"Visual Reports — Print Preview — {title}";
        Width = 1120;
        Height = 860;
        MinWidth = 680;
        MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#F2F5F9"));
        Content = _viewer;
        _viewer.CloseRequested += (_, _) => Close();
        _viewer.OwnedPageStoreReleased += (_, _) => OwnedPageStoreReleased?.Invoke(this, EventArgs.Empty);
        Closed += (_, _) => _viewer.Dispose();
    }

    /// <summary>When the viewer has finished releasing its owned page store.</summary>
    public event EventHandler? OwnedPageStoreReleased;
    /// <summary>Total number of composed report pages.</summary>
    public int PageCount => _viewer.PageCount;
    /// <summary>Currently displayed page number, starting at one.</summary>
    public int DisplayedPageNumber => _viewer.DisplayedPageNumber;
    /// <summary>Decoded report picture count for diagnostics.</summary>
    public long DecodedPreviewPicturesForDiagnostics => _viewer.DecodedPreviewPicturesForDiagnostics;
    /// <summary>Cross-page cache hit count for diagnostics.</summary>
    public long ReusedPreviewPicturesForDiagnostics => _viewer.ReusedPreviewPicturesForDiagnostics;
    /// <summary>Cached picture count for diagnostics.</summary>
    public int CachedPreviewPicturesForDiagnostics => _viewer.CachedPreviewPicturesForDiagnostics;
    /// <summary>Retained decoded picture pixels for diagnostics.</summary>
    public long CachedPreviewPixelsForDiagnostics => _viewer.CachedPreviewPixelsForDiagnostics;
    /// <summary>Whether the report can use the optional PDF font proof.</summary>
    public bool HasPdfFontProof => _viewer.HasPdfFontProof;
    /// <summary>Toggle the optional PDF font proof.</summary>
    public bool PdfFontProofEnabled
    {
        get => _viewer.PdfFontProofEnabled;
        set => _viewer.PdfFontProofEnabled = value;
    }
    /// <summary>Navigate to a zero-based composed report page.</summary>
    public void ShowPage(int pageIndex) => _viewer.ShowPage(pageIndex);
}
