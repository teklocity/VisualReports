using System.Security.Cryptography;
using SkiaSharp;
using VisualReports.Core;
using VisualReports.Engine;

namespace VisualReports.Rendering.Skia;

/// <summary>One shared paint implementation for both PDF and preview bitmap output.</summary>
/// <remarks>Page input remains in 72-point top-left coordinates; only the preview output scales the canvas.</remarks>
internal static class SkiaPagePainter
{
    internal static void Paint(ComposedPage page, SKCanvas canvas, ISkiaFontSource metrics)
    {
        using var stroke = new SKPaint { Color = SKColors.Black, IsAntialias = true,
            Style = SKPaintStyle.Stroke, StrokeWidth = 1f };
        using var fill = new SKPaint { Color = SKColors.Black, IsAntialias = true,
            Style = SKPaintStyle.Fill };
        using var pictureCache = new PicturePaintCache();
        foreach (var op in page.Operations)
        {
            switch (op)
            {
                case DrawText t:
                    fill.Color = new SKColor(t.ForeColor.R, t.ForeColor.G, t.ForeColor.B);
                    using (var font = metrics.GetFont(t))
                    {
                        if (t.RotationDegrees != 0)
                        {
                            canvas.Save();
                            canvas.RotateDegrees((float)t.RotationDegrees, (float)t.X, (float)t.BaselineY);
                        }
                        try { canvas.DrawText(t.Text, (float)t.X, (float)t.BaselineY,
                            SKTextAlign.Left, font, fill); }
                        finally { if (t.RotationDegrees != 0) canvas.Restore(); }
                    }
                    fill.Color = SKColors.Black;
                    break;
                case DrawLine line:
                    ConfigurePen(stroke, line.Color, line.StrokeWidth, line.Style);
                    foreach (var segment in StrokeGeometry.Line(line.X1, line.Y1, line.X2, line.Y2,
                        line.StrokeWidth, line.Style))
                        canvas.DrawLine((float)segment.X1, (float)segment.Y1,
                            (float)segment.X2, (float)segment.Y2, stroke);
                    ResetPen(stroke);
                    break;
                case DrawRectangle rect:
                    ConfigurePen(stroke, rect.BorderColor, rect.StrokeWidth, rect.Style);
                    if (rect.Style == StrokeStyle.Split)
                    {
                        foreach (var edge in StrokeGeometry.RectangleEdges(rect.X, rect.Y, rect.Width, rect.Height))
                            foreach (var segment in StrokeGeometry.Line(edge.X1, edge.Y1, edge.X2, edge.Y2,
                                rect.StrokeWidth, StrokeStyle.Split))
                                canvas.DrawLine((float)segment.X1, (float)segment.Y1, (float)segment.X2,
                                    (float)segment.Y2, stroke);
                    }
                    else foreach (var box in StrokeGeometry.Rectangle(rect.X, rect.Y,
                        rect.Width, rect.Height, rect.StrokeWidth, rect.Style))
                        canvas.DrawRect(Rectangle(box.X, box.Y, box.Width, box.Height), stroke);
                    ResetPen(stroke);
                    break;
                case DrawFilledRectangle rect:
                    fill.Color = new SKColor(rect.Color.R, rect.Color.G, rect.Color.B);
                    canvas.DrawRect(Rectangle(rect.X, rect.Y, rect.Width, rect.Height), fill);
                    fill.Color = SKColors.Black;
                    break;
                case DrawFilledPolygon polygon:
                    fill.Color = new SKColor(polygon.Color.R, polygon.Color.G, polygon.Color.B);
                    using (var path = new SKPath())
                    {
                        path.MoveTo((float)polygon.Vertices[0].X, (float)polygon.Vertices[0].Y);
                        foreach (var point in polygon.Vertices.Skip(1))
                            path.LineTo((float)point.X, (float)point.Y);
                        path.Close();
                        canvas.DrawPath(path, fill);
                    }
                    fill.Color = SKColors.Black;
                    break;
                case DrawPicture picture:
                    {
                        // Decode each distinct payload once per page-paint, not once per occurrence.
                        // The cache owns and releases native SKImage resources even on exceptions.
                        var image = pictureCache.Get(picture.Data);
                        if (picture.ClipY is { } clipY && picture.ClipHeight is { } clipHeight)
                        {
                            canvas.Save();
                            canvas.ClipRect(Rectangle(picture.X, clipY, picture.Width, clipHeight));
                            canvas.DrawImage(image, Rectangle(picture.X, picture.Y, picture.Width, picture.Height));
                            canvas.Restore();
                        }
                        else canvas.DrawImage(image, Rectangle(picture.X, picture.Y, picture.Width, picture.Height));
                    }
                    break;
                default:
                    throw new NotSupportedException($"Skia painter cannot render {op.GetType().Name}.");
            }
        }
    }

