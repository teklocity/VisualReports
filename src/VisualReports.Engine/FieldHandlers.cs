using VisualReports.Core;

namespace VisualReports.Engine;

/// <summary>Section-local drawing context for a field plugin, independent of PDF or UI frameworks.</summary>
public interface IFieldCanvas
{
    /// <summary>Draw a text run with a baseline relative to its section top.</summary>
    void Text(string text, double x, double baselineY, double fontSize, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica, RgbColor foreColor = default,
        string? fontName = null);
    /// <summary>Rotate text clockwise around its baseline origin in top-left page coordinates.
    /// Existing third-party field canvases remain source-compatible with zero-degree drawings.</summary>
    void RotatedText(string text, double x, double baselineY, double fontSize, double rotationDegrees)
    {
        if (rotationDegrees == 0) Text(text, x, baselineY, fontSize);
        else throw new NotSupportedException("This field canvas does not implement rotated text.");
    }
    /// <summary>Draw a line relative to its section top, with optional RGB stroke.</summary>
    void Line(double x1, double y1, double x2, double y2, RgbColor color = default);
    /// <summary>Draw an explicitly styled line; existing custom canvases need only implement this for styled fields.</summary>
    void StyledLine(double x1, double y1, double x2, double y2, RgbColor color,
        double strokeWidth, StrokeStyle style)
    {
        if (strokeWidth == 1 && style == StrokeStyle.Solid) Line(x1, y1, x2, y2, color);
        else throw new NotSupportedException("This canvas does not implement styled strokes.");
    }
    /// <summary>Draw a styled rectangle outline.</summary>
    void StyledRectangle(double x, double y, double width, double height, RgbColor color,
        double strokeWidth, StrokeStyle style)
    {
        if (color == RgbColor.Black && strokeWidth == 1 && style == StrokeStyle.Solid)
            Rectangle(x, y, width, height);
        else throw new NotSupportedException("This canvas does not implement styled borders.");
    }
    /// <summary>Draw an outline rectangle relative to its section top.</summary>
    void Rectangle(double x, double y, double width, double height);
    /// <summary>Draw a solid rectangle, in physical points, using a portable RGB color.</summary>
    void FillRectangle(double x, double y, double width, double height, RgbColor color) =>
        throw new NotSupportedException("This canvas does not implement filled vector shapes.");
    /// <summary>Fill a closed polygon without depending on an output-specific path object.</summary>
    void FillPolygon(IReadOnlyList<VectorPoint> vertices, RgbColor color) =>
        throw new NotSupportedException("This canvas does not implement filled vector shapes.");
    /// <summary>Place an encoded image inside a section, independent of the destination renderer.</summary>
    void Picture(VisualReports.Core.PictureData data, double x, double y, double width, double height);
}

/// <summary>Result of measuring a field before page composition.</summary>
/// <param name="RequiredBottom">Largest required bottom coordinate relative to section top.</param>
public readonly record struct FieldMeasurement(double RequiredBottom);

/// <summary>Output-independent field extension contract resolved from a registry.</summary>
/// <remarks>Handlers can use constructor dependency injection and should not store per-report state.</remarks>
public interface IFieldHandler
{
    /// <summary>Stable identifier matched to <see cref="IReportField.TypeId"/>.</summary>
    string TypeId { get; }
    /// <summary>Measure a field using the exact text metrics shared by all output backends.</summary>
    FieldMeasurement Measure(IReportField field, object? runtimeValue);
    /// <summary>Produce section-local paint commands for one field.</summary>
    void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas);
}

