using VisualReports.Charts;
using VisualReports.Core;

namespace VisualReports.Engine;

/// <summary>Stateless, dependency-injected renderer of runtime chart values.</summary>
/// <remarks>Chart geometry is calculated by the separate VisualReports.Charts library.</remarks>
public sealed class ChartFieldHandler : IFieldHandler
{
    /// <inheritdoc />
    public string TypeId => "chart";
    /// <inheritdoc />
    public FieldMeasurement Measure(IReportField field, object? runtimeValue)
    {
        ArgumentNullException.ThrowIfNull(field);
        _ = Resolve(runtimeValue);
        var b = ((ChartField)field).Bounds;
        return new(b.Y + b.Height);
    }
    /// <inheritdoc />
    public void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas)
    {
        var data = Resolve(runtimeValue);
        if (data is null) return; // No implicit dataset or hidden fetch at design time.
        var chart = (ChartField)field;
        var primitives = data switch
        {
            ChartData single => ChartLayout.Plan(chart, single),
            ChartSeriesData multiple => ChartLayout.Plan(chart, multiple),
            _ => throw new ArgumentException("Unsupported runtime chart data.")
        };
        foreach (var shape in primitives)
        {
            switch (shape)
            {
                case ChartBar bar: canvas.FillRectangle(bar.X, bar.Y, bar.Width, bar.Height, bar.Color); break;
                case ChartSector sector: canvas.FillPolygon(sector.Vertices, sector.Color); break;
                case ChartStroke stroke: canvas.Line(stroke.X1, stroke.Y1, stroke.X2, stroke.Y2, stroke.Color); break;
                case ChartCaption caption:
                    if (caption.RotationDegrees == 0) canvas.Text(caption.Text, caption.X, caption.BaselineY, caption.Size);
                    else canvas.RotatedText(caption.Text, caption.X, caption.BaselineY, caption.Size, caption.RotationDegrees);
                    break;
                default: throw new NotSupportedException("Unsupported chart layout primitive.");
            }
        }
    }
    private static object? Resolve(object? value) => value switch
    {
        null => null,
        ChartData data => data,
        ChartSeriesData data => data,
        _ => throw new ArgumentException("Chart field requires ChartData, ChartSeriesData, or null; data ownership remains with the application.")
    };
}
