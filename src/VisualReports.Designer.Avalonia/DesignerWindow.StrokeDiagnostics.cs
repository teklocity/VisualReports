using VisualReports.Core;

namespace VisualReports.Designer.Avalonia;

/// <summary>Real Avalonia inspector interactions for line and rectangle stroke parity.</summary>
public sealed partial class DesignerWindow
{
    /// <summary>Exercise the actual property editors, save model, and undo/redo under a running GUI.</summary>
    public string RunStrokePropertiesUiSmoke()
    {
        LoadGalleryForDiagnostics("strokes");
        _document.SelectField("Appearance", "Dotted");
        RefreshEverything();
        if (!_propertyGrid.IsPropertyVisible("line.strokeColor") ||
            !_propertyGrid.IsPropertyVisible("line.strokeWidth") ||
            !_propertyGrid.IsPropertyVisible("line.style") ||
            _strokeStyle.SelectedItem is not StrokeStyle.Dotted)
            throw new InvalidOperationException("Line color, weight, or dotted stroke editor not available.");
        _strokeWidth.Text = "4";
        ApplyFieldProperties();
        if (_document.SoleSelectedField is not LineField { StrokeWidth: 4, Style: StrokeStyle.Dotted })
            throw new InvalidOperationException("Line thickness editor failed to persist a value.");
        _strokeStyle.SelectedItem = StrokeStyle.Double;
        if (_document.SoleSelectedField is not LineField { StrokeWidth: 4, Style: StrokeStyle.Double })
            throw new InvalidOperationException("Line double-style editor did not commit.");
        UndoChange();
        if (_document.SoleSelectedField is not LineField { Style: StrokeStyle.Dotted })
            throw new InvalidOperationException("Line style Undo did not restore dotted.");
        RedoChange();
        if (_document.SoleSelectedField is not LineField { Style: StrokeStyle.Double })
            throw new InvalidOperationException("Line style Redo did not restore double.");

        _document.SelectField("Appearance", "SolidBox");
        RefreshEverything();
        if (!_propertyGrid.IsPropertyVisible("rectangle.borderVisible") ||
            !_propertyGrid.IsPropertyVisible("rectangle.borderColor") ||
            !_propertyGrid.IsPropertyVisible("rectangle.borderWidth") ||
            !_propertyGrid.IsPropertyVisible("rectangle.borderStyle") ||
            _borderVisible.IsChecked != true)
            throw new InvalidOperationException("Rectangle border editors are not visible or correctly initialized.");
        _borderVisible.IsChecked = false;
        if (_document.SoleSelectedField is not RectangleField { BorderVisible: false })
            throw new InvalidOperationException("Rectangle no-border toggle did not commit.");
        _strokeStyle.SelectedItem = StrokeStyle.Dotted;
        if (_document.SoleSelectedField is not RectangleField { BorderVisible: false, BorderStyle: StrokeStyle.Dotted })
            throw new InvalidOperationException("Rectangle dotted border style did not persist while hidden.");
        UndoChange();
        if (_document.SoleSelectedField is not RectangleField { BorderStyle: StrokeStyle.Solid, BorderVisible: false })
            throw new InvalidOperationException("Rectangle border style Undo failed.");
        UndoChange();
        if (_document.SoleSelectedField is not RectangleField { BorderVisible: true })
            throw new InvalidOperationException("Rectangle border visibility Undo failed.");
        return "PASS: line color/weight/style editors; dotted/double edits; undo/redo; rectangle border toggle/style and undo.";
    }
}
