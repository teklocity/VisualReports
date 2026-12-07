using System.Globalization;
using System.Buffers.Binary;
using System.Security.Cryptography;
using VisualReports.Core;
using System.Text;
using VisualReports.Engine;

namespace VisualReports.Pdf;

/// <summary>Direct, dependency-free PDF 1.4 emitter for the foundation's supported vector operations.</summary>
/// <remarks>
/// Experimental subset: Standard-14 printable ASCII text, vector shapes, RGB PNG/JPEG and charts.
/// No EMF intermediate; not yet production-grade typography or PDF/A.
/// </remarks>
public static class PdfWriter
{
    /// <summary>Write a composed report to a caller-provided writable output stream, including non-seekable streams.</summary>
    /// <exception cref="NotSupportedException">Unsupported operations, character sets or fonts.</exception>
    public static void Write(ComposedReport report, Stream output)
        => Write(report, output, CancellationToken.None);

    /// <summary>Write with cooperative cancellation between pages, operations and serialized objects.</summary>
    /// <remarks>Callers must preserve their destination if cancellation occurs after partial stream output;
    /// use <see cref="LocalAtomicFile"/> for transactional local file replacement.</remarks>
    public static void Write(ComposedReport report, Stream output, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite) throw new ArgumentException("Output stream is not writable.");
        if (report.Pages.Count == 0) throw new ArgumentException("Cannot serialize a report with no pages.");
        // Store lightweight object producers rather than every encoded page and image.
        // All content is preflighted before the destination receives any bytes, then
        // encoded again one object at a time. This trades encoding CPU for bounded
        // transient writer memory (the caller's ComposedReport is still in memory).
        var objects = new List<Func<byte[]>>();
        int Add(string s)
        {
            var encoded = Encoding.ASCII.GetBytes(s);
            objects.Add(() => encoded);
            return objects.Count;
        }
        int AddDeferred(Func<byte[]> encode)
        {
            objects.Add(encode);
            return objects.Count;
        }
        var catalog = Add("<< /Type /Catalog /Pages 2 0 R >>");
        var pages = Add("");
        var regular = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        var bold = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        var oblique = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Oblique /Encoding /WinAnsiEncoding >>");
        var boldOblique = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-BoldOblique /Encoding /WinAnsiEncoding >>");
        // Standard PDF Type1 families: four faces each, fixed resource names.
        var timesRegular = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Times-Roman /Encoding /WinAnsiEncoding >>");
        var timesBold = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Times-Bold /Encoding /WinAnsiEncoding >>");
        var timesItalic = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Times-Italic /Encoding /WinAnsiEncoding >>");
        var timesBoldItalic = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Times-BoldItalic /Encoding /WinAnsiEncoding >>");
        var courierRegular = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>");
        var courierBold = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Courier-Bold /Encoding /WinAnsiEncoding >>");
        var courierOblique = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Courier-Oblique /Encoding /WinAnsiEncoding >>");
        var courierBoldOblique = Add("<< /Type /Font /Subtype /Type1 /BaseFont /Courier-BoldOblique /Encoding /WinAnsiEncoding >>");
        var fontResources = $"/F1 {regular} 0 R /F2 {bold} 0 R /F3 {oblique} 0 R /F4 {boldOblique} 0 R " +
            $"/F5 {timesRegular} 0 R /F6 {timesBold} 0 R /F7 {timesItalic} 0 R /F8 {timesBoldItalic} 0 R " +
            $"/F9 {courierRegular} 0 R /F10 {courierBold} 0 R /F11 {courierOblique} 0 R /F12 {courierBoldOblique} 0 R";
        var pageRefs = new List<int>();
        // Deduplicate image objects by content hash without retaining PictureData
        // references; disk-backed sources can release each page between passes.
        var pictureObjects = new Dictionary<string, int>(StringComparer.Ordinal);
        (byte[] Content, List<(string Name, int Reference)> Images) EncodePage(
            ComposedPage page, bool preflight, int pageIndex)
        {
            var commands = new StringBuilder();
            var images = new List<(string Name, int Reference)>();
            for (int operationIndex = 0; operationIndex < page.Operations.Count; operationIndex++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var op = page.Operations[operationIndex];
                switch (op)
                {
                    case DrawText t:
                        if (t.FontName is not null)
                            throw new NotSupportedException($"Installed font '{t.FontName}' cannot be represented by the Standard-14 PDF backend. Select a font-aware PDF exporter.");
                        _ = StandardPdfFontMetrics.Width(t.Text, t.FontSize, t.Bold, t.Italic, t.FontFamily);
                        var faceOffset = t.FontFamily switch
                        {
                            StandardFontFamily.Helvetica => 0,
                            StandardFontFamily.Times => 4,
                            StandardFontFamily.Courier => 8,
                            _ => throw new NotSupportedException($"Unsupported font family {t.FontFamily}.")
                        };
                        var face = "F" + (faceOffset + (t.Bold ? (t.Italic ? 4 : 2) : (t.Italic ? 3 : 1)))
                            .ToString(CultureInfo.InvariantCulture);
                        if (!double.IsFinite(t.RotationDegrees) || Math.Abs(t.RotationDegrees) > 360)
                            throw new ArgumentException("Invalid text rotation angle.");
                        // Screen coordinates are top-left, positive angle clockwise. PDF is bottom-left:
                        // its text matrix uses a negative mathematical angle for equivalent geometry.
                        var theta = t.RotationDegrees * Math.PI / 180.0;
                        var cosine = Math.Abs(Math.Cos(theta)) < 1e-12 ? 0 : Math.Cos(theta);
                        var sine = Math.Abs(Math.Sin(theta)) < 1e-12 ? 0 : Math.Sin(theta);
                        commands.Append("q ").Append(Color(t.ForeColor)).Append(" rg BT /").Append(face).Append(' ').Append(Num(t.FontSize)).Append(" Tf ")
                            .Append(Num(cosine)).Append(' ').Append(Num(-sine)).Append(' ')
                            .Append(Num(sine)).Append(' ').Append(Num(cosine)).Append(' ')
                            .Append(Num(t.X)).Append(' ').Append(Num(page.Height - t.BaselineY))
                            .Append(" Tm (").Append(Escape(t.Text)).Append(") Tj ET Q\n");
                        break;
                    case DrawLine l:
                        if (l.Style == StrokeStyle.Solid && l.StrokeWidth == 1)
                            commands.Append("q ").Append(Color(l.Color)).Append(" RG ")
                                .Append(Num(l.X1)).Append(' ').Append(Num(page.Height - l.Y1)).Append(" m ")
                                .Append(Num(l.X2)).Append(' ').Append(Num(page.Height - l.Y2)).Append(" l S Q\n");
                        else AppendStyledLine(commands, l, page.Height);
                        break;
                    case DrawRectangle r:
                        if (r.Style == StrokeStyle.Solid && r.StrokeWidth == 1 && r.BorderColor == RgbColor.Black)
                            commands.Append(Num(r.X)).Append(' ').Append(Num(page.Height - r.Y - r.Height)).Append(' ')
                                .Append(Num(r.Width)).Append(' ').Append(Num(r.Height)).Append(" re S\n");
                        else AppendStyledRectangle(commands, r, page.Height);
                        break;
                    case DrawFilledRectangle fill:
                        commands.Append("q ").Append(Color(fill.Color)).Append(" rg ")
                            .Append(Num(fill.X)).Append(' ').Append(Num(page.Height - fill.Y - fill.Height))
                            .Append(' ').Append(Num(fill.Width)).Append(' ').Append(Num(fill.Height)).Append(" re f Q\n");
                        break;
                    case DrawFilledPolygon polygon:
                        if (polygon.Vertices.Count < 3) throw new ArgumentException("Filled polygon needs three vertices.");
                        commands.Append("q ").Append(Color(polygon.Color)).Append(" rg ");
                        commands.Append(Num(polygon.Vertices[0].X)).Append(' ')
                            .Append(Num(page.Height - polygon.Vertices[0].Y)).Append(" m ");
                        foreach (var pt in polygon.Vertices.Skip(1))
                            commands.Append(Num(pt.X)).Append(' ').Append(Num(page.Height - pt.Y)).Append(" l ");
                        commands.Append("h f Q\n");
                        break;
                    case DrawPicture pic:
                        var imgName = "Im" + (images.Count + 1).ToString(CultureInfo.InvariantCulture);
                        var imageKey = pic.Data.MediaType + ":" + Convert.ToHexString(SHA256.HashData(pic.Data.Content.Span));
                        if (!pictureObjects.TryGetValue(imageKey, out var imageRef))
                        {
                            if (!preflight)
                                throw new InvalidOperationException("Picture object map changed after PDF preflight.");
                            // Validate and discard the encoded XObject before opening the
                            // caller's stream. Retain only the immutable input image.
                            _ = PictureObject(pic.Data);
                            // Capture indices, not PictureData. With a disk-backed page list,
                            // retaining every image closure would defeat bounded memory.
                            var capturedPage = pageIndex;
                            var capturedOperation = operationIndex;
                            imageRef = AddDeferred(() => PictureObject(
                                ((DrawPicture)report.Pages[capturedPage].Operations[capturedOperation]).Data));
                            pictureObjects.Add(imageKey, imageRef);
                        }
                        images.Add((imgName, imageRef));
                        if (pic.ClipY.HasValue != pic.ClipHeight.HasValue)
                            throw new ArgumentException("Picture crop requires both ClipY and ClipHeight.");
                        commands.Append("q ");
                        if (pic.ClipY is { } clipY && pic.ClipHeight is { } clipHeight)
                        {
                            if (clipHeight <= 0) throw new ArgumentException("Picture crop height must be positive.");
                            commands.Append(Num(pic.X)).Append(' ')
                                .Append(Num(page.Height - clipY - clipHeight)).Append(' ')
                                .Append(Num(pic.Width)).Append(' ').Append(Num(clipHeight))
                                .Append(" re W n ");
                        }
                        commands.Append(Num(pic.Width)).Append(" 0 0 ").Append(Num(pic.Height))
                            .Append(' ').Append(Num(pic.X)).Append(' ').Append(Num(page.Height - pic.Y - pic.Height))
                            .Append(" cm /").Append(imgName).Append(" Do Q\n");
                        break;
                    default: throw new NotSupportedException($"Unsupported PDF draw operation: {op.GetType().Name}");
                }
            }
            var content = Encoding.ASCII.GetBytes(commands.ToString());
            var header = Encoding.ASCII.GetBytes($"<< /Length {content.Length} >>\nstream\n");
            var suffix = Encoding.ASCII.GetBytes("endstream");
            var streamBytes = new byte[header.Length + content.Length + suffix.Length];
            Buffer.BlockCopy(header, 0, streamBytes, 0, header.Length);
            Buffer.BlockCopy(content, 0, streamBytes, header.Length, content.Length);
            Buffer.BlockCopy(suffix, 0, streamBytes, header.Length + content.Length, suffix.Length);
            return (streamBytes, images);
        }
        for (int pageIndex = 0; pageIndex < report.Pages.Count; pageIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = report.Pages[pageIndex];
            // Preflight ALL pages, including unsupported fonts/images, without
            // retaining their content streams. The destination stays untouched
            // until the last page has passed validation.
            var (_, images) = EncodePage(page, preflight: true, pageIndex);
            var capturedPage = pageIndex;
            var contentRef = AddDeferred(() => EncodePage(report.Pages[capturedPage],
                preflight: false, capturedPage).Content);
            var xObjects = string.Join(" ", images.Select(img => $"/{img.Name} {img.Reference} 0 R"));
            var pageRef = Add($"<< /Type /Page /Parent {pages} 0 R /MediaBox [0 0 {Num(page.Width)} {Num(page.Height)}] /Resources << /Font << {fontResources} >> /XObject << {xObjects} >> >> /Contents {contentRef} 0 R >>");
            pageRefs.Add(pageRef);
        }
        var pagesBytes = Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(" ", pageRefs.Select(x => $"{x} 0 R"))}] /Count {pageRefs.Count} >>");
        objects[pages - 1] = () => pagesBytes;
        // Preflight has completed before the destination is touched. Serialize
        // only one content/image object at a time, using our own byte offsets.
        // The caller's report and picture payloads still reside in memory.
        long written = 0;
        void PutBytes(byte[] bytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            output.Write(bytes);
            written += bytes.Length;
        }
        void Put(string value) => PutBytes(Encoding.ASCII.GetBytes(value));
        Put("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        for (var i = 0; i < objects.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            offsets.Add(written);
            Put($"{i + 1} 0 obj\n");
            PutBytes(objects[i]());
            Put("\nendobj\n");
        }
        var xref = written;
        Put($"xref\n0 {objects.Count + 1}\n0000000000 65535 f \n");
        foreach (var off in offsets.Skip(1)) Put($"{off:0000000000} 00000 n \n");
        Put($"trailer\n<< /Size {objects.Count + 1} /Root {catalog} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
    }
    /// <summary>Generate a PDF as a byte array.</summary>
    public static byte[] ToBytes(ComposedReport report)
    {
        using var ms = new MemoryStream();
        Write(report, ms);
        return ms.ToArray();
    }
    /// <summary>Encode an RGB PNG or JPEG as a native PDF image XObject without an EMF pass.</summary>
    private static byte[] PictureObject(PictureData data)
    {
        var (width, height) = PictureDimensions.Read(data);
        byte[] compressed;
        string encoding;
        if (data.MediaType == "image/jpeg")
        {
            compressed = data.Content.ToArray();
            encoding = "/Filter /DCTDecode";
        }
        else
        {
            var src = data.Content.Span;
            using var image = new MemoryStream();
            var pos = 8;
            var ended = false;
            while (pos + 12 <= src.Length)
            {
                var len = BinaryPrimitives.ReadInt32BigEndian(src.Slice(pos, 4));
                if (len < 0 || len > 16 * 1024 * 1024 || pos + 12L + len > src.Length)
                    throw new ArgumentException("Malformed PNG chunk size.");
                var type = src.Slice(pos + 4, 4);
                var payload = src.Slice(pos + 8, len);
                var crc = BinaryPrimitives.ReadUInt32BigEndian(src.Slice(pos + 8 + len, 4));
                if (Crc32(src.Slice(pos + 4, len + 4)) != crc)
                    throw new ArgumentException("PNG CRC mismatch.");
                if (type.SequenceEqual("IDAT"u8)) image.Write(payload);
                if (type.SequenceEqual("IEND"u8)) { ended = true; break; }
                pos += len + 12;
            }
            if (!ended || image.Length == 0) throw new ArgumentException("PNG is missing IDAT or IEND.");
            compressed = image.ToArray();
            encoding = $"/Filter /FlateDecode /DecodeParms << /Predictor 15 /Columns {width} /Colors 3 /BitsPerComponent 8 >>";
        }
        using var dataStream = new MemoryStream();
        var header = Encoding.ASCII.GetBytes(
            $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 {encoding} /Length {compressed.Length} >>\nstream\n");
        dataStream.Write(header);
        dataStream.Write(compressed);
        dataStream.Write(Encoding.ASCII.GetBytes("\nendstream"));
        return dataStream.ToArray();
    }
    private static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var value in bytes)
        {
            crc ^= value;
            for (var b = 0; b < 8; b++)
                crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xEDB88320u : 0);
        }
        return ~crc;
    }
    private static void RequireStroke(double width, StrokeStyle style)
    {
        if (!double.IsFinite(width) || width < .25 || width > 32 || !Enum.IsDefined(style))
            throw new ArgumentException("Invalid drawing stroke width or style.");
    }

    private static void AppendPen(StringBuilder commands, RgbColor color, double width, StrokeStyle style)
    {
        RequireStroke(width, style);
        commands.Append("q ").Append(Color(color)).Append(" RG ").Append(Num(width)).Append(" w ");
        if (style == StrokeStyle.Dashed)
            commands.Append('[').Append(Num(width * 6)).Append(' ').Append(Num(width * 3)).Append("] 0 d ");
        else if (style == StrokeStyle.Dotted)
            commands.Append("1 J [0.01 ").Append(Num(width * 3)).Append("] 0 d ");
        else if (style == StrokeStyle.DashDot)
            commands.Append('[').Append(Num(width * 6)).Append(' ').Append(Num(width * 2))
                .Append(" 0.01 ").Append(Num(width * 2)).Append("] 0 d ");
        else if (style == StrokeStyle.DashDotDot)
            commands.Append('[').Append(Num(width * 6)).Append(' ').Append(Num(width * 2))
                .Append(" 0.01 ").Append(Num(width * 2)).Append(" 0.01 ").Append(Num(width * 2)).Append("] 0 d ");
    }

    private static void AppendStyledLine(StringBuilder commands, DrawLine line, double pageHeight)
    {
        AppendPen(commands, line.Color, line.StrokeWidth, line.Style);
        foreach (var segment in StrokeGeometry.Line(line.X1, line.Y1, line.X2, line.Y2,
            line.StrokeWidth, line.Style))
            commands.Append(Num(segment.X1)).Append(' ').Append(Num(pageHeight - segment.Y1)).Append(" m ")
                .Append(Num(segment.X2)).Append(' ').Append(Num(pageHeight - segment.Y2)).Append(" l ");
        commands.Append("S Q\n");
    }

    private static void AppendStyledRectangle(StringBuilder commands, DrawRectangle rectangle, double pageHeight)
    {
        AppendPen(commands, rectangle.BorderColor, rectangle.StrokeWidth, rectangle.Style);
        if (rectangle.Style == StrokeStyle.Split)
        {
            foreach (var edge in StrokeGeometry.RectangleEdges(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height))
                foreach (var segment in StrokeGeometry.Line(edge.X1, edge.Y1, edge.X2, edge.Y2,
                    rectangle.StrokeWidth, StrokeStyle.Split))
                    commands.Append(Num(segment.X1)).Append(' ').Append(Num(pageHeight - segment.Y1)).Append(" m ")
                        .Append(Num(segment.X2)).Append(' ').Append(Num(pageHeight - segment.Y2)).Append(" l ");
        }
        else
        {
            foreach (var box in StrokeGeometry.Rectangle(rectangle.X, rectangle.Y,
                rectangle.Width, rectangle.Height, rectangle.StrokeWidth, rectangle.Style))
                commands.Append(Num(box.X)).Append(' ').Append(Num(pageHeight - box.Y - box.Height)).Append(' ')
                    .Append(Num(box.Width)).Append(' ').Append(Num(box.Height)).Append(" re ");
        }
        commands.Append("S Q\n");
    }

    private static string Color(RgbColor color) =>
        (color.R / 255.0).ToString("0.####", CultureInfo.InvariantCulture) + " " +
        (color.G / 255.0).ToString("0.####", CultureInfo.InvariantCulture) + " " +
        (color.B / 255.0).ToString("0.####", CultureInfo.InvariantCulture);
    private static string Num(double d)
    {
        if (!double.IsFinite(d)) throw new ArgumentException("Non-finite PDF coordinate.");
        return d.ToString("0.###", CultureInfo.InvariantCulture);
    }
    private static string Escape(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
}
