using System.Collections.ObjectModel;
using VisualReports.Core;

namespace VisualReports.Designer.Model;

/// <summary>One editor document. Editing never changes a report's runtime execution state.</summary>
/// <remarks>
/// Every committed change creates one undo unit. Interactive drag handlers should calculate
/// geometry in preview and commit once on pointer release. All mutations are validated
/// against the report-definition contract before they become visible.
/// </remarks>
public sealed class DesignerDocument
{
    private sealed record Snapshot(ReportDefinition Definition, string Section, string[] Selected);
    private readonly Stack<Snapshot> _undo = new();
    private readonly Stack<Snapshot> _redo = new();
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);
    private ReportDefinition _definition;
    private ReportDefinition _savedDefinition;
    // Document-local clipboard; custom field adapters are not silently cloned.
    private IReportField[] _clipboard = [];
    private int _pasteGeneration;


    /// <summary>Create an editor from a validated reusable report definition.</summary>
    public DesignerDocument(ReportDefinition definition)
    {
        ReportDefinitionValidator.Validate(definition);
        _definition = definition;
        _savedDefinition = definition;
        SelectedSection = definition.Sections[0].Name;
    }

    /// <summary>Current immutable report definition.</summary>
    public ReportDefinition Definition => _definition;
    /// <summary>True when the current report definition differs from its most recently opened or saved state.</summary>
    /// <remarks>Undoing to the saved immutable definition snapshot clears this flag. Selection and clipboard edits are not content changes.</remarks>
    public bool IsModified => !ReferenceEquals(_savedDefinition, _definition);
    /// <summary>Mark the current definition as successfully persisted; call only after storage commits.</summary>
    public void MarkSaved() => MarkSaved(_definition);
    /// <summary>Mark exactly the revision that storage committed. If edits occurred during
    /// asynchronous saving, the newer revision remains dirty and must not be silently lost.</summary>
    public void MarkSaved(ReportDefinition persistedDefinition)
        => _savedDefinition = persistedDefinition ?? throw new ArgumentNullException(nameof(persistedDefinition));
    /// <summary>Currently focused section, regardless of other visible sections.</summary>
    public string SelectedSection { get; private set; }
    /// <summary>Field names selected in the active section.</summary>
    public IReadOnlyCollection<string> SelectedFields => new ReadOnlyCollection<string>(_selected.ToList());
    /// <summary>Whether an earlier edit may be restored.</summary>
    public bool CanUndo => _undo.Count > 0;
    /// <summary>Whether a validated set of fields is available for paste into the current section.</summary>
    public bool CanPaste => _clipboard.Length > 0;
    /// <summary>Whether the active section can move upward in the designer's section list.</summary>
    public bool CanMoveSectionUp => SectionIndex > 0;
    /// <summary>Whether the active section can move downward in the designer's section list.</summary>
    public bool CanMoveSectionDown => SectionIndex < _definition.Sections.Count - 1;
    private int SectionIndex => Array.FindIndex(_definition.Sections.ToArray(),
        s => s.Name.Equals(SelectedSection, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a previously undone edit may be reapplied.</summary>
    public bool CanRedo => _redo.Count > 0;
    /// <summary>Current section; section selection does not hide other sections.</summary>
    public SectionDefinition ActiveSection => _definition.Sections.First(s => s.Name.Equals(SelectedSection, StringComparison.OrdinalIgnoreCase));
    /// <summary>Returns the sole selected field, or null for multi- or empty selections.</summary>
    public IReportField? SoleSelectedField => _selected.Count == 1 ? ActiveSection.Fields.First(f => _selected.Contains(f.Name)) : null;

    /// <summary>Make the specified section active without editing or hiding the report.</summary>
    public void SelectSection(string name)
    {
        if (!_definition.Sections.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new KeyNotFoundException($"Unknown section '{name}'.");
        if (!SelectedSection.Equals(name, StringComparison.OrdinalIgnoreCase)) _selected.Clear();
        SelectedSection = _definition.Sections.First(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Name;
    }

    /// <summary>Select a field; hold Ctrl while selecting to toggle membership.</summary>
    public void SelectField(string section, string name, bool toggle = false)
    {
        SelectSection(section);
        if (!ActiveSection.Fields.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new KeyNotFoundException($"Unknown field '{name}'.");
        if (!toggle) _selected.Clear();
        if (!_selected.Add(name) && toggle) _selected.Remove(name);
    }

    /// <summary>Clear selection, leaving the visible report unchanged.</summary>
    public void ClearSelection() => _selected.Clear();

    /// <summary>Add a new built-in field to the currently active section.</summary>
    public IReportField AddField(string type, double x = 12, double y = 12)
    {
        var n = 1;
        while (ActiveSection.Fields.Any(f => f.Name.Equals($"{type}{n}", StringComparison.OrdinalIgnoreCase))) n++;
        var name = $"{type}{n}";
        IReportField field = type switch
        {
            "text" => new TextField(name, new FieldBounds(x, y, 168, 24), 12, "New text"),
            "line" => new LineField(name, new FieldBounds(x, y, 144, 0)),
            "rectangle" => new RectangleField(name, new FieldBounds(x, y, 144, 36)),
            "chart" when ActiveSection.Height >= 88 => new ChartField(name, new FieldBounds(x,
                Math.Min(y, Math.Max(0, ActiveSection.Height - 3 - Math.Min(110, ActiveSection.Height - 3))),
                240, Math.Min(110, ActiveSection.Height - 3))),
            "chart" => throw new ArgumentException("Increase section height to at least 88 pt before inserting a chart."),
            "picture" => new PictureField(name, new FieldBounds(x,
                Math.Min(y, Math.Max(0, ActiveSection.Height - 12)), 144,
                Math.Min(108, Math.Max(1, ActiveSection.Height - Math.Min(y, Math.Max(0, ActiveSection.Height - 12)) - 1))),
                AutoSizeImage: true),
            _ => throw new NotSupportedException($"The designer has no built-in editor for '{type}'.")
        };
        ReplaceActiveSection(ActiveSection with { Fields = ActiveSection.Fields.Append(field).ToArray() });
        _selected.Clear(); _selected.Add(name);
        return field;
    }

    /// <summary>Remove selected fields as one undoable operation.</summary>
    public void DeleteSelected()
    {
        if (_selected.Count == 0) return;
        ReplaceActiveSection(ActiveSection with
        {
            Fields = ActiveSection.Fields.Where(f => !_selected.Contains(f.Name)).ToArray()
        });
        _selected.Clear();
    }

    /// <summary>Copy selected built-in fields into a document-local clipboard without editing the report.</summary>
    /// <remarks>Clipboard data is retained across section changes but cleared when another report is opened.
    /// An unrecognized field type is rejected rather than losing its plugin-specific properties.</remarks>
    public void CopySelected()
    {
        var fields = ActiveSection.Fields.Where(f => _selected.Contains(f.Name)).ToArray();
        if (fields.Length == 0) return;
        _clipboard = fields.Select(CloneField).ToArray();
        _pasteGeneration = 0;
    }

    /// <summary>Copy and then remove selected fields as one undoable edit.</summary>
    /// <remarks>If validation rejects deletion, the existing clipboard remains unchanged.</remarks>
    public void CutSelected()
    {
        var fields = ActiveSection.Fields.Where(f => _selected.Contains(f.Name)).ToArray();
        if (fields.Length == 0) return;
        var captured = fields.Select(CloneField).ToArray();
        DeleteSelected();
        _clipboard = captured;
        _pasteGeneration = 0;
    }

    /// <summary>Paste copies of previously selected fields into the active section.</summary>
    /// <returns>The new names, which are selected after a successful commit.</returns>
    /// <remarks>Each paste offsets the copied group by 12 points per axis. Relative positioning,
    /// typography, field types, and drawing order are retained. A failed paste makes no changes,
    /// creates no undo unit, and does not advance the offset.</remarks>
    public IReadOnlyList<string> PasteFields()
    {
        if (_clipboard.Length == 0) return [];
        var generation = _pasteGeneration + 1;
        const double offset = 12;
        var reserved = new HashSet<string>(ActiveSection.Fields.Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        var pasted = new List<IReportField>();
        foreach (var source in _clipboard)
        {
            var baseName = source.Name + "_Copy";
            var name = baseName;
            for (var n = 2; !reserved.Add(name); n++) name = baseName + n;
            var b = source.Bounds;
            pasted.Add(RenameField(ChangeBounds(source, b with
                { X = b.X + generation * offset, Y = b.Y + generation * offset }), name));
        }
        ReplaceActiveSection(ActiveSection with { Fields = ActiveSection.Fields.Concat(pasted).ToArray() });
        _selected.Clear();
        foreach (var field in pasted) _selected.Add(field.Name);
        _pasteGeneration = generation;
        return pasted.Select(f => f.Name).ToArray();
    }

    /// <summary>Replace one field while enforcing unique identity and valid bounds.</summary>
    public void UpdateField(IReportField updated, string originalName)
    {
        if (ActiveSection.Fields.All(f => !f.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase)))
            throw new KeyNotFoundException($"Unknown field '{originalName}'.");
        var next = ActiveSection.Fields.Select(f => f.Name.Equals(originalName, StringComparison.OrdinalIgnoreCase) ? updated : f).ToArray();
        ReplaceActiveSection(ActiveSection with { Fields = next });
        if (_selected.Remove(originalName)) _selected.Add(updated.Name);
    }

    /// <summary>Commit a field move; optional snapping is performed in physical points.</summary>
    public void MoveField(string fieldName, double x, double y, bool snap = false, double step = 6)
    {
        var f = FindField(fieldName);
        var bound = f.Bounds;
        UpdateField(ChangeBounds(f, bound with { X = Snap(x, snap, step), Y = Snap(y, snap, step) }), f.Name);
    }

    /// <summary>Commit a field resize, preserving minimum practical hit dimensions.</summary>
    public void ResizeField(string fieldName, double width, double height, bool snap = false, double step = 6)
    {
        var f = FindField(fieldName);
        UpdateField(ChangeBounds(f, f.Bounds with
        {
            Width = Math.Max(6, Snap(width, snap, step)),
            Height = f is LineField ? 0 : Math.Max(6, Snap(height, snap, step))
        }), f.Name);
    }

    /// <summary>Align selected fields to the first selected field in section order.</summary>
    public void AlignSelected(AlignmentDirection direction)
    {
        var list = ActiveSection.Fields.Where(f => _selected.Contains(f.Name)).ToList();
        if (list.Count < 2) return;
        var anchor = list[0].Bounds;
        var revised = ActiveSection.Fields.Select(f => !_selected.Contains(f.Name) ? f : ChangeBounds(f, direction switch
        {
            AlignmentDirection.Left => f.Bounds with { X = anchor.X },
            AlignmentDirection.Right => f.Bounds with { X = anchor.X + anchor.Width - f.Bounds.Width },
            AlignmentDirection.Top => f.Bounds with { Y = anchor.Y },
            AlignmentDirection.Bottom => f.Bounds with { Y = anchor.Y + anchor.Height - f.Bounds.Height },
            _ => f.Bounds
        })).ToArray();
        ReplaceActiveSection(ActiveSection with { Fields = revised });
    }

    /// <summary>Move the selected fields together by a physical-point delta in one undoable change.</summary>
    /// <remarks>Snap the first selected field and translate every selected field by that same delta.
    /// The operation is atomic: if any field would leave the section, no field changes.</remarks>
    public void MoveSelected(double deltaX, double deltaY, bool snap = false, double step = 6)
    {
        if (_selected.Count == 0) return;
        if (!double.IsFinite(deltaX) || !double.IsFinite(deltaY)) throw new ArgumentException("Invalid move delta.");
        var selected = ActiveSection.Fields.Where(f => _selected.Contains(f.Name)).ToArray();
        var anchor = selected[0].Bounds;
        var x = Snap(anchor.X + deltaX, snap, step);
        var y = Snap(anchor.Y + deltaY, snap, step);
        var dx = x - anchor.X;
        var dy = y - anchor.Y;
        if (Math.Abs(dx) < .0001 && Math.Abs(dy) < .0001) return;
        var result = ActiveSection.Fields.Select(f => !_selected.Contains(f.Name) ? f :
            ChangeBounds(f, f.Bounds with { X = f.Bounds.X + dx, Y = f.Bounds.Y + dy })).ToArray();
        ReplaceActiveSection(ActiveSection with { Fields = result });
    }

    /// <summary>Resize a field from one of eight visual handles, retaining its opposite edge or corner.</summary>
    /// <remarks>Horizontal endpoint handles are supported for lines. A line is a zero-height field and
    /// cannot be resized using a vertical handle. Validation rejects a resize crossing report bounds.</remarks>
    public void ResizeFromHandle(string name, ResizeHandle handle, double deltaX, double deltaY,
        bool snap = false, double step = 6)
    {
        var field = FindField(name);
        if (!double.IsFinite(deltaX) || !double.IsFinite(deltaY)) throw new ArgumentException("Invalid resize delta.");
        if (field is LineField && handle is not ResizeHandle.Left and not ResizeHandle.Right)
            throw new ArgumentException("Lines support left and right endpoint resizing only.");
        var b = field.Bounds;
        var left = b.X; var right = b.X + b.Width;
        var top = b.Y; var bottom = b.Y + b.Height;
        var affectsLeft = handle is ResizeHandle.TopLeft or ResizeHandle.Left or ResizeHandle.BottomLeft;
        var affectsRight = handle is ResizeHandle.TopRight or ResizeHandle.Right or ResizeHandle.BottomRight;
        var affectsTop = handle is ResizeHandle.TopLeft or ResizeHandle.Top or ResizeHandle.TopRight;
        var affectsBottom = handle is ResizeHandle.BottomLeft or ResizeHandle.Bottom or ResizeHandle.BottomRight;
        if (affectsLeft) left = Math.Clamp(Snap(b.X + deltaX, snap, step), 0, right - 6);
        if (affectsRight) right = Math.Max(left + 6, Snap(b.X + b.Width + deltaX, snap, step));
        if (affectsTop) top = Math.Clamp(Snap(b.Y + deltaY, snap, step), 0, bottom - 6);
        if (affectsBottom) bottom = Math.Max(top + 6, Snap(b.Y + b.Height + deltaY, snap, step));
        var newBounds = new FieldBounds(left, top, right - left, field is LineField ? 0 : bottom - top);
        if (newBounds == b) return;
        UpdateField(ChangeBounds(field, newBounds), field.Name);
    }

    /// <summary>Match selected field dimensions to the first selected field in section order.</summary>
    /// <remarks>Matching heights is not available for line fields because their zero height is intrinsic.</remarks>
    public void MatchSelectedSize(SizeMatch dimension)
    {
        var fields = ActiveSection.Fields.Where(f => _selected.Contains(f.Name)).ToArray();
        if (fields.Length < 2) return;
        if (dimension is not SizeMatch.Width && fields.Any(f => f is LineField))
            throw new ArgumentException("Height matching is not supported for line fields.");
        var anchor = fields[0].Bounds;
        var result = ActiveSection.Fields.Select(f => !_selected.Contains(f.Name) ? f :
            ChangeBounds(f, f.Bounds with {
                Width = dimension is SizeMatch.Width or SizeMatch.Both ? anchor.Width : f.Bounds.Width,
                Height = dimension is SizeMatch.Height or SizeMatch.Both ? anchor.Height : f.Bounds.Height
            })).ToArray();
        if (ActiveSection.Fields.SequenceEqual(result)) return;
        ReplaceActiveSection(ActiveSection with { Fields = result });
    }

    /// <summary>Distribute at least three selected fields by equal distances between their centers.</summary>
    /// <remarks>The two outside field centers stay fixed; sizes remain unchanged. This is one undo unit.</remarks>
    public void DistributeSelected(DistributionAxis axis)
    {
        var ordered = ActiveSection.Fields.Where(f => _selected.Contains(f.Name))
            .OrderBy(f => axis == DistributionAxis.Horizontal ? f.Bounds.X + f.Bounds.Width / 2 : f.Bounds.Y + f.Bounds.Height / 2)
            .ThenBy(f => f.Name, StringComparer.Ordinal).ToArray();
        if (ordered.Length < 3) return;
        double Center(IReportField f) => axis == DistributionAxis.Horizontal ? f.Bounds.X + f.Bounds.Width / 2 : f.Bounds.Y + f.Bounds.Height / 2;
        var first = Center(ordered[0]); var last = Center(ordered[^1]);
        var target = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < ordered.Length - 1; i++) target[ordered[i].Name] = first + (last - first) * i / (ordered.Length - 1);
        var revised = ActiveSection.Fields.Select(f => !target.TryGetValue(f.Name, out var center) ? f :
            ChangeBounds(f, axis == DistributionAxis.Horizontal
                ? f.Bounds with { X = center - f.Bounds.Width / 2 }
                : f.Bounds with { Y = center - f.Bounds.Height / 2 })).ToArray();
        if (ActiveSection.Fields.SequenceEqual(revised)) return;
        ReplaceActiveSection(ActiveSection with { Fields = revised });
    }

    /// <summary>Move selected fields to the front or back of section drawing order while preserving their relative order.</summary>
    public void ChangeSelectedOrder(LayerOrder direction)
    {
        if (_selected.Count == 0) return;
        var chosen = ActiveSection.Fields.Where(f => _selected.Contains(f.Name));
        var others = ActiveSection.Fields.Where(f => !_selected.Contains(f.Name));
        var revised = direction == LayerOrder.BringToFront
            ? others.Concat(chosen).ToArray() : chosen.Concat(others).ToArray();
        if (ActiveSection.Fields.SequenceEqual(revised)) return;
        ReplaceActiveSection(ActiveSection with { Fields = revised });
    }

    /// <summary>Indicates whether the current selection consists entirely of text fields.</summary>
    public bool CanFormatText => _selected.Count > 0 &&
        ActiveSection.Fields.Where(f => _selected.Contains(f.Name)).All(f => f is TextField);

    /// <summary>Apply optional typography changes to the selected text fields as ONE undoable edit.</summary>
    /// <remarks>Null parameters leave existing values unchanged. Mixed non-text selections are rejected.</remarks>
    public void FormatSelectedText(bool? bold = null, bool? italic = null, bool? underline = null,
        TextJustification? justification = null, double? fontSize = null)
    {
        if (!CanFormatText) throw new InvalidOperationException("Select one or more text fields to format.");
        var revised = ActiveSection.Fields.Select(field => field is TextField t && _selected.Contains(t.Name)
            ? (IReportField)(t with {
                Bold = bold ?? t.Bold, Italic = italic ?? t.Italic, Underline = underline ?? t.Underline,
                Justification = justification ?? t.Justification, FontSize = fontSize ?? t.FontSize
            }) : field).ToArray();
        if (ActiveSection.Fields.SequenceEqual(revised)) return;
        ReplaceActiveSection(ActiveSection with { Fields = revised });
    }

    /// <summary>Set a section's height and page behavior as a single validated, undoable edit.</summary>
    /// <remarks>The height cannot truncate existing fields in a fixed-height section.</remarks>
    public void UpdateSection(double height, bool keepTogether, bool expandable)
        => ReplaceActiveSection(ActiveSection with { Height = height, KeepTogether = keepTogether, Expandable = expandable });

    /// <summary>Resize a named section using a visual divider without changing its fields or print order.</summary>
    /// <param name="sectionName">Name of the section whose height changes.</param>
    /// <param name="heightPoints">New positive section height in physical points.</param>
    /// <remarks>This transaction preserves KeepTogether/Expandable semantics and fails atomically when
    /// a fixed-height section would clip any of its fields. Each accepted drag commits one undo unit.</remarks>
    public void ResizeSectionHeight(string sectionName, double heightPoints)
    {
        var target = _definition.Sections.FirstOrDefault(s => s.Name.Equals(sectionName, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown section '{sectionName}'.");
        if (Math.Abs(target.Height - heightPoints) < .0001) return;
        Change(_definition with { Sections = _definition.Sections.Select(s =>
            s.Name.Equals(sectionName, StringComparison.OrdinalIgnoreCase)
                ? s with { Height = heightPoints } : s).ToArray() });
    }

    /// <summary>Resize the physical page width without changing margins, height or existing field positions.</summary>
    /// <param name="widthPoints">New page width in physical points (72 points per inch).</param>
    /// <remarks>The validator rejects a narrower width when an existing field would lie beyond the
    /// new printable region. Valid changes are atomic, undoable and saved with the report definition.</remarks>
    public void ResizePageWidth(double widthPoints)
    {
        if (Math.Abs(widthPoints - _definition.Page.Width) < .0001) return;
        var printableWidth = widthPoints - _definition.Page.MarginLeft - _definition.Page.MarginRight;
        if (double.IsFinite(printableWidth))
            foreach (var section in _definition.Sections)
                foreach (var field in section.Fields)
                    if (field.Bounds.X + field.Bounds.Width > printableWidth + .001)
                        throw new ArgumentException($"Page width would clip '{field.Name}' in section '{section.Name}'. " +
                            "Increase page width or reposition/resize the field.");
        UpdatePage(_definition.Page with { Width = widthPoints });
    }

    /// <summary>Change physical page size and margins without changing section execution order or field coordinates.</summary>
    /// <remarks>All fields must remain within the new printable width. The operation is atomic and undoable;
    /// changing orientation does not silently rescale fields or modify their positions.</remarks>
    public void UpdatePage(PageSettings page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (page == _definition.Page) return;
        Change(_definition with { Page = page });
    }

    /// <summary>Append a named section so the developer can explicitly print it.</summary>
    public void AddSection(string name, double height = 72)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Section name is required.");
        Change(_definition with { Sections = _definition.Sections.Append(new SectionDefinition(name.Trim(), height, [])).ToArray() });
        _selected.Clear(); SelectedSection = name.Trim();
    }

    /// <summary>Move the active section one position up or down in designer display/serialization order.</summary>
    /// <remarks>Does not change the developer-directed <c>PrintSection</c> execution order.
    /// A move at either boundary is a no-op and does not create undo history.</remarks>
    public void MoveActiveSection(int direction)
    {
        if (direction is not (-1 or 1)) throw new ArgumentOutOfRangeException(nameof(direction));
        var from = SectionIndex;
        var to = from + direction;
        if (to < 0 || to >= _definition.Sections.Count) return;
        var revised = _definition.Sections.ToArray();
        (revised[from], revised[to]) = (revised[to], revised[from]);
        Change(_definition with { Sections = revised });
    }

    /// <summary>Rename the active section, preserving its fields and developer-facing identity in the saved definition.</summary>
    /// <remarks>Renaming a section changes the name callers must pass to <c>PrintSection</c>.
    /// It requires deliberate application-code updates; it is not a transparent change.</remarks>
    public void RenameActiveSection(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) throw new ArgumentException("Section name is required.");
        var target = newName.Trim();
        if (SelectedSection.Equals(target, StringComparison.Ordinal)) return;
        var revised = _definition.Sections.Select(s =>
            s.Name.Equals(SelectedSection, StringComparison.OrdinalIgnoreCase) ? s with { Name = target } : s).ToArray();
        Change(_definition with { Sections = revised });
        SelectedSection = target;
    }

    /// <summary>Delete the active section while preserving the invariant that a report has at least one section.</summary>
    /// <remarks>Section deletion changes the developer-facing report contract and requires review.</remarks>
    public void DeleteActiveSection()
    {
        if (_definition.Sections.Count == 1)
            throw new InvalidOperationException("Cannot delete the report's final section.");
        var index = SectionIndex;
        var revised = _definition.Sections.Where(s => !s.Name.Equals(SelectedSection, StringComparison.OrdinalIgnoreCase)).ToArray();
        Change(_definition with { Sections = revised });
        SelectedSection = revised[Math.Min(index, revised.Length - 1)].Name;
        _selected.Clear();
    }

    /// <summary>Return to the previous validated edit.</summary>
    public bool Undo()
    {
        if (_undo.Count == 0) return false;
        _redo.Push(Capture()); Restore(_undo.Pop()); return true;
    }

    /// <summary>Reapply a previously undone edit.</summary>
    public bool Redo()
    {
        if (_redo.Count == 0) return false;
        _undo.Push(Capture()); Restore(_redo.Pop()); return true;
    }

    /// <summary>Replace editor contents with a separately validated saved definition.</summary>
    public void Open(ReportDefinition definition)
    {
        ReportDefinitionValidator.Validate(definition);
        _definition = definition; _savedDefinition = definition; SelectedSection = definition.Sections[0].Name;
        _selected.Clear(); _undo.Clear(); _redo.Clear();
        _clipboard = []; _pasteGeneration = 0;
    }

    private IReportField FindField(string name) => ActiveSection.Fields.FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new KeyNotFoundException($"Unknown field '{name}'.");
    private void ReplaceActiveSection(SectionDefinition section)
        => Change(_definition with { Sections = _definition.Sections.Select(s => s.Name.Equals(SelectedSection, StringComparison.OrdinalIgnoreCase) ? section : s).ToArray() });
    private void Change(ReportDefinition next)
    {
        ReportDefinitionValidator.Validate(next);
        // The runtime rejects fields extending below a fixed-height section. Fail on edit,
        // rather than allowing a designer-generated report that cannot be executed.
        foreach (var section in next.Sections.Where(section => !section.Expandable))
            foreach (var field in section.Fields)
                if (field.Bounds.Y + field.Bounds.Height > section.Height + .001)
                    throw new ArgumentException($"Field '{field.Name}' extends beyond fixed section '{section.Name}'. Increase section height or enable Expandable.");
        _undo.Push(Capture()); _redo.Clear();
        _definition = next;
    }
    private Snapshot Capture() => new(_definition, SelectedSection, _selected.ToArray());
    private void Restore(Snapshot snapshot)
    {
        _definition = snapshot.Definition; SelectedSection = snapshot.Section;
        _selected.Clear(); foreach (var key in snapshot.Selected) _selected.Add(key);
    }
    private static double Snap(double v, bool enabled, double step)
    {
        if (!double.IsFinite(v)) throw new ArgumentException("Invalid coordinate.");
        if (!enabled) return Math.Max(0, v);
        if (!double.IsFinite(step) || step <= 0) throw new ArgumentException("Invalid snap spacing.");
        return Math.Max(0, Math.Round(v / step, MidpointRounding.AwayFromZero) * step);
    }
    private static IReportField CloneField(IReportField field) => field switch
    {
        TextField t => t with { },
        LineField l => l with { },
        RectangleField r => r with { },
        PictureField pic => pic with { },
        ChartField chart => chart with { },
        _ => throw new NotSupportedException($"Clipboard adapter not registered for '{field.TypeId}'.")
    };
    private static IReportField RenameField(IReportField field, string name) => field switch
    {
        TextField t => t with { Name = name },
        LineField l => l with { Name = name },
        RectangleField r => r with { Name = name },
        PictureField pic => pic with { Name = name },
        ChartField chart => chart with { Name = name },
        _ => throw new NotSupportedException($"Name adapter not registered for '{field.TypeId}'.")
    };
    private static IReportField ChangeBounds(IReportField f, FieldBounds b) => f switch
    {
        TextField t => t with { Bounds = b },
        LineField l => l with { Bounds = b },
        RectangleField r => r with { Bounds = b },
        PictureField pic => pic with { Bounds = b },
        ChartField chart => chart with { Bounds = b },
        _ => throw new NotSupportedException($"No editing adapter registered for '{f.TypeId}'.")
    };
}

/// <summary>Supported multi-selection alignment actions.</summary>
public enum AlignmentDirection
{
    /// <summary>Align left edges to the anchor.</summary>
    Left,
    /// <summary>Align right edges to the anchor.</summary>
    Right,
    /// <summary>Align top edges to the anchor.</summary>
    Top,
    /// <summary>Align bottom edges to the anchor.</summary>
    Bottom
}

/// <summary>The eight visual resize handles around a rectangular field.</summary>
public enum ResizeHandle
{
    /// <summary>Upper-left corner.</summary>
    TopLeft,
    /// <summary>Top edge.</summary>
    Top,
    /// <summary>Upper-right corner.</summary>
    TopRight,
    /// <summary>Right edge.</summary>
    Right,
    /// <summary>Lower-right corner.</summary>
    BottomRight,
    /// <summary>Bottom edge.</summary>
    Bottom,
    /// <summary>Lower-left corner.</summary>
    BottomLeft,
    /// <summary>Left edge.</summary>
    Left
}

/// <summary>Dimensions that can be matched across selected fields.</summary>
public enum SizeMatch
{
    /// <summary>Match widths.</summary>
    Width,
    /// <summary>Match heights.</summary>
    Height,
    /// <summary>Match both dimensions.</summary>
    Both
}

/// <summary>Axis along which field centers are distributed.</summary>
public enum DistributionAxis
{
    /// <summary>Horizontal distribution.</summary>
    Horizontal,
    /// <summary>Vertical distribution.</summary>
    Vertical
}

/// <summary>Drawing-order operations within one report section.</summary>
public enum LayerOrder
{
    /// <summary>Move all selected fields in front of nonselected fields.</summary>
    BringToFront,
    /// <summary>Move all selected fields behind nonselected fields.</summary>
    SendToBack
}
