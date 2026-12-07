using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;

// Custom fields can be registered without editing the reporting engine.
// IMPORTANT: this field is an IN-MEMORY extension only; the provisional JSON
// definition codec does not yet support custom type serializers.
var report = new ReportDefinition("Custom field example", new PageSettings(),
[
    new SectionDefinition("Content", 82,
    [new TextField("Title", new FieldBounds(0, 0, 450, 26), 18, "CUSTOM FIELD EXAMPLE", Bold: true),
     new AccentRuleField("Accent", new FieldBounds(0, 40, 440, 10))])
]);
// The same registry supports framework fields and independently-authored handlers.
var registry = new FieldHandlerRegistry([new TextFieldHandler(), new AccentRuleHandler()]);
var execution = new ReportExecution(report, registry);
execution.PrintSection("Content");
var composed = execution.Finish();
var output = args.Length > 0 ? args[0] : "CustomField.pdf";
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
using (var stream = File.Create(output))
    PdfWriter.Write(composed, stream);
Console.WriteLine($"Created {Path.GetFullPath(output)} ({composed.Pages.Count} page(s))");

/// <summary>A custom report field definition, independent of Avalonia, PDF and DI containers.</summary>
public sealed record AccentRuleField(string Name, FieldBounds Bounds) : IReportField
{
    /// <inheritdoc />
    public string TypeId => "example.accent-rule";
}

/// <summary>A stateless field handler; injected through <see cref="FieldHandlerRegistry"/>.</summary>
public sealed class AccentRuleHandler : IFieldHandler
{
    /// <inheritdoc />
    public string TypeId => "example.accent-rule";
    /// <inheritdoc />
    public FieldMeasurement Measure(IReportField field, object? runtimeValue)
        => new(field.Bounds.Y + field.Bounds.Height);
    /// <inheritdoc />
    public void Draw(IReportField field, object? runtimeValue, IFieldCanvas canvas)
    {
        var b = field.Bounds;
        canvas.Line(b.X, b.Y, b.X + b.Width, b.Y);
        canvas.Line(b.X, b.Y + 4, b.X + b.Width, b.Y + 4);
    }
}