/// <summary>Field-handler registry; constructor-injected handlers avoid hard-coded field dispatch.</summary>
public sealed class FieldHandlerRegistry
{
    private readonly Dictionary<string, IFieldHandler> _handlers;
    /// <summary>Register handlers; reject duplicate or missing field type IDs.</summary>
    public FieldHandlerRegistry(IEnumerable<IFieldHandler> handlers)
    {
        _handlers = new Dictionary<string, IFieldHandler>(StringComparer.OrdinalIgnoreCase);
        foreach (var handler in handlers)
        {
            if (handler is null || string.IsNullOrWhiteSpace(handler.TypeId) ||
                !_handlers.TryAdd(handler.TypeId, handler))
                throw new ArgumentException("Invalid or duplicate field handler registration.");
        }
    }
    /// <summary>Resolve a handler; unknown field IDs fail before a section is drawn.</summary>
    public IFieldHandler Get(string typeId) => _handlers.TryGetValue(typeId, out var handler)
        ? handler : throw new InvalidOperationException($"No field handler registered for '{typeId}'.");
    /// <summary>Returns the default text, line and rectangle handlers.</summary>
    public static FieldHandlerRegistry BuiltIn(ITextMetrics? textMetrics = null) => new([new TextFieldHandler(textMetrics), new LineFieldHandler(), new RectangleFieldHandler(), new PictureFieldHandler(), new ChartFieldHandler()]);
}

/// <summary>Measure text in physical points independently of the report engine and PDF backend.</summary>
/// <remarks>A handler and its destination renderer must use a compatible font and layout strategy;
/// selecting different typefaces for measurement and rendering can alter alignment and wrapping.</remarks>
public interface ITextMetrics
{
    /// <summary>Width of a text run in physical points, with unsupported scripts or glyphs rejected.</summary>
    double Width(string text, double fontSize, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica);
}

/// <summary>Optional installed-font width measurement without binding the engine to a graphics library.</summary>
/// <remarks>Used only when a definition explicitly selects a system font. A backend must supply matching glyph rendering.</remarks>
public interface IInstalledFontMetrics
{
    /// <summary>Measure a run with an installed system family; missing faces must fail, not substitute.</summary>
    double InstalledWidth(string text, double fontSize, bool bold, bool italic, string fontName);
}

/// <summary>Standard 14 PDF text metrics for the supported Helvetica, Times and Courier families.</summary>
public sealed class StandardPdfTextMetrics : ITextMetrics
{
    /// <inheritdoc />
    public double Width(string text, double fontSize, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica)
        => StandardPdfFontMetrics.Width(text, fontSize, bold, italic, family);
}

/// <summary>Compatibility entry point for earlier standard-Helvetica consumers.</summary>
/// <remarks>New implementations should prefer <see cref="StandardPdfTextMetrics"/>.</remarks>
public sealed class StandardHelveticaTextMetrics : ITextMetrics
{
    /// <inheritdoc />
    public double Width(string text, double fontSize, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica)
        => StandardPdfFontMetrics.Width(text, fontSize, bold, italic, family);
}

/// <summary>Standard PDF Helvetica AFM advance widths for ASCII text.</summary>
/// <remarks>Matches the standard 14 PDF font widths; Unicode/shaping requires a later renderer.</remarks>
public static class HelveticaMetrics
{
    private static readonly int[] Regular = [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584
    ];
    private static readonly int[] Bold = [
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
        611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584
    ];
    private static readonly int[] Oblique = [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584
    ];
    private static readonly int[] BoldOblique = [
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
        611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584
    ];
    /// <summary>Measure supported text using the selected standard Helvetica face.</summary>
    public static double Width(string text, double fontSize, bool bold = false, bool italic = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!double.IsFinite(fontSize) || fontSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(fontSize));
        var widths = bold ? (italic ? BoldOblique : Bold) : (italic ? Oblique : Regular);
        double sum = 0;
        foreach (var c in text)
        {
            if (c < 32 || c > 126) throw new NotSupportedException("Foundation text renderer supports printable ASCII only.");
            sum += widths[c - 32];
        }
        return sum * fontSize / 1000.0;
    }
}

