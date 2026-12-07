namespace VisualReports.Engine;

/// <summary>Output-neutral page drawing operation in top-left-origin physical points.</summary>
public abstract record DrawOperation;

/// <summary>Helvetica text draw instruction with baseline measured from top page edge.</summary>
/// <param name="Text">Text to draw, currently restricted to printable ASCII.</param>
/// <param name="X">Text left coordinate.</param>
/// <param name="BaselineY">Text baseline coordinate.</param>
/// <param name="FontSize">Text font size.</param>
/// <param name="Bold">Use Helvetica-Bold (or BoldOblique with Italic).</param>
/// <param name="Italic">Use the selected family italic (or bold italic with Bold).</param>
/// <param name="FontFamily">Supported standard PDF typeface family.</param>
/// <param name="ForeColor">Opaque foreground RGB color; black by default.</param>
/// <param name="FontName">Explicit installed font name, when backed by a capable renderer.</param>
/// <param name="RotationDegrees">Clockwise rotation in top-left-origin coordinates about the text baseline origin.</param>
public sealed record DrawText(string Text, double X, double BaselineY, double FontSize,
    bool Bold = false, bool Italic = false,
    VisualReports.Core.StandardFontFamily FontFamily = VisualReports.Core.StandardFontFamily.Helvetica,
    VisualReports.Core.RgbColor ForeColor = default, string? FontName = null, double RotationDegrees = 0) : DrawOperation;

/// <summary>Line draw instruction in points.</summary>
/// <param name="X1">Start X.</param>
/// <param name="Y1">Start Y.</param>
/// <param name="X2">End X.</param>
/// <param name="Y2">End Y.</param>
/// <param name="Color">Optional opaque stroke color, defaults to black.</param>
/// <param name="StrokeWidth">Stroke weight in points.</param>
/// <param name="Style">Output-neutral stroke style.</param>
public sealed record DrawLine(double X1, double Y1, double X2, double Y2,
    VisualReports.Core.RgbColor Color = default, double StrokeWidth = 1,
    VisualReports.Core.StrokeStyle Style = VisualReports.Core.StrokeStyle.Solid) : DrawOperation;

/// <summary>Unfilled rectangle draw instruction in points.</summary>
/// <param name="X">Left coordinate.</param>
/// <param name="Y">Top coordinate.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
/// <param name="BorderColor">Outline color.</param>
/// <param name="StrokeWidth">Outline weight in points.</param>
/// <param name="Style">Output-neutral border style.</param>
public sealed record DrawRectangle(double X, double Y, double Width, double Height,
    VisualReports.Core.RgbColor BorderColor = default, double StrokeWidth = 1,
    VisualReports.Core.StrokeStyle Style = VisualReports.Core.StrokeStyle.Solid) : DrawOperation;

/// <summary>Opaque, solid RGB rectangle used for bar charts and vector diagrams.</summary>
public sealed record DrawFilledRectangle(double X, double Y, double Width, double Height,
    VisualReports.Core.RgbColor Color) : DrawOperation;

/// <summary>Closed filled polygon; vertices remain in top-left-origin physical points.</summary>
public sealed record DrawFilledPolygon(IReadOnlyList<VisualReports.Core.VectorPoint> Vertices,
    VisualReports.Core.RgbColor Color) : DrawOperation;

/// <summary>Image drawing operation with immutable encoded runtime image content.</summary>
/// <param name="Data">Image bytes provided by the caller during execution.</param>
/// <param name="X">Image left position in physical points.</param>
/// <param name="Y">Image top position in physical points.</param>
/// <param name="Width">Image width in physical points.</param>
/// <param name="Height">Full image destination height in physical points.</param>
/// <param name="ClipY">Optional visible fragment top in page points when an image crosses a page.</param>
/// <param name="ClipHeight">Optional visible fragment height; full image coordinates stay unchanged.</param>
public sealed record DrawPicture(VisualReports.Core.PictureData Data,
    double X, double Y, double Width, double Height,
    double? ClipY = null, double? ClipHeight = null) : DrawOperation;

/// <summary>A fully composed page, immutable after report completion.</summary>
/// <param name="Width">Width in points.</param>
/// <param name="Height">Height in points.</param>
/// <param name="Operations">Ordered paint operations.</param>
public sealed record ComposedPage(double Width, double Height, IReadOnlyList<DrawOperation> Operations);

/// <summary>Immutable output of one developer-controlled report execution.</summary>
/// <param name="Pages">Composed pages including explicit section content.</param>
public sealed record ComposedReport(IReadOnlyList<ComposedPage> Pages);
