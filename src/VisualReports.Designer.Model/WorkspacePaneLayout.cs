namespace VisualReports.Designer.Model;

/// <summary>
/// Fits persisted, user-selected sidebar widths into the actual window viewport.
/// A narrower window temporarily compresses the panes rather than allowing the
/// Properties panel to disappear offscreen; preferred widths remain unchanged.
/// </summary>
public static class WorkspacePaneLayout
{
    /// <summary>Fixed widths used by the workspace grid, in logical Avalonia pixels.</summary>
    public const double OutlineMinimum = 175;
    /// <summary>Minimum width of the report editing viewport.</summary>
    public const double CanvasMinimum = 340;
    /// <summary>Minimum width of the Properties inspector.</summary>
    public const double InspectorMinimum = 255;
    /// <summary>Total horizontal width of the two six-pixel GridSplitters.</summary>
    public const double SplitterWidth = 12;
    /// <summary>Horizontal margins of the workspace grid.</summary>
    public const double OuterMargins = 16;

    /// <summary>
    /// Return widths that keep the canvas and Properties inspector visible.
    /// Widths are reduced proportionally only by their space above each minimum.
    /// </summary>
    /// <remarks>
    /// For a viewport smaller than the 798-pixel structural minimum, returns
    /// pane minima. The desktop Window enforces a 960-pixel outer minimum.
    /// </remarks>
    public static (double Outline, double Inspector) Fit(double outline, double inspector, double viewportWidth)
    {
        outline = double.IsFinite(outline) ? Math.Clamp(outline, OutlineMinimum, 410) : 219;
        inspector = double.IsFinite(inspector) ? Math.Clamp(inspector, InspectorMinimum, 540) : 330;
        if (!double.IsFinite(viewportWidth) || viewportWidth <= 0) return (outline, inspector);

        var available = Math.Max(0, viewportWidth - OuterMargins - SplitterWidth - CanvasMinimum);
        var excess = Math.Max(0, available - OutlineMinimum - InspectorMinimum);
        var requestedOutline = outline - OutlineMinimum;
        var requestedInspector = inspector - InspectorMinimum;
        var requestedExcess = requestedOutline + requestedInspector;
        if (requestedExcess <= excess || requestedExcess <= 0) return (outline, inspector);

        var ratio = excess / requestedExcess;
        return (OutlineMinimum + requestedOutline * ratio,
            InspectorMinimum + requestedInspector * ratio);
    }
}