/// <summary>Text field layout and painting, sharing the PDF writer's Helvetica font metrics.</summary>
public sealed class TextFieldHandler : IFieldHandler
{
    /// <inheritdoc />
    public string TypeId => "text";
    private readonly ITextMetrics _metrics;
    /// <summary>Create a text handler; default measurements exactly match the existing Helvetica PDF writer.</summary>
    public TextFieldHandler(ITextMetrics? metrics = null) => _metrics = metrics ?? new StandardPdfTextMetrics();
    /// <inheritdoc />
    public FieldMeasurement Measure(IReportField field, object? runtimeValue)
    {
        var t = (TextField)field;
        var lines = Wrap(t, runtimeValue?.ToString() ?? t.DefaultValue, _metrics);
        var inset = TextInset(t);
        return new(t.Bounds.Y + Math.Max(t.Bounds.Height, lines.Count * LineHeight(t.FontSize) + 2 * inset));
    }
    /// <inheritdoc />
    public void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas)
    {
        var t = (TextField)field;
        var lines = Wrap(t, runtimeValue?.ToString() ?? t.DefaultValue, _metrics);
        var lineHeight = LineHeight(t.FontSize);
        var borderInset = TextInset(t);
        var renderedHeight = Math.Max(t.Bounds.Height, lines.Count * lineHeight + 2 * borderInset);
        if (t.BackColor is { } background && renderedHeight > 0)
            canvas.FillRectangle(t.Bounds.X, t.Bounds.Y, t.Bounds.Width, renderedHeight, background);
        // The original text pen may be transparent independently of FieldBox.
        if (t.BorderVisible && TextBorderGeometry.Stroke(t.BorderStyle) is { } style)
        {
            var outline = TextBorderGeometry.Outline(t.Bounds with { Height = renderedHeight }, t.BorderWidth, t.BorderStyle);
            canvas.StyledRectangle(outline.X, outline.Y, outline.Width, outline.Height,
                t.BorderColor ?? t.ForeColor, t.BorderWidth, style);
        }
        var contentWidth = ContentWidth(t);
        for (var i = 0; i < lines.Count; i++)
        {
            var baseline = t.Bounds.Y + borderInset + t.FontSize + i * lineHeight;
            if (!double.IsFinite(baseline)) throw new ArgumentException("Invalid text coordinates.");
            var width = Width(t, lines[i], _metrics);
            var inset = t.Justification switch
            {
                TextJustification.Left => 0,
                TextJustification.Center => (contentWidth - width) / 2,
                TextJustification.Right => contentWidth - width,
                _ => throw new ArgumentOutOfRangeException(nameof(t.Justification))
            };
            // With LimitSize disabled, oversized non-wrapped text intentionally exceeds
            // the field (including for centered/right-aligned text), matching the original.
            var offset = t.WordWrap || t.LimitSize ? Math.Max(0, inset) : inset;
            var x = t.Bounds.X + borderInset + offset;
            canvas.Text(lines[i], x, baseline, t.FontSize, t.Bold, t.Italic, t.FontFamily, t.ForeColor, t.FontName);
            if (t.Underline && width > 0)
                canvas.Line(x, baseline + Math.Max(0.5, t.FontSize * 0.09),
                    x + width, baseline + Math.Max(0.5, t.FontSize * 0.09), t.ForeColor);
        }
    }
    private static double TextInset(TextField field) =>
        field.BorderVisible ? field.BorderWidth : 0;

    private static double ContentWidth(TextField field) => Math.Max(0, field.Bounds.Width - 2 * TextInset(field));

    /// <summary>Advance per line in points; single shared metric used by all backends.</summary>
    public static double LineHeight(double fontSize) => fontSize * 1.25;
    /// <summary>Word-wrap using the exact supported typeface advance widths.</summary>
    public static IReadOnlyList<string> Wrap(TextField field, string text)
        => Wrap(field, text, new StandardHelveticaTextMetrics());

    /// <summary>Wrap a text value using the metrics of the selected output backend.</summary>
    public static IReadOnlyList<string> Wrap(TextField field, string text, ITextMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(metrics);
        var rows = new List<string>();
        foreach (var raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            if (!field.WordWrap)
            {
                rows.Add(field.LimitSize ? LimitToMeasuredWidth(field, raw, metrics) : raw);
                continue;
            }
            var current = "";
            var firstToken = true;
            foreach (var word in raw.Split(' ', StringSplitOptions.None))
            {
                // Checking current.Length here loses explicit leading spaces: after
                // an empty first token, the second separator is silently erased.
                // Preserve caller-authored indentation; word-wrap still discards
                // the separator at an automatically inserted line boundary.
                var pending = firstToken ? word : current + " " + word;
                firstToken = false;
                if (Width(field, pending, metrics) <= ContentWidth(field) + .001)
                    current = pending;
                else
                {
                    if (current.Length != 0) rows.Add(current);
                    current = "";
                    foreach (var c in word)
                    {
                        var candidate = current + c;
                        if (Width(field, candidate, metrics) > ContentWidth(field) + .001 && current.Length != 0)
                        {
                            rows.Add(current);
                            current = "";
                        }
                        if (Width(field, c.ToString(), metrics) > ContentWidth(field) + .001)
                            throw new InvalidOperationException($"Text field '{field.Name}' is narrower than a glyph.");
                        current += c;
                    }
                }
            }
            rows.Add(current);
        }
        return rows;
    }

    // Binary search over Unicode text-element boundaries prevents splitting surrogate pairs
    // or combining sequences. All measurements use the same output-neutral font metrics.
    private static string LimitToMeasuredWidth(TextField field, string text, ITextMetrics metrics)
    {
        var allowed = ContentWidth(field);
        if (text.Length == 0 || allowed <= 0) return "";
        if (Width(field, text, metrics) <= allowed + .001) return text;
        var starts = System.Globalization.StringInfo.ParseCombiningCharacters(text);
        var lo = 0; var hi = starts.Length;
        while (lo < hi)
        {
            var mid = lo + (hi - lo + 1) / 2;
            var end = mid == starts.Length ? text.Length : starts[mid];
            if (Width(field, text[..end], metrics) <= allowed + .001) lo = mid;
            else hi = mid - 1;
        }
        return lo == starts.Length ? text : text[..starts[lo]];
    }

    private static double Width(TextField field, string text, ITextMetrics metrics) =>
        field.FontName is null
            ? metrics.Width(text, field.FontSize, field.Bold, field.Italic, field.FontFamily)
            : metrics is IInstalledFontMetrics installed
                ? installed.InstalledWidth(text, field.FontSize, field.Bold, field.Italic, field.FontName)
                : throw new NotSupportedException($"Installed font '{field.FontName}' requires a compatible text metrics provider.");
}

