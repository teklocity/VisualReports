using SkiaSharp;
using VisualReports.Engine;

namespace VisualReports.Rendering.Skia;

/// <summary>
/// Optional, offscreen PNG preview adapter that shares the *same* Skia page painter
/// with <see cref="SkiaPdfWriter"/>. It also supplies the opt-in font-aware Print Preview proof.
/// </summary>
public static class SkiaPreviewRenderer
{
    /// <summary>Rasterize a composed page at the requested DPI using the shared text typeface and paint operations.</summary>
    /// <remarks>
    /// PDF output stays vector. The preview bitmap is for display/QA only; this is not
    /// a proof of pixel-perfect PDF viewer or printer rendering on every system.
    /// </remarks>
    public static byte[] RenderPng(ComposedPage page, SkiaTextMetrics textMetrics, double dpi = 144)
        => RenderCore(page, textMetrics, dpi);

    /// <summary>Render a mixed installed/standard-family report with the very same painter as its optional PDF exporter.</summary>
    public static byte[] RenderPng(ComposedPage page, SkiaMixedTextMetrics textMetrics, double dpi = 144)
        => RenderCore(page, textMetrics, dpi);

    private static byte[] RenderCore(ComposedPage page, ISkiaFontSource textMetrics, double dpi)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(textMetrics);
        if (!double.IsFinite(dpi) || dpi < 36 || dpi > 300)
            throw new ArgumentOutOfRangeException(nameof(dpi), "Preview DPI must be between 36 and 300.");
        SkiaPagePainter.Validate(page, textMetrics);
        var width = checked((int)Math.Ceiling(page.Width * dpi / 72));
        var height = checked((int)Math.Ceiling(page.Height * dpi / 72));
        if (width <= 0 || height <= 0 || width > 8000 || height > 8000 || (long)width * height > 25_000_000)
            throw new ArgumentOutOfRangeException(nameof(page), "Preview exceeds the configured bitmap budget.");
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new InvalidOperationException("Skia failed to allocate a preview surface.");
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        canvas.Scale((float)(dpi / 72));
        SkiaPagePainter.Paint(page, canvas, textMetrics);
        canvas.Flush();
        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidOperationException("Skia failed to encode preview PNG.");
        return encoded.ToArray();
    }
}
