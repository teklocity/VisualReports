namespace VisualReports.Designer.Avalonia.Properties;

/// <summary>Conservative, descriptive PDF font classification, not an exporter success guarantee.</summary>
public static class PdfFontCompatibility
{
    /// <summary>Only the exact named families backed by Visual Reports' Standard 14 PDF writer
    /// are portable without font-file embedding. Arial and Times New Roman are not these names.</summary>
    public static bool IsStandard(string family) =>
        family.Equals("Helvetica", StringComparison.OrdinalIgnoreCase) ||
        family.Equals("Times", StringComparison.OrdinalIgnoreCase) ||
        family.Equals("Courier", StringComparison.OrdinalIgnoreCase);

    /// <summary>Display advisory status only when the developer enables compatibility hints.
    /// For a nonstandard font, actual PDF embedding depends on backend support, font availability,
    /// export settings and font licensing; none are inferred by the name alone.</summary>
    public static string Label(string family, bool showPdfStatus) =>
        !showPdfStatus ? family : IsStandard(family)
            ? $"{family}  (PDF standard)"
            : $"{family}  (PDF embedding required — not yet verified)";
}
