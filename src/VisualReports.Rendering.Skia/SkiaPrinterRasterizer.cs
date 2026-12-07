using SkiaSharp;
using VisualReports.Engine;

namespace VisualReports.Rendering.Skia;

/// <summary>
/// Bounded per-page printer bitmap. Uses the same Skia operations as the optional
/// installed-font PDF renderer; a rasterized page is never retained across pages.
/// </summary>
public static class SkiaPrinterRasterizer
{
    /// <summary>Validate a composed printer page without allocating its raster bitmap.</summary>
    public static void Validate(ComposedPage page, SkiaMixedTextMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(metrics);
        SkiaPagePainter.Validate(page, metrics);
        _ = Dimensions(page, 300);
    }

    /// <summary>Render one opaque, top-down 32-bit BGRA page, suitable for Windows StretchDIBits.</summary>
    public static SKBitmap Render(ComposedPage page, double dpi = 300)
    {
        ArgumentNullException.ThrowIfNull(page);
        var (width, height) = Dimensions(page, dpi);
        using var metrics = new SkiaMixedTextMetrics();
        SkiaPagePainter.Validate(page, metrics);
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque));
        try
        {
            if (bitmap.GetPixels() == 0 || bitmap.RowBytes != width * 4)
                throw new InvalidOperationException("Printer bitmap has an unsupported pixel format or stride.");
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.White);
            canvas.Scale((float)(dpi / 72));
            SkiaPagePainter.Paint(page, canvas, metrics);
            canvas.Flush();
            return bitmap;
        }
        catch { bitmap.Dispose(); throw; }
    }

    private static (int Width, int Height) Dimensions(ComposedPage page, double dpi)
    {
        if (!double.IsFinite(dpi) || dpi < 72 || dpi > 300 ||
            !double.IsFinite(page.Width) || !double.IsFinite(page.Height) ||
            page.Width <= 0 || page.Height <= 0)
            throw new ArgumentOutOfRangeException(nameof(page), "Invalid page size or print DPI.");
        var width = checked((int)Math.Ceiling(page.Width * dpi / 72));
        var height = checked((int)Math.Ceiling(page.Height * dpi / 72));
        if (width > 8000 || height > 8000 || (long)width * height > 25_000_000)
            throw new ArgumentOutOfRangeException(nameof(page), "Printer page exceeds the bounded 25-million-pixel bitmap budget.");
        return (width, height);
    }
}
