using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using VisualReports.Core;
using VisualReports.Engine;

namespace VisualReports.Preview.Avalonia;

/// <summary>A measured Standard-14 PDF-vs-Avalonia substitute-font width comparison.</summary>
/// <remarks>
/// Physical PDF advances are specified by the built-in PDF faces. The interactive
/// preview uses an operating-system substitute (Arial/Times New Roman/Courier New on
/// Windows, Liberation faces on Linux). This diagnostic reports the observed drift;
/// a successful measurement is NOT a claim of typographic parity or font licensing.
/// </remarks>
public static class StandardFontWidthAudit
{
    /// <summary>One measured text run, with the same font selection used by live preview.</summary>
    public sealed record Sample(StandardFontFamily Family, bool Bold, bool Italic,
        double SizePoints, string Text, string RequestedSubstitute,
        double PdfWidthPoints, double PreviewWidthDip)
    {
        /// <summary>Preview-minus-PDF distance in report coordinate units.</summary>
        public double DriftPoints => PreviewWidthDip - PdfWidthPoints;
        /// <summary>Magnitude of relative advance drift, as a percentage.</summary>
        public double AbsoluteDriftPercent => PdfWidthPoints == 0 ? 0 :
            Math.Abs(DriftPoints) * 100 / PdfWidthPoints;
    }

    /// <summary>
    /// Measure all twelve supported PDF faces at 10 and 16 points with four useful
    /// Latin/ASCII stress strings, using live PreviewPageCanvas text layout.
    /// </summary>
    public static IReadOnlyList<Sample> Measure()
    {
        string[] texts = ["AV To Wa", "WMWM Wide", "iiii 1111", "0123456789"];
        const double origin = 10;
        var styles = from family in Enum.GetValues<StandardFontFamily>()
                     from bold in new[] { false, true }
                     from italic in new[] { false, true }
                     from size in new[] { 10.0, 16.0 }
                     from value in texts
                     select (family, bold, italic, size, value);
        var all = styles.ToArray();
        var operations = all.Select((s, i) => (DrawOperation)new DrawText(
            s.value, origin, 30 + i * 32, s.size, s.bold, s.italic, s.family)).ToArray();
        var frame = PreviewPageCanvas.CreatePage(new ComposedPage(700, operations.Length * 32 + 50, operations));
        try
        {
            var canvas = frame.Child as Canvas ?? throw new InvalidOperationException("Preview page canvas missing.");
            var labels = canvas.Children.OfType<TextBlock>().ToArray();
            if (labels.Length != all.Length || labels.Length != 96)
                throw new InvalidOperationException($"Expected 96 actual laid-out text runs, found {labels.Length}.");
            var results = new List<Sample>(labels.Length);
            for (int i = 0; i < labels.Length; i++)
            {
                var (family, bold, italic, size, value) = all[i];
                var label = labels[i];
                // The page renderer has already Measure()d each label with an
                // unconstrained width for its PDF-baseline placement. TextLayout.Width
                // retains fractional advances that DesiredSize may round to integer DIPs.
                var width = label.TextLayout.Width;
                var pdfWidth = StandardPdfFontMetrics.Width(value, size, bold, italic, family);
                if (!double.IsFinite(width) || width <= 0 || !double.IsFinite(pdfWidth) || pdfWidth <= 0)
                    throw new InvalidOperationException($"Invalid {family} width: PDF {pdfWidth}, Avalonia {width}.");
                if (label.FontFeatures is null || !label.FontFeatures.Any(f => f.Tag == "kern" && f.Value == 0))
                    throw new InvalidOperationException($"Standard-14 preview did not disable platform kerning for {family}.");
                if (label.Text != value || label.FontSize != size ||
                    !Equals(label.FontFamily, PreviewPageCanvas.Font(family)))
                    throw new InvalidOperationException($"Preview text or font selection changed: {family}.");
                results.Add(new Sample(family, bold, italic, size, value,
                    label.FontFamily.Name, pdfWidth, width));
            }
            // Explicit installed-font reports use a different output path and
            // must not inherit the Standard-14 kerning restriction.
            var named = PreviewPageCanvas.CreatePage(new ComposedPage(120, 80,
                [new DrawText("AV To", 5, 30, 12, FontName: "Arial")]));
            try
            {
                var namedLabel = ((Canvas)named.Child!).Children.OfType<TextBlock>().Single();
                if (namedLabel.FontFeatures is not null && namedLabel.FontFeatures.Any(f => f.Tag == "kern" && f.Value == 0))
                    throw new InvalidOperationException("Installed-font preview incorrectly inherited PDF kerning restriction.");
            }
            finally { PreviewPageCanvas.DisposePage(named); }
            return results;
        }
        finally { PreviewPageCanvas.DisposePage(frame); }
    }

    /// <summary>Machine-readable tab-separated measurements, not a parity certification.</summary>
    public static string ToTsv(IReadOnlyList<Sample> samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        var text = new StringBuilder("Family\tBold\tItalic\tSizePoints\tSample\tRequestedSubstitute\tPdfWidthPoints\tPreviewWidthDip\tSignedDrift\tAbsoluteDriftPercent\n");
        foreach (var s in samples)
            text.Append(s.Family).Append('\t').Append(s.Bold).Append('\t').Append(s.Italic)
                .Append('\t').Append(s.SizePoints.ToString("0.##", CultureInfo.InvariantCulture))
                .Append('\t').Append(s.Text).Append('\t').Append(s.RequestedSubstitute)
                .Append('\t').Append(s.PdfWidthPoints.ToString("0.0000", CultureInfo.InvariantCulture))
                .Append('\t').Append(s.PreviewWidthDip.ToString("0.0000", CultureInfo.InvariantCulture))
                .Append('\t').Append(s.DriftPoints.ToString("+0.0000;-0.0000;0.0000", CultureInfo.InvariantCulture))
                .Append('\t').Append(s.AbsoluteDriftPercent.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
        return text.ToString();
    }
}
