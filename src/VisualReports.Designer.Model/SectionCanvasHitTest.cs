using VisualReports.Core;

namespace VisualReports.Designer.Model;

/// <summary>Maps a physical designer canvas point to the section represented by its header or body.</summary>
/// <remarks>Field handles and section-size dividers are separately handled gestures; a gap does not select a section.
/// This utility has no Avalonia dependency and cannot mutate report definitions.</remarks>
public static class SectionCanvasHitTest
{
    /// <summary>Returns the name of the section whose full-width header or empty body contains this point.</summary>
    public static string? Find(IReadOnlyList<SectionDefinition> sections, double x, double y,
        double printableWidth, double canvasLeft, double canvasTop, double headerHeight, double dividerGap)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || printableWidth <= 0 ||
            x < canvasLeft || x > canvasLeft + printableWidth || y < canvasTop) return null;
        var top = canvasTop;
        foreach (var section in sections)
        {
            if (y >= top && y < top + headerHeight + section.Height)
                return section.Name;
            top += headerHeight + section.Height + dividerGap;
        }
        return null;
    }
}