    private sealed class PicturePaintCache : IDisposable
    {
        private readonly Dictionary<string, SKImage> _images = new(StringComparer.Ordinal);

        public SKImage Get(PictureData data)
        {
            var key = data.MediaType + ":" + Convert.ToHexString(SHA256.HashData(data.Content.Span));
            if (_images.TryGetValue(key, out var existing)) return existing;
            var decoded = SKImage.FromEncodedData(data.Content.ToArray())
                ?? throw new ArgumentException("Picture cannot be decoded by Skia.");
            _images.Add(key, decoded);
            return decoded;
        }

        public void Dispose()
        {
            foreach (var image in _images.Values) image.Dispose();
            _images.Clear();
        }
    }

    internal static void Validate(ComposedPage page, ISkiaFontSource metrics)
    {
        Positive(page.Width); Positive(page.Height);
        foreach (var op in page.Operations)
        {
            switch (op)
            {
                case DrawText t:
                    Positive(t.FontSize); Number(t.X); Number(t.BaselineY); Number(t.RotationDegrees);
                    metrics.Validate(t);
                    break;
                case DrawLine line:
                    Number(line.X1); Number(line.Y1); Number(line.X2); Number(line.Y2);
                    Stroke(line.StrokeWidth, line.Style);
                    break;
                case DrawRectangle r:
                    Number(r.X); Number(r.Y); Positive(r.Width); Positive(r.Height);
                    Stroke(r.StrokeWidth, r.Style);
                    break;
                case DrawFilledRectangle r:
                    Number(r.X); Number(r.Y); Positive(r.Width); Positive(r.Height);
                    break;
                case DrawFilledPolygon polygon:
                    if (polygon.Vertices.Count < 3) throw new ArgumentException("A filled polygon needs three vertices.");
                    foreach (var pt in polygon.Vertices) { Number(pt.X); Number(pt.Y); }
                    break;
                case DrawPicture picture:
                    Number(picture.X); Number(picture.Y); Positive(picture.Width); Positive(picture.Height);
                    if (picture.ClipY.HasValue != picture.ClipHeight.HasValue)
                        throw new ArgumentException("Picture crop must provide both ClipY and ClipHeight.");
                    if (picture.ClipY is { } cropY) Number(cropY);
                    if (picture.ClipHeight is { } cropHeight) Positive(cropHeight);
                    _ = PictureDimensions.Read(picture.Data);
                    break;
                default: throw new NotSupportedException($"Skia painter cannot render {op.GetType().Name}.");
            }
        }
    }

    private static void Stroke(double width, StrokeStyle style)
    {
        if (!double.IsFinite(width) || width < .25 || width > 32 || !Enum.IsDefined(style))
            throw new ArgumentException("Invalid stroke weight or style.");
    }

    private static void ConfigurePen(SKPaint paint, RgbColor color, double width, StrokeStyle style)
    {
        Stroke(width, style);
        paint.Color = new SKColor(color.R, color.G, color.B);
        paint.StrokeWidth = (float)width;
        paint.StrokeCap = style == StrokeStyle.Dotted ? SKStrokeCap.Round : SKStrokeCap.Butt;
        paint.PathEffect?.Dispose();
        paint.PathEffect = style switch
        {
            StrokeStyle.Dashed => SKPathEffect.CreateDash([(float)(width * 6), (float)(width * 3)], 0),
            StrokeStyle.Dotted => SKPathEffect.CreateDash([.01f, (float)(width * 3)], 0),
            StrokeStyle.DashDot => SKPathEffect.CreateDash([(float)(width * 6), (float)(width * 2), .01f, (float)(width * 2)], 0),
            StrokeStyle.DashDotDot => SKPathEffect.CreateDash([(float)(width * 6), (float)(width * 2), .01f,
                (float)(width * 2), .01f, (float)(width * 2)], 0),
            _ => null
        };
    }

    private static void ResetPen(SKPaint paint)
    {
        paint.PathEffect?.Dispose();
        paint.PathEffect = null;
        paint.StrokeWidth = 1;
        paint.StrokeCap = SKStrokeCap.Butt;
        paint.Color = SKColors.Black;
    }

    private static SKRect Rectangle(double x, double y, double width, double height)
        => new((float)x, (float)y, (float)(x + width), (float)(y + height));

    private static void Number(double value)
    {
        if (!double.IsFinite(value) || Math.Abs(value) > 100_000)
            throw new ArgumentOutOfRangeException(nameof(value), "Invalid PDF position or dimension.");
    }
    private static void Positive(double value)
    {
        Number(value);
        if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Dimension must be positive.");
    }
}
