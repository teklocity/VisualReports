using Avalonia.Controls;
using VisualReports.Core;

namespace VisualReports.Designer.Avalonia;

/// <summary>Conservative, source-bound updates of existing field visuals.</summary>
/// <remarks>
/// This fast path intentionally does not run for structural edits, section resizing,
/// field renames/reordering, page changes, preview regeneration, or large batches.
/// Such edits require DrawDesigner to reestablish ruler and section coordinates.
/// </remarks>
public sealed partial class DesignerWindow
{
    private bool TryRefreshEditedFields(ReportDefinition prior)
    {
        var current = _document.Definition;
        if (_tabs.SelectedIndex == 1 ||
            !ReferenceEquals(_drawnDefinition, prior) ||
            !string.Equals(_drawnSection, _document.SelectedSection, StringComparison.OrdinalIgnoreCase) ||
            !Equals(prior.Page, current.Page) ||
            !string.Equals(prior.Name, current.Name, StringComparison.Ordinal) ||
            prior.Sections.Count != current.Sections.Count)
            return false;

        var edits = new List<(SectionDefinition Section, IReportField Field, string Key, Border OldFrame)>();
        for (var sectionIndex = 0; sectionIndex < prior.Sections.Count; sectionIndex++)
        {
            var oldSection = prior.Sections[sectionIndex];
            var newSection = current.Sections[sectionIndex];
            if (!string.Equals(oldSection.Name, newSection.Name, StringComparison.Ordinal) ||
                oldSection.Height != newSection.Height ||
                oldSection.KeepTogether != newSection.KeepTogether ||
                oldSection.Expandable != newSection.Expandable ||
                oldSection.Fields.Count != newSection.Fields.Count)
                return false;

            for (var fieldIndex = 0; fieldIndex < oldSection.Fields.Count; fieldIndex++)
            {
                var oldField = oldSection.Fields[fieldIndex];
                var newField = newSection.Fields[fieldIndex];
                if (!string.Equals(oldField.Name, newField.Name, StringComparison.Ordinal) ||
                    !string.Equals(oldField.TypeId, newField.TypeId, StringComparison.Ordinal))
                    return false;
                if (Equals(oldField, newField)) continue;
                var key = newSection.Name + "\u001f" + newField.Name;
                if (!_visibleFields.TryGetValue(key, out var oldFrame) ||
                    !_surface.Children.Contains(oldFrame))
                    return false;
                edits.Add((newSection, newField, key, oldFrame));
                if (edits.Count > 32) return false;
            }
        }
        if (edits.Count == 0) return false;

        // Replace only the changed frames; leave all other controls, images and their
        // keyboard state untouched. Preserve z-order, which matters for overlaps.
        // Each field is validated by DesignerDocument before entering this method.
        try
        {
            foreach (var (section, field, key, oldFrame) in edits)
            {
                var originalIndex = _surface.Children.IndexOf(oldFrame);
                var restoreFocus = oldFrame.IsFocused;
                if (_visibleFieldHandles.Remove(key, out var oldHandles))
                    foreach (var handle in oldHandles) _surface.Children.Remove(handle);
                _surface.Children.Remove(oldFrame);
                DrawField(section, field, LeftRuler, SectionOriginY(section.Name));
                var replacement = _visibleFields[key];
                _surface.Children.Remove(replacement);
                _surface.Children.Insert(Math.Min(originalIndex, _surface.Children.Count), replacement);
                if (restoreFocus) replacement.Focus();
            }
            _drawnDefinition = current;
            _drawnSection = _document.SelectedSection;
            _documentLabel.Text = $"{(_document.IsModified ? "● " : "")}{current.Name}  ·  {current.Sections.Count} sections";
            Title = ProductIdentity.DocumentTitle(_documentFileName ?? current.Name, _document.IsModified);
            RefreshSelectionOnly();
            return true;
        }
        catch
        {
            // If a platform drawing operation fails, the caller may recover by
            // rebuilding from the validated immutable definition.
            return false;
        }
    }
}
