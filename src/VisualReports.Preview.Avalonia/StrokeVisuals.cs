using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using VisualReports.Core;

namespace VisualReports.Preview.Avalonia;

/// <summary>Consistent preview and design-surface visuals for output-neutral strokes.</summary>
public static class StrokeVisuals
{
    /// <summary>Add a line with the same geometry as the PDF and Skia renderers.</summary>
    public static void AddLine(Canvas canvas, double x1, double y1, double x2, double y2,
        RgbColor color, double width, StrokeStyle style)
    {
        foreach (var segment in StrokeGeometry.Line(x1, y1, x2, y2, width, style))
        {
            var line = new Line
            {
                StartPoint = new Point(segment.X1, segment.Y1), EndPoint = new Point(segment.X2, segment.Y2),
                Stroke = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B)),
                StrokeThickness = width,
                StrokeLineCap = style == StrokeStyle.Dotted ? PenLineCap.Round : PenLineCap.Flat
            };
            if (style == StrokeStyle.Dashed) line.StrokeDashArray = new AvaloniaList<double> { 6, 3 };
            if (style == StrokeStyle.Dotted) line.StrokeDashArray = new AvaloniaList<double> { .01, 3 };
            if (style == StrokeStyle.DashDot) line.StrokeDashArray = new AvaloniaList<double> { 6, 2, .01, 2 };
            if (style == StrokeStyle.DashDotDot) line.StrokeDashArray = new AvaloniaList<double> { 6, 2, .01, 2, .01, 2 };
            canvas.Children.Add(line);
        }
    }

    /// <summary>Add an outline without inventing a border when the shape is configured as borderless.</summary>
    public static void AddRectangle(Canvas canvas, double x, double y, double width, double height,
        RgbColor color, double strokeWidth, StrokeStyle style)
    {
        if (style == StrokeStyle.Split)
        {
            foreach (var edge in StrokeGeometry.RectangleEdges(x, y, width, height))
                AddLine(canvas, edge.X1, edge.Y1, edge.X2, edge.Y2, color, strokeWidth, StrokeStyle.Split);
            return;
        }
        foreach (var box in StrokeGeometry.Rectangle(x, y, width, height, strokeWidth, style))
        {
            var rectangle = new Rectangle
            {
                Width = box.Width, Height = box.Height,
                Stroke = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B)),
                StrokeThickness = strokeWidth,
                StrokeLineCap = style == StrokeStyle.Dotted ? PenLineCap.Round : PenLineCap.Flat
            };
            if (style == StrokeStyle.Dashed) rectangle.StrokeDashArray = new AvaloniaList<double> { 6, 3 };
            if (style == StrokeStyle.Dotted) rectangle.StrokeDashArray = new AvaloniaList<double> { .01, 3 };
            if (style == StrokeStyle.DashDot) rectangle.StrokeDashArray = new AvaloniaList<double> { 6, 2, .01, 2 };
            if (style == StrokeStyle.DashDotDot) rectangle.StrokeDashArray = new AvaloniaList<double> { 6, 2, .01, 2, .01, 2 };
            Canvas.SetLeft(rectangle, box.X);
            Canvas.SetTop(rectangle, box.Y);
            canvas.Children.Add(rectangle);
        }
    }
}
