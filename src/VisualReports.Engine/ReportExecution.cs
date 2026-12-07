using VisualReports.Core;

namespace VisualReports.Engine;

/// <summary>A single, mutable report execution; each instance isolates values, pages and callback state.</summary>
/// <remarks>
/// The caller—not the report definition—decides which sections are printed and in which order.
/// New-page callbacks can print a header. Footer callbacks can print only the configured footer section.
/// An execution is not thread-safe; separate concurrent executions share an immutable definition.
/// </remarks>
public sealed class ReportExecution
{
    private readonly ReportDefinition _definition;
    private readonly FieldHandlerRegistry _handlers;
    private readonly Dictionary<string, SectionDefinition> _sections;
    private readonly Dictionary<(string Section, string Field), object?> _values = new();
    private readonly List<ComposedPage> _completed = [];
    private readonly IComposedPageSink? _sink;
    private int _completedCount;
    private bool _faulted;
    private List<DrawOperation>? _current;
    private string? _footerName;
    private double _footerHeight;
    private double _cursorY;
    private bool _footerMode;
    private bool _closed;
    private int _transitionDepth;

    /// <summary>Creates a fresh execution and validates the complete reusable definition.</summary>
    /// <param name="definition">Reusable, stable report definition.</param>
    /// <param name="handlers">Injected handler registry; missing field types fail closed.</param>
    /// <param name="pageSink">Optional synchronous page consumer; when present, pages are not retained by the engine.</param>
    public ReportExecution(ReportDefinition definition, FieldHandlerRegistry handlers, IComposedPageSink? pageSink = null)
    {
        ReportDefinitionValidator.Validate(definition);
        _definition = definition;
        _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
        _sink = pageSink;
        _sections = definition.Sections.ToDictionary(s => s.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var section in definition.Sections)
            foreach (var field in section.Fields)
            {
                _ = _handlers.Get(field.TypeId);
                if (field is TextField t) _values[(section.Name.ToLowerInvariant(), field.Name.ToLowerInvariant())] = t.DefaultValue;
            }
    }

    /// <summary>Raised after a new page begins (not on the first page); handler may print a header.</summary>
    public event Action<ReportExecution>? NewPage;
    /// <summary>Raised when a page closes. Handler may print only the section designated by <see cref="SetPageFooter"/>.</summary>
    public event Action<ReportExecution>? PrintFooter;

    /// <summary>Number of completed pages, including the currently open page when present.</summary>
    public int PageNumber => _completedCount + (_current is null ? 0 : 1);

    /// <summary>Reserve a footer section at the bottom of each page before printing any content.</summary>
    /// <remarks>The callback must explicitly print the named footer section; this method does not schedule it.</remarks>
    public void SetPageFooter(string sectionName)
    {
        EnsureOpen();
        if (_current is not null) throw new InvalidOperationException("SetPageFooter must be called before the first print operation.");
        var section = FindSection(sectionName);
        if (section.Expandable) throw new ArgumentException("Expandable footer sections are not supported in this increment.");
        if (section.Height >= _definition.Page.UsableHeight) throw new ArgumentException("Footer consumes the entire page.");
        _footerName = section.Name;
        _footerHeight = section.Height;
    }

