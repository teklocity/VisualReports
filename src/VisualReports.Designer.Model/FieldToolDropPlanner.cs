using VisualReports.Core;

namespace VisualReports.Designer.Model;

/// <summary>Validates and places a built-in toolbox field on the section body underneath a canvas drop.</summary>
/// <remarks>
/// Canvas coordinates and field positions use physical design points (before the viewport zoom transform).
/// This planner does not modify a document. The caller must still commit through DesignerDocument so
/// the standard report validator, one-step Undo, and field identity rules remain authoritative.
/// </remarks>
public static class FieldToolDropPlanner
{
    /// <summary>An eligible drop target and the field's default preview rectangle in section-local points.</summary>
    public readonly record struct Placement(string Section, double X, double Y, double Width, double Height);

    /// <summary>Locate a section BODY and keep the complete new field within the content width and section height.</summary>
    /// <returns>Null for margins, rulers, section headers, gaps, unknown tools, and insufficient space.</returns>
    public static Placement? Plan(ReportDefinition report, string type,
        double canvasX, double canvasY, double canvasLeft, double canvasTop,
        double headerHeight, double sectionGap, bool snap = false, double snapStep = 9)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (!double.IsFinite(canvasX) || !double.IsFinite(canvasY) ||
            !double.IsFinite(canvasLeft) || !double.IsFinite(canvasTop) ||
            !double.IsFinite(headerHeight) || !double.IsFinite(sectionGap) ||
            !double.IsFinite(snapStep) || (snap && snapStep <= 0)) return null;

        var printable = report.Page.Width - report.Page.MarginLeft - report.Page.MarginRight;
        if (canvasX < canvasLeft || canvasX > canvasLeft + printable) return null;
        var top = canvasTop;
        foreach (var section in report.Sections)
        {
            var bodyTop = top + headerHeight;
            if (canvasY >= bodyTop && canvasY <= bodyTop + section.Height)
            {
                var width = type switch
                {
                    "text" => 168, "line" => 144, "rectangle" => 144,
                    "picture" => 144, "chart" => 240, _ => 0
                };
                var height = type switch
                {
                    "text" => 24, "line" => 0, "rectangle" => 36,
                    "picture" => Math.Min(108, section.Height - 1),
                    "chart" when section.Height >= 88 => Math.Min(110, section.Height - 3),
                    _ => -1
                };
                if (width <= 0 || width > printable || height < 0 ||
                    height > section.Height || (type == "picture" && height <= 0)) return null;

                // Place the field's top-left at the cursor. Near the right/bottom edge, move
                // the rectangle inward instead of inserting an out-of-bounds definition.
                var maxX = Math.Max(0, printable - width);
                var clearance = type switch { "picture" or "line" => 1, "chart" => 3, _ => 0 };
                var maxY = Math.Max(0, section.Height - height - clearance);
                var x = Math.Clamp(canvasX - canvasLeft, 0, maxX);
                var y = Math.Clamp(canvasY - bodyTop, 0, maxY);
                if (snap)
                {
                    x = Math.Clamp(Math.Round(x / snapStep, MidpointRounding.AwayFromZero) * snapStep, 0, maxX);
                    y = Math.Clamp(Math.Round(y / snapStep, MidpointRounding.AwayFromZero) * snapStep, 0, maxY);
                }
                return new Placement(section.Name, x, y, width, height);
            }
            top = bodyTop + section.Height + sectionGap;
        }
        return null;
    }
}
