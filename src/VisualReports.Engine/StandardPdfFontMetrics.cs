using VisualReports.Core;

namespace VisualReports.Engine;

/// <summary>Exact printable-ASCII Standard 14 PDF font advances for Helvetica, Times and Courier.</summary>
/// <remarks>Widths in units per 1000 em, independent of OS font installation.</remarks>
public static class StandardPdfFontMetrics
{
    private static readonly int[] TimesRegular = [
        250, 333, 408, 500, 500, 833, 778, 180, 333, 333, 500, 564, 250, 333, 250, 278,
        500, 500, 500, 500, 500, 500, 500, 500, 500, 500, 278, 278, 564, 564, 564, 444,
        921, 722, 667, 667, 722, 611, 556, 722, 722, 333, 389, 722, 611, 889, 722, 722,
        556, 722, 667, 556, 611, 722, 722, 944, 722, 722, 611, 333, 278, 333, 469, 500,
        333, 444, 500, 444, 500, 444, 333, 500, 500, 278, 278, 500, 278, 778, 500, 500,
        500, 500, 333, 389, 278, 500, 500, 722, 500, 500, 444, 480, 200, 480, 541
    ];
    private static readonly int[] TimesBold = [
        250, 333, 555, 500, 500, 1000, 833, 278, 333, 333, 500, 570, 250, 333, 250, 278,
        500, 500, 500, 500, 500, 500, 500, 500, 500, 500, 333, 333, 570, 570, 570, 500,
        930, 722, 667, 722, 722, 667, 611, 778, 778, 389, 500, 778, 667, 944, 722, 778,
        611, 778, 722, 556, 667, 722, 722, 1000, 722, 722, 667, 333, 278, 333, 581, 500,
        333, 500, 556, 444, 556, 444, 333, 500, 556, 278, 333, 556, 278, 833, 556, 500,
        556, 556, 444, 389, 333, 556, 500, 722, 500, 500, 444, 394, 220, 394, 520
    ];
    private static readonly int[] TimesItalic = [
        250, 333, 420, 500, 500, 833, 778, 214, 333, 333, 500, 675, 250, 333, 250, 278,
        500, 500, 500, 500, 500, 500, 500, 500, 500, 500, 333, 333, 675, 675, 675, 500,
        920, 611, 611, 667, 722, 611, 611, 722, 722, 333, 444, 667, 556, 833, 667, 722,
        611, 722, 611, 500, 556, 722, 611, 833, 611, 556, 556, 389, 278, 389, 422, 500,
        333, 500, 500, 444, 500, 444, 278, 500, 500, 278, 278, 444, 278, 722, 500, 500,
        500, 500, 389, 389, 278, 500, 444, 667, 444, 444, 389, 400, 275, 400, 541
    ];
    private static readonly int[] TimesBoldItalic = [
        250, 389, 555, 500, 500, 833, 778, 278, 333, 333, 500, 570, 250, 333, 250, 278,
        500, 500, 500, 500, 500, 500, 500, 500, 500, 500, 333, 333, 570, 570, 570, 500,
        832, 667, 667, 667, 722, 667, 667, 722, 778, 389, 500, 667, 611, 889, 722, 722,
        611, 722, 667, 556, 611, 722, 667, 889, 667, 611, 611, 333, 278, 333, 570, 500,
        333, 500, 500, 444, 500, 444, 333, 500, 556, 278, 278, 500, 278, 778, 556, 500,
        500, 500, 389, 389, 278, 556, 444, 667, 500, 444, 389, 348, 220, 348, 570
    ];
    /// <summary>Measure a supported Standard 14 font run in physical points.</summary>
    public static double Width(string text, double size, bool bold = false, bool italic = false,
        StandardFontFamily family = StandardFontFamily.Helvetica)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Enum.IsDefined(family)) throw new ArgumentOutOfRangeException(nameof(family));
        if (!double.IsFinite(size) || size <= 0) throw new ArgumentOutOfRangeException(nameof(size));
        if (family == StandardFontFamily.Helvetica) return HelveticaMetrics.Width(text, size, bold, italic);
        if (family == StandardFontFamily.Courier)
        {
            foreach (char c in text) if (c < 32 || c > 126) throw new NotSupportedException("Standard PDF text supports printable ASCII only.");
            return text.Length * 600 * size / 1000.0;
        }
        int[] widths = bold ? (italic ? TimesBoldItalic : TimesBold) : (italic ? TimesItalic : TimesRegular);
        double total = 0;
        foreach (char c in text)
        {
            if (c < 32 || c > 126) throw new NotSupportedException("Standard PDF text supports printable ASCII only.");
            total += widths[c - 32];
        }
        return total * size / 1000.0;
    }
}