/// <summary>Simple line field handler.</summary>
public sealed class LineFieldHandler : IFieldHandler
{
    /// <inheritdoc />
    public string TypeId => "line";
    /// <inheritdoc />
    public FieldMeasurement Measure(IReportField field, object? runtimeValue) => new(field.Bounds.Y + field.Bounds.Height);
    /// <inheritdoc />
    public void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas)
    {
        var b = field.Bounds;
        var line = (LineField)field;
        canvas.StyledLine(b.X, b.Y, b.X + b.Width, b.Y + b.Height,
            line.StrokeColor, line.StrokeWidth, line.Style);
    }
}

/// <summary>Simple rectangle field handler.</summary>
public sealed class RectangleFieldHandler : IFieldHandler
{
    /// <inheritdoc />
    public string TypeId => "rectangle";
    /// <inheritdoc />
    public FieldMeasurement Measure(IReportField field, object? runtimeValue) => new(field.Bounds.Y + field.Bounds.Height);
    /// <inheritdoc />
    public void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas)
    {
        var b = field.Bounds;
        var rectangle = (RectangleField)field;
        if (rectangle.BackColor is { } background)
            canvas.FillRectangle(b.X, b.Y, b.Width, b.Height, background);
        if (rectangle.BorderVisible)
            canvas.StyledRectangle(b.X, b.Y, b.Width, b.Height,
                rectangle.BorderColor, rectangle.BorderWidth, rectangle.BorderStyle);
    }
}

/// <summary>Optional picture handler; consumes only application-supplied encoded image values.</summary>
/// <remarks>Images are never read from a file or URI by the rendering core.</remarks>
public sealed class PictureFieldHandler : IFieldHandler
{
    /// <inheritdoc />
    public string TypeId => "picture";

    /// <inheritdoc />
    public FieldMeasurement Measure(IReportField field, object? runtimeValue)
    {
        var data = AsPicture(runtimeValue);
        var f = (PictureField)field;
        var b = f.Bounds;
        if (data is null || !f.AutoSizeImage) return new(b.Y + b.Height);
        // Match the original VB PictureBox AutoSize + twips scale on a 96-DPI
        // screen. Never resize the *definition*, and never decode a bitmap
        // merely to measure the composed report page.
        var (_, height) = NaturalSize(data);
        return new(b.Y + height);
    }