    /// <summary>Supply a field value in the current execution without modifying the saved report definition.</summary>
    /// <param name="sectionName">Target section name.</param>
    /// <param name="fieldName">Target field name.</param>
    /// <param name="value">Value passed to the field handler; null is allowed.</param>
    public void SetValue(string sectionName, string fieldName, object? value)
    {
        EnsureOpen();
        var section = FindSection(sectionName);
        if (!section.Fields.Any(f => f.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase)))
            throw new KeyNotFoundException($"Unknown field '{fieldName}' in section '{sectionName}'.");
        _values[(section.Name.ToLowerInvariant(), fieldName.ToLowerInvariant())] = value;
    }

    /// <summary>Reset all fields in the named section to their design-time default values.</summary>
    public void ClearSection(string sectionName)
    {
        EnsureOpen();
        var section = FindSection(sectionName);
        foreach (var f in section.Fields)
            _values[(section.Name.ToLowerInvariant(), f.Name.ToLowerInvariant())] = f is TextField t ? t.DefaultValue : null;
    }

    /// <summary>Print the named section exactly once, applying automatic page transitions as required.</summary>
    /// <remarks>Expandable sections may span pages. Non-expandable sections must fit within one page.</remarks>
    public void PrintSection(string sectionName)
    {
        EnsureOpen();
        var section = FindSection(sectionName);
        if (_footerMode && !section.Name.Equals(_footerName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A footer callback may print only its configured footer section.");
        var (height, operations) = BuildSection(section);
        var usable = _definition.Page.UsableHeight - _footerHeight;
        if (_footerMode)
        {
            if (height > section.Height + .001) throw new InvalidOperationException("Footer content exceeds reserved height.");
            _current ??= [];
            AddSlice(operations, 0, height, _definition.Page.Height - _definition.Page.MarginBottom - _footerHeight);
            return;
        }
        if (!section.Expandable && height > usable + .001)
            throw new InvalidOperationException($"Section '{sectionName}' is taller than a page and is not expandable.");
        if (section.KeepTogether && height > usable + .001)
            throw new InvalidOperationException($"KeepTogether section '{sectionName}' cannot fit on a page.");
        StartIfNeeded();
        if ((_cursorY + height > BodyBottom + .001) && (section.KeepTogether || !section.Expandable))
            BeginNextPage();
        if (_cursorY + height <= BodyBottom + .001)
        {
            AddSlice(operations, 0, height, _cursorY);
            _cursorY += height;
            return;
        }
        // Expandable section: retain the original section coordinate system across page fragments.
        double consumed = 0;
        while (consumed < height - .001)
        {
            var remaining = BodyBottom - _cursorY;
            if (remaining <= .001) { BeginNextPage(); remaining = BodyBottom - _cursorY; }
            if (remaining <= .001) throw new InvalidOperationException("Page header leaves no space for report body.");
            var amount = Math.Min(remaining, height - consumed);
            AddSlice(operations, consumed, consumed + amount, _cursorY);
            consumed += amount;
            _cursorY += amount;
        }
    }

    /// <summary>Explicitly end the current page and begin a new one, invoking footer/header callbacks.</summary>
    public void PrintNewPage()
    {
        EnsureOpen();
        if (_footerMode) throw new InvalidOperationException("Page transitions cannot occur inside a footer callback.");
        StartIfNeeded();
        BeginNextPage();
    }

    /// <summary>Close the report, invoke the final-page footer callback and freeze composed pages.</summary>
    public ComposedReport Finish()
    {
        EnsureOpen();
        if (_sink is not null) throw new InvalidOperationException("A streaming execution must use CompleteStreaming().");
        if (_current is not null) CloseCurrentPage();
        _closed = true;
        return new(_completed.ToArray());
    }

    /// <summary>Finish incremental execution without retaining or recreating previously delivered pages.</summary>
    /// <returns>Number of completed pages handed to the selected page sink.</returns>
    public int CompleteStreaming()
    {
        EnsureOpen();
        if (_sink is null) throw new InvalidOperationException("A page sink is required for streaming execution.");
        try
        {
            if (_current is not null) CloseCurrentPage();
            _closed = true;
            return _completedCount;
        }
        catch { _faulted = true; throw; }
    }

    private void StartIfNeeded()
    {
        if (_current is null)
        {
            _current = [];
            _cursorY = _definition.Page.MarginTop;
        }
    }

    private void BeginNextPage()
    {
        if (_footerMode) throw new InvalidOperationException("A footer cannot initiate a page transition.");
        if (++_transitionDepth > 2) throw new InvalidOperationException("Recursive page-header transitions are not permitted.");
        try
        {
            CloseCurrentPage();
            _current = [];
            _cursorY = _definition.Page.MarginTop;
            NewPage?.Invoke(this);
            if (_cursorY > BodyBottom + .001) throw new InvalidOperationException("New-page header exceeds body space.");
        }
        finally { _transitionDepth--; }
    }

    private void CloseCurrentPage()
    {
        if (_current is null) return;
        if (_footerName is not null && PrintFooter is not null)
        {
            _footerMode = true;
            try { PrintFooter.Invoke(this); }
            finally { _footerMode = false; }
        }
        var page = new ComposedPage(_definition.Page.Width, _definition.Page.Height, _current.ToArray());
        try
        {
            if (_sink is null) _completed.Add(page);
            else _sink.WritePage(page);
            _completedCount++;
            _current = null;
        }
        catch { _faulted = true; throw; }
    }

    private double BodyBottom => _definition.Page.Height - _definition.Page.MarginBottom - _footerHeight;

    private (double Height, List<DrawOperation> Operations) BuildSection(SectionDefinition section)
    {
        var local = new List<DrawOperation>();
        var canvas = new LocalCanvas(local);
        var bottom = section.Height;
        foreach (var field in section.Fields)
        {
            var handler = _handlers.Get(field.TypeId);
            _values.TryGetValue((section.Name.ToLowerInvariant(), field.Name.ToLowerInvariant()), out var value);
            var required = handler.Measure(field, value).RequiredBottom;
            if (!double.IsFinite(required) || required < 0)
                throw new InvalidOperationException($"Invalid field measurement for '{field.Name}'.");
            if (!section.Expandable && required > section.Height + .001)
                throw new InvalidOperationException($"Field '{field.Name}' extends beyond non-expandable section '{section.Name}'.");
            bottom = Math.Max(bottom, required);
            handler.Draw(field, value, canvas);
        }
        return (bottom, local);
    }

    private void AddSlice(IReadOnlyList<DrawOperation> operations, double from, double to, double originY)
    {
        if (_current is null) throw new InvalidOperationException("No active page.");
        foreach (var op in operations)
        {
            switch (op)
            {
                case DrawText t when t.BaselineY > from + .001 && t.BaselineY <= to + .001:
                    _current.Add(t with { X = t.X + _definition.Page.MarginLeft, BaselineY = originY + t.BaselineY - from });
                    break;
                case DrawLine l:
                    // Split is a single centered gap across the original line. Expand before
                    // clipping so pagination does not create a fresh gap on each page.
                    var pieces = l.Style == StrokeStyle.Split
                        ? StrokeGeometry.Line(l.X1, l.Y1, l.X2, l.Y2, l.StrokeWidth, l.Style)
                            .Select(piece => l with { X1 = piece.X1, Y1 = piece.Y1,
                                X2 = piece.X2, Y2 = piece.Y2, Style = StrokeStyle.Solid })
                        : [l];
                    foreach (var piece in pieces)
                        if (PageSliceClipper.Line(piece, from, to) is { } line)
                            _current.Add(line with { X1 = line.X1 + _definition.Page.MarginLeft,
                                X2 = line.X2 + _definition.Page.MarginLeft,
                                Y1 = originY + line.Y1 - from, Y2 = originY + line.Y2 - from });
                    break;
                case DrawRectangle r when r.Y >= from - .001 && r.Y + r.Height <= to + .001:
                    _current.Add(r with { X = r.X + _definition.Page.MarginLeft, Y = originY + r.Y - from });
                    break;
                case DrawRectangle r:
                    // Outline edges are clipped individually. A page boundary is not a new rectangle edge.
                    var edges = new[] {
                        new DrawLine(r.X, r.Y, r.X + r.Width, r.Y, r.BorderColor, r.StrokeWidth, r.Style),
                        new DrawLine(r.X + r.Width, r.Y, r.X + r.Width, r.Y + r.Height, r.BorderColor, r.StrokeWidth, r.Style),
                        new DrawLine(r.X + r.Width, r.Y + r.Height, r.X, r.Y + r.Height, r.BorderColor, r.StrokeWidth, r.Style),
                        new DrawLine(r.X, r.Y + r.Height, r.X, r.Y, r.BorderColor, r.StrokeWidth, r.Style) };
                    foreach (var edge in edges)
                    {
                        var edgePieces = edge.Style == StrokeStyle.Split
                            ? StrokeGeometry.Line(edge.X1, edge.Y1, edge.X2, edge.Y2, edge.StrokeWidth, edge.Style)
                                .Select(piece => edge with { X1 = piece.X1, Y1 = piece.Y1,
                                    X2 = piece.X2, Y2 = piece.Y2, Style = StrokeStyle.Solid })
                            : [edge];
                        foreach (var piece in edgePieces)
                            if (PageSliceClipper.Line(piece, from, to) is { } part)
                                _current.Add(part with { X1 = part.X1 + _definition.Page.MarginLeft,
                                    X2 = part.X2 + _definition.Page.MarginLeft,
                                    Y1 = originY + part.Y1 - from, Y2 = originY + part.Y2 - from });
                    }
                    break;
                case DrawFilledRectangle fill:
                    if (PageSliceClipper.Fill(fill, from, to) is { } clipped)
                        _current.Add(clipped with { X = clipped.X + _definition.Page.MarginLeft,
                            Y = originY + clipped.Y - from });
                    break;
                case DrawFilledPolygon polygon:
                    if (PageSliceClipper.Polygon(polygon, from, to) is { } clippedPolygon)
                        _current.Add(clippedPolygon with { Vertices = clippedPolygon.Vertices.Select(v =>
                            new VectorPoint(v.X + _definition.Page.MarginLeft, originY + v.Y - from)).ToArray() });
                    break;
                case DrawPicture pic when pic.Y < to && pic.Y + pic.Height > from:
                    // Retain one complete image resource, transform it using its ORIGINAL
                    // destination bounds, then clip each page fragment. Never stretch a crop
                    // to the fragment height: that changes the source-image aspect/scale.
                    var start = Math.Max(from, pic.Y);
                    var end = Math.Min(to, pic.Y + pic.Height);
                    if (end <= start + .000001) break;
                    var fullyContained = pic.Y >= from - .000001 && pic.Y + pic.Height <= to + .000001;
                    _current.Add(pic with {
                        X = pic.X + _definition.Page.MarginLeft,
                        Y = originY + pic.Y - from,
                        ClipY = fullyContained ? null : originY + start - from,
                        ClipHeight = fullyContained ? null : end - start
                    });
                    break;
            }
        }
    }

    private SectionDefinition FindSection(string sectionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);
        return _sections.TryGetValue(sectionName, out var section)
            ? section : throw new KeyNotFoundException($"Unknown report section '{sectionName}'.");
    }
    private void EnsureOpen()
    {
        if (_closed) throw new InvalidOperationException("The report has already been finished.");
        if (_faulted) throw new InvalidOperationException("This execution has failed while delivering a page and cannot resume.");
    }
    private sealed class LocalCanvas(List<DrawOperation> operations) : IFieldCanvas
    {
        public void Text(string text, double x, double baselineY, double fontSize, bool bold = false, bool italic = false,
            StandardFontFamily family = StandardFontFamily.Helvetica, RgbColor foreColor = default,
            string? fontName = null)
            => operations.Add(new DrawText(text, x, baselineY, fontSize, bold, italic, family, foreColor, fontName));
        public void RotatedText(string text, double x, double baselineY, double fontSize, double rotationDegrees)
            => operations.Add(new DrawText(text, x, baselineY, fontSize, RotationDegrees: rotationDegrees));
        public void Line(double x1, double y1, double x2, double y2, RgbColor color = default)
            => operations.Add(new DrawLine(x1, y1, x2, y2, color));
        public void StyledLine(double x1, double y1, double x2, double y2, RgbColor color,
            double strokeWidth, StrokeStyle style)
            => operations.Add(new DrawLine(x1, y1, x2, y2, color, strokeWidth, style));
        public void Rectangle(double x, double y, double width, double height) => operations.Add(new DrawRectangle(x, y, width, height));
        public void StyledRectangle(double x, double y, double width, double height,
            RgbColor color, double strokeWidth, StrokeStyle style)
            => operations.Add(new DrawRectangle(x, y, width, height, color, strokeWidth, style));
        public void FillRectangle(double x, double y, double width, double height, RgbColor color)
            => operations.Add(new DrawFilledRectangle(x, y, width, height, color));
        public void FillPolygon(IReadOnlyList<VectorPoint> vertices, RgbColor color)
            => operations.Add(new DrawFilledPolygon(vertices.ToArray(), color));
        public void Picture(PictureData data, double x, double y, double width, double height)
            => operations.Add(new DrawPicture(data, x, y, width, height));
    }
}
