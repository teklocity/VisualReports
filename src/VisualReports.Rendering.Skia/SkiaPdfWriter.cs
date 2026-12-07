using SkiaSharp;
using VisualReports.Engine;

namespace VisualReports.Rendering.Skia;

/// <summary>Provisional direct-PDF adapter for composed pages using installed, embeddable Skia fonts.</summary>
/// <remarks>
/// This is an optional rendering experiment, not the approved permanent PDF backend.
/// Font licensing and advanced shaping require review before distribution.
/// The caller retains ownership of the writable output stream.
/// </remarks>
public static class SkiaPdfWriter
{
    /// <summary>Write direct PDF using the same text metrics used during report composition.</summary>
    public static void Write(ComposedReport report, Stream output, SkiaTextMetrics textMetrics)
        => WriteCore(report, output, textMetrics, CancellationToken.None);

    /// <summary>Write Skia PDF with cooperative per-page cancellation.</summary>
    public static void Write(ComposedReport report, Stream output, SkiaTextMetrics textMetrics,
        CancellationToken cancellationToken)
        => WriteCore(report, output, textMetrics, cancellationToken);

    /// <summary>Write a PDF containing mixed standard and explicitly installed typefaces.</summary>
    /// <remarks>Installation, complex glyph shaping and font embedding rights remain execution-environment responsibilities.</remarks>
    public static void Write(ComposedReport report, Stream output, SkiaMixedTextMetrics textMetrics)
        => WriteCore(report, output, textMetrics, CancellationToken.None);

    /// <summary>Write mixed-font Skia PDF with cooperative per-page cancellation.</summary>
    public static void Write(ComposedReport report, Stream output, SkiaMixedTextMetrics textMetrics,
        CancellationToken cancellationToken)
        => WriteCore(report, output, textMetrics, cancellationToken);

    private static void WriteCore(ComposedReport report, Stream output, ISkiaFontSource textMetrics,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(textMetrics);
        if (!output.CanWrite) throw new ArgumentException("Output stream is not writable.", nameof(output));
        if (report.Pages.Count == 0) throw new ArgumentException("Report must contain pages.", nameof(report));

        // Validate every page before writing anything to the caller's stream.
        foreach (var page in report.Pages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SkiaPagePainter.Validate(page, textMetrics);
        }

        using var sink = new NonClosingStream(output);
        using var document = SKDocument.CreatePdf(sink);
        foreach (var page in report.Pages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var canvas = document.BeginPage((float)page.Width, (float)page.Height);
            try { SkiaPagePainter.Paint(page, canvas, textMetrics); }
            finally { document.EndPage(); }
        }
        cancellationToken.ThrowIfCancellationRequested();
        document.Close();
    }

    private sealed class NonClosingStream(Stream stream) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => stream.CanSeek;
        public override bool CanWrite => stream.CanWrite;
        public override long Length => stream.Length;
        public override long Position { get => stream.Position; set => stream.Position = value; }
        public override void Flush() => stream.Flush();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => stream.Seek(offset, origin);
        public override void SetLength(long value) => stream.SetLength(value);
        public override void Write(byte[] buffer, int offset, int count) => stream.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => stream.Write(buffer);
        protected override void Dispose(bool disposing) { if (disposing) stream.Flush(); base.Dispose(disposing); }
    }
}