    /// <inheritdoc />
    public void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas)
    {
        var data = AsPicture(runtimeValue);
        if (data is null) return;
        var f = (PictureField)field;
        var b = f.Bounds;
        if (f.AutoSizeImage)
        {
            var (naturalWidth, naturalHeight) = NaturalSize(data);
            canvas.Picture(data, b.X, b.Y, naturalWidth, naturalHeight);
            return;
        }
        var (iw, ih) = PictureDimensions.Read(data);
        var (x, y, w, h) = (b.X, b.Y, b.Width, b.Height);
        if (f.Fit == PictureFit.Contain)
        {
            var scale = Math.Min(b.Width / iw, b.Height / ih);
            w = iw * scale;
            h = ih * scale;
            x += (b.Width - w) / 2;
            y += (b.Height - h) / 2;
        }
        canvas.Picture(data, x, y, w, h);
    }

    private static (double Width, double Height) NaturalSize(PictureData data)
    {
        var (pixelsWide, pixelsHigh) = PictureDimensions.Read(data);
        const double pointsPerPixel = 72.0 / 96.0;
        return (pixelsWide * pointsPerPixel, pixelsHigh * pointsPerPixel);
    }

    private static PictureData? AsPicture(object? value) => value switch
    {
        null => null,
        PictureData data => data,
        _ => throw new ArgumentException("Picture field requires PictureData or null. Supply image bytes explicitly.")
    };
}

/// <summary>Lightweight, strict image-header inspection without operating-system imaging APIs.</summary>
public static class PictureDimensions
{
    /// <summary>Get pixel dimensions of a supported JPEG or non-interlaced 8-bit RGB PNG.</summary>
    public static (int Width, int Height) Read(PictureData data)
    {
        var bytes = data.Content.Span;
        if (data.MediaType == "image/png")
        {
            if (bytes.Length < 33 || !bytes.Slice(0, 8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}) ||
                !bytes.Slice(12,4).SequenceEqual("IHDR"u8) || bytes[24] != 8 || bytes[25] != 2 || bytes[26] != 0 || bytes[27] != 0 || bytes[28] != 0)
                throw new NotSupportedException("Only non-interlaced 8-bit RGB PNG pictures are currently supported.");
            var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(16,4));
            var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.Slice(20,4));
            return Check(width, height);
        }
        if (data.MediaType == "image/jpeg")
        {
            if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8)
                throw new ArgumentException("Invalid JPEG signature.");
            var i = 2;
            while (i < bytes.Length - 1)
            {
                if (bytes[i++] != 0xFF) throw new ArgumentException("Invalid JPEG marker.");
                while (i < bytes.Length && bytes[i] == 0xFF) i++;
                if (i >= bytes.Length) break;
                var marker = bytes[i++];
                if (marker == 0xD9 || marker == 0xDA) break;
                if (marker is >= 0xD0 and <= 0xD7 or 0x01) continue;
                if (i + 2 > bytes.Length) break;
                var length = (bytes[i] << 8) | bytes[i+1];
                if (length < 2 || i + length > bytes.Length) throw new ArgumentException("Invalid JPEG segment size.");
                if (marker is 0xC0 or 0xC1 or 0xC2)
                {
                    if (length < 8 || bytes[i+2] != 8 || bytes[i+7] != 3)
                        throw new NotSupportedException("Only 8-bit RGB JPEG pictures are currently supported.");
                    return Check((bytes[i+5] << 8) | bytes[i+6], (bytes[i+3] << 8) | bytes[i+4]);
                }
                i += length;
            }
            throw new NotSupportedException("Unsupported JPEG encoding; expected 8-bit RGB SOF marker.");
        }
        throw new NotSupportedException($"Unsupported picture media type: {data.MediaType}");
    }

    private static (int Width, int Height) Check(int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 20_000_000)
            throw new ArgumentException("Picture dimensions are invalid or too large.");
        return (width, height);
    }
}
