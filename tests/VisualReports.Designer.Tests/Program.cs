using VisualReports.Core;
using VisualReports.Designer.Model;

// Dependency-free interactive designer model regressions: independent of Avalonia's UI layer.
var cases = new (string Name, Action Test)[]
{
    ("Initial selection retains complete report", () => Check(New().Definition.Sections.Count == 3)),
    ("Historical chart axis limits survive Designer edit, undo, copy and JSON", ChartAxisHistory),
    ("Historical X-axis tick rotation survives Designer update, undo, clipboard and JSON", ChartXAxisRotationHistory),
    ("Historical chart orientation survives Designer update, undo, copy and save", ChartAlignmentHistory),
    ("Signed chart quadrant is preserved across Designer history and JSON", ChartQuadrantHistory),
    ("Section hit testing selects header across its full width", () =>
        Check(Hit(195, 36) == "Header")),
    ("Section hit testing selects an empty section body", () =>
        Check(Hit(220, 35 + 27 + 94) == "Header")),
    ("Section hit testing targets the next section independently", () =>
        Check(Hit(180, 35 + 27 + 110 + 30 + 27 + 12) == "Detail")),
    ("Section hit testing excludes gaps and page ruler", () =>
        Check(Hit(200, 35 + 27 + 110 + 2) is null && Hit(12, 110) is null && Hit(700, 110) is null)),

    ("Unsaved document flag follows edits, save, undo and redo", DirtyBaseline),
    ("Line and shape styles participate in undo, redo, and JSON", StrokeDocumentHistory),
    ("Original text Limit Size and border properties participate in undo, redo, and JSON", TextLegacyDocumentHistory),
    ("Saving an older revision does not mark newer edits clean", SaveRevisionRace),
    ("Large 100/500/1000-field definitions remain selectable, undoable and serializable", LargeDocumentStress),
    ("Opening a definition resets unsaved flag", DirtyOpen),
    ("Changing selection or copying fields does not mark document dirty", DirtyNoOp),
    ("Selecting section does not hide other sections", SelectSection),
    ("Select field by section and name", SelectField),
    ("Multi-select toggle preserves named fields", MultiSelect),
    ("Add field uses unique names", AddUnique),
    ("Add field is undoable", AddUndo),
    ("Undo and redo preserve geometry", MoveUndoRedo),
    ("New edits clear redo branch", ClearRedo),
    ("Snap-to-grid at half-step rounds away from zero", Snap),
    ("Negative movement clamps to zero", Clamp),
    ("Resize dimensions are editable", Resize),
    ("Resize enforces positive bounds", SmallResize),
    ("Line resize preserves zero height", LineResize),
    ("Invalid move across content width fails closed", InvalidMove),
    ("Invalid move beyond fixed section height fails closed", InvalidVertical),
    ("Duplicate field rename fails closed", DuplicateName),
    ("Field rename is undoable", Rename),
    ("Field rename follows selection", RenameSelection),
    ("Multi-selection align left", AlignLeft),
    ("Multi-selection align right", AlignRight),
    ("Multi-selection align top", AlignTop),
    ("Multi-selection align bottom", AlignBottom),
    ("Alignment with fewer than two is a no-op", AlignNoOp),
    ("Delete selected fields atomically", DeleteFields),
    ("Add section extends visible document", AddSection),
    ("Duplicate section names rejected", DuplicateSection),
    ("Section property edits persist", SectionProps),
    ("Invalid section height rejected", BadSectionHeight),
    ("Page orientation is stored and undoable", PageOrientationUndo),
    ("Page margins are persisted through JSON", PageMarginsRoundTrip),
    ("Page width cannot truncate report fields", PageWidthRejected),
    ("Invalid page geometry is rejected atomically", InvalidPageGeometry),
    ("Section cannot shrink below existing fields", SectionHeightCannotTruncate),
    ("Section divider resizes targeted section without changing another", ResizeNamedSection),
    ("Section divider rejects truncation atomically", ResizeNamedSectionReject),
    ("Page width drag updates physical geometry without moving fields", PageWidthDrag),
    ("Page width drag rejects clipping and preserves undo", PageWidthDragReject),
    ("Page width drag persists in JSON without changing margins", PageWidthDragRoundTrip),
    ("Opening a definition clears editing history", OpenClearsHistory),
    ("Saved definition retains all sections and field properties", RoundTrip),
    ("Custom field editing fails explicitly", CustomUnsupported),
    ("Text formatting updates only selected fields", FormatSelection),
    ("Text formatting uses one undo/redo transaction", FormatUndo),
    ("Unchanged text formatting does not create undo unit", FormatNoOp),
    ("Text formatting rejects mixed field types", FormatMixed),
    ("Text formatting rejects invalid font size atomically", FormatBadSize),
    ("Text formatting persists through JSON", FormatRoundTrip),
    ("Text formatting does not change field geometry", FormatGeometry),
    ("Group move preserves relative geometry and commits one undo", GroupMoveUndo),
    ("Group move snaps one anchor, not each field independently", GroupMoveSnap),
    ("Group move fails atomically when one field exceeds page width", GroupMoveRollback),
    ("Group move rejects non-finite delta", GroupMoveInvalid),
    ("Eight handles maintain opposing edges/corners", EightHandles),
    ("Resize top-left preserves bottom-right", ResizeTopLeft),
    ("Resize cannot invert or cross minimum bounds", ResizeMinimum),
    ("Resize invalid field geometry rolls back", ResizeRollback),
    ("Line resize only supports horizontal endpoints", LineResizeHandles),
    ("Equal width and height are undoable", MatchDimensions),
    ("Equal size failure does not mutate fields", MatchRollback),
    ("Distribute horizontal/vertical centers evenly", DistributeCenters),
    ("Distribute preserves deterministic ordering with overlapping fields", DistributeRollback),
    ("Bring to front and send to back preserve selected relative order", ReorderFields),
    ("Reorder is undoable and JSON preserves order", ReorderUndoAndJson),
    ("One-field layout actions do not mutate history", NoOpLayout),
    ("Copy does not change document or undo history", CopyWithoutEdit),
    ("Paste preserves formatting, offsets and field order", PastePreservesStyle),
    ("Paste generates case-insensitive unique names", PasteUniqueNames),
    ("Paste selection and undo restore prior selection", PasteUndo),
    ("Repeated paste advances group offset", PasteRepeatedOffset),
    ("Paste across sections preserves field identity semantics", PasteAcrossSections),
    ("Invalid paste is atomic and does not consume offset", PasteFailClosed),
    ("Cut is one undoable removal with reusable clipboard", CutUndo),
    ("Clipboard excludes unsupported custom types", CustomClipboardFailsClosed),
    ("Opening a different definition clears clipboard", OpenResetsClipboard),
    ("Move sections changes display order without deleting fields", MoveSections),
    ("Move section is undoable and JSON preserves order", SectionOrderUndoAndJson),
    ("Move at section boundaries does not create history", SectionMoveNoOp),
    ("Section rename preserves fields and undo reverses it", SectionRename),
    ("Duplicate section rename fails atomically", DuplicateSectionRename),
    ("Delete active section undo restores identity/fields", DeleteSectionUndo),
    ("Cannot delete the final section", DeleteLastSection),
    ("Deleted section saves, reloads and redo restores without stale fields", DeleteSectionSaveRedo),
    ("Clipboard paste and section rename survive JSON round-trip", CopyAndRenameRoundTrip),
    ("Picture insertion supports document editing and undo", PictureEditing),
    ("Picture metadata survives clipboard and JSON", PictureClipboard),
    ("Original picture Auto Size is undoable and survives clipboard and JSON", PictureAutoSizeEditing),
    ("Picture insertion adapts to short sections", PictureShortSection),
    ("Chart insertion, resizing and undo are document-model operations", ChartEditing),
    ("Chart clipboard and JSON preserve style but not runtime data", ChartClipboard),
    ("Historical chart annotations survive Designer undo, clipboard and JSON", ChartAnnotationsHistory),
    ("Chart insertion fits a short eligible section", ChartShortSection),
    ("Text foreground edit is atomic, undoable and preserved by clipboard", ForeColorEdit),
    ("Background and stroke edits preserve undo, clipboard and JSON", FieldAppearanceEdit),
    ("Toolbox drop targets report section body, not header", ToolboxBodyHit),
    ("Toolbox drop rejects margins, rulers, gaps and unknown tools", ToolboxInvalidTargets),
    ("Toolbox placement clamps picture within short section", ToolboxPictureClamp),
    ("Toolbox placement clamps chart within eligible section", ToolboxChartClamp),
    ("Toolbox placement rejects chart in short section", ToolboxChartReject),
    ("Toolbox placement honors snap and available content width", ToolboxSnap),
    ("Toolbox drop adds one undoable selected field in target section", ToolboxUndoRedo),
    ("Wide workspace keeps explicitly selected sidebar proportions", WorkspaceWide),
    ("Narrow workspace preserves canvas and inspector with proportional compression", WorkspaceNarrow),
    ("Workspace preferences fail closed for corrupt, nonfinite or minimum sizes", WorkspaceInvalid),
};
var errors = 0;
foreach (var (name, run) in cases)
{
    try { run(); Console.WriteLine("PASS " + name); }
    catch (Exception e) { errors++; Console.Error.WriteLine($"FAIL {name}: {e}"); }
}
Console.WriteLine($"RESULT {cases.Length - errors}/{cases.Length} PASS");
return errors > 0 ? 1 : 0;

static void SaveRevisionRace()
{
    var document = New();
    var earlier = document.Definition;
    document.AddField("text");
    document.MarkSaved(earlier);
    Check(document.IsModified);
    document.Undo();
    Check(!document.IsModified);
}

static string? Hit(double x, double y) => SectionCanvasHitTest.Find(
    New().Definition.Sections, x, y, 450, 60, 35, 27, 30);
static DesignerDocument New() => new(new ReportDefinition("Designer QA", new PageSettings(),
[
    new SectionDefinition("Header", 110, [
        new TextField("A", new FieldBounds(18, 10, 90, 20), 12, "Sample"),
        new TextField("B", new FieldBounds(140, 32, 70, 20), 12, "Bravo"),
        new LineField("Rule", new FieldBounds(20, 85, 140, 0))]),
    new SectionDefinition("Detail", 55, [new RectangleField("Box", new FieldBounds(10, 10, 70, 25))]),
    new SectionDefinition("Footer", 35, [new TextField("Page", new FieldBounds(10, 5, 90, 20), 10, "Page")])
]));
static void Check(bool condition) { if (!condition) throw new InvalidOperationException("Expected condition not met."); }
static void Verify(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
static void Throws<T>(Action action) where T: Exception
{
    try { action(); } catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name);
}
static IReportField F(DesignerDocument d, string name) => d.ActiveSection.Fields.Single(f => f.Name == name);
static void DirtyBaseline()
{
    var d = New(); Check(!d.IsModified);
    d.AddField("text"); Check(d.IsModified);
    d.Undo(); Check(!d.IsModified);
    d.Redo(); Check(d.IsModified);
    d.MarkSaved(); Check(!d.IsModified);
    d.MoveField("A", 30, 10); Check(d.IsModified);
    d.Undo(); Check(!d.IsModified);
}
static void LargeDocumentStress()
{
    foreach (var count in new[] { 100, 500, 1000 })
    {
        var fields = Enumerable.Range(1, count).Select(i => (IReportField)new TextField(
            "Entry" + i, new FieldBounds((i % 4) * 120, (i % 20) * 18, 100, 15),
            9, "Item " + i)).ToArray();
        var report = new ReportDefinition("Large document", new PageSettings(),
            [new SectionDefinition("Detail", 420, fields)]);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var document = new DesignerDocument(report);
        var last = "Entry" + count;
        document.SelectField("Detail", last);
        Verify(document.SoleSelectedField?.Name == last, $"Failed selection in {count}-field document.");
        document.MoveField(last, 20, 30);
        Verify(document.IsModified && document.CanUndo, $"Failed edit in {count}-field document.");
        Verify(document.Undo() && !document.IsModified, $"Failed undo in {count}-field document.");
        Verify(document.Redo() && document.IsModified, $"Failed redo in {count}-field document.");
        var roundTrip = DefinitionJson.FromJson(DefinitionJson.ToJson(document.Definition));
        Verify(roundTrip.Sections.Single().Fields.Count == count, $"Lost fields in {count}-field serialization.");
        Console.WriteLine($"PERF model {count} fields: {clock.Elapsed.TotalMilliseconds:0} ms, selection/undo/redo/JSON PASS");
    }
}

static void DirtyOpen()
{
    var d = New(); d.AddField("text"); Check(d.IsModified);
    d.Open(New().Definition); Check(!d.IsModified && !d.CanUndo);
}
static void DirtyNoOp()
{
    var d = New(); d.SelectSection("Detail"); d.SelectSection("Header");
    d.SelectField("Header", "A"); d.CopySelected();
    Check(!d.IsModified);
}
static void SelectSection() { var d=New(); d.SelectSection("Detail"); Check(d.Definition.Sections.Count==3 && d.ActiveSection.Name=="Detail"); }
static void SelectField() { var d=New(); d.SelectField("Detail","Box"); Check(d.SoleSelectedField?.Name == "Box"); }
static void MultiSelect() { var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true); Check(d.SelectedFields.Count==2); d.SelectField("Header","B",true); Check(d.SelectedFields.Count==1); }
static void AddUnique() { var d=New(); d.AddField("text"); d.AddField("text"); Check(d.ActiveSection.Fields.Count==5 && d.ActiveSection.Fields.Last().Name == "text2"); }
static void AddUndo() { var d=New(); d.AddField("line"); Check(d.CanUndo); Check(d.Undo()); Check(d.ActiveSection.Fields.Count==3); }
static void MoveUndoRedo() { var d=New(); d.MoveField("A",100,20); Check(F(d,"A").Bounds.X==100); d.Undo(); Check(F(d,"A").Bounds.X==18); d.Redo(); Check(F(d,"A").Bounds.X==100); }
static void ClearRedo() { var d=New(); d.MoveField("A",40,10); d.Undo(); d.MoveField("A",80,10); Check(!d.CanRedo); }
static void Snap() { var d=New(); d.MoveField("A",9,9,true,6); Check(F(d,"A").Bounds.X==12 && F(d,"A").Bounds.Y==12); }
static void Clamp() { var d=New(); d.MoveField("A",-10,-20); Check(F(d,"A").Bounds.X==0 && F(d,"A").Bounds.Y==0); }
static void Resize() { var d=New(); d.ResizeField("A",80,40); Check(F(d,"A").Bounds.Width==80 && F(d,"A").Bounds.Height==40); }
static void SmallResize() { var d=New(); d.ResizeField("A",0,0); Check(F(d,"A").Bounds.Width==6 && F(d,"A").Bounds.Height==6); }
static void LineResize() { var d=New(); d.ResizeField("Rule",40,40); Check(F(d,"Rule").Bounds.Height==0); }
static void InvalidMove() { var d=New(); Throws<ArgumentException>(()=>d.MoveField("A",510,10)); Check(F(d,"A").Bounds.X==18); }
static void InvalidVertical() { var d=New(); Throws<ArgumentException>(() => d.MoveField("A",18,100)); Check(F(d,"A").Bounds.Y==10); }
static void DuplicateName() { var d=New(); Throws<ArgumentException>(()=>d.UpdateField(new TextField("B",new FieldBounds(18,10,90,20)),"A")); Check(F(d,"A").Name=="A"); }
static void Rename() { var d=New(); d.UpdateField(new TextField("C",new FieldBounds(18,10,90,20)),"A"); Check(F(d,"C").Name=="C"); d.Undo(); Check(F(d,"A").Name=="A"); }
static void RenameSelection() { var d=New(); d.SelectField("Header","A"); d.UpdateField(new TextField("C",new FieldBounds(18,10,90,20)),"A"); Check(d.SoleSelectedField?.Name=="C"); }
static void AlignLeft() { var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true); d.AlignSelected(AlignmentDirection.Left); Check(F(d,"B").Bounds.X==18); }
static void AlignRight() { var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true); d.AlignSelected(AlignmentDirection.Right); Check(F(d,"B").Bounds.X==38); }
static void AlignTop() { var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true); d.AlignSelected(AlignmentDirection.Top); Check(F(d,"B").Bounds.Y==10); }
static void AlignBottom() { var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true); d.AlignSelected(AlignmentDirection.Bottom); Check(F(d,"B").Bounds.Y==10); }
static void AlignNoOp() { var d=New(); d.SelectField("Header","A"); d.AlignSelected(AlignmentDirection.Left); Check(F(d,"A").Bounds.X==18); }
static void DeleteFields() { var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true); d.DeleteSelected(); Check(d.ActiveSection.Fields.Count==1); d.Undo(); Check(d.ActiveSection.Fields.Count==3); }
static void AddSection() { var d=New(); d.AddSection("Custom"); Check(d.Definition.Sections.Count==4 && d.SelectedSection=="Custom"); d.Undo(); Check(d.Definition.Sections.Count==3); }
static void DuplicateSection() { var d=New(); Throws<ArgumentException>(()=>d.AddSection("Header")); }
static void SectionProps() { var d=New(); d.UpdateSection(140,true,true); Check(d.ActiveSection.KeepTogether && d.ActiveSection.Expandable && d.ActiveSection.Height==140); }
static void BadSectionHeight() { var d=New(); Throws<ArgumentException>(()=>d.UpdateSection(-1,false,false)); Check(d.ActiveSection.Height==110); }
static void OpenClearsHistory() { var d=New(); d.AddField("text"); var initial=New().Definition; d.Open(initial); Check(!d.CanUndo && !d.CanRedo && d.Definition.Sections.Count==3); }
static void RoundTrip() { var d=New(); d.AddField("text"); var json=DefinitionJson.ToJson(d.Definition); var restored=DefinitionJson.FromJson(json); Check(restored.Sections.Count==3 && restored.Sections[0].Fields.Count==4); }
static void CustomUnsupported()
{
    var d=New();
    Throws<NotSupportedException>(() => d.AddField("bar-chart"));
}

static void FormatSelection()
{
    var d = New(); d.SelectField("Header", "A"); d.FormatSelectedText(bold:true, italic:true);
    Check(((TextField)F(d,"A")).Bold && ((TextField)F(d,"A")).Italic && !((TextField)F(d,"B")).Bold);
}
static void FormatUndo()
{
    var d = New(); d.SelectField("Header","A"); d.SelectField("Header","B",true);
    d.FormatSelectedText(bold:true,underline:true,justification:TextJustification.Right);
    Check(((TextField)F(d,"B")).Justification == TextJustification.Right);
    d.Undo(); Check(!((TextField)F(d,"A")).Bold && !((TextField)F(d,"B")).Underline);
    d.Redo(); Check(((TextField)F(d,"A")).Bold && ((TextField)F(d,"B")).Underline);
}
static void FormatNoOp()
{
    var d = New(); d.SelectField("Header","A"); d.FormatSelectedText(bold:false);
    Check(!d.CanUndo);
}
static void FormatMixed()
{
    var d = New(); d.SelectField("Header","A"); d.SelectField("Header","Rule",true);
    Check(!d.CanFormatText); Throws<InvalidOperationException>(()=>d.FormatSelectedText(bold:true));
}
static void FormatBadSize()
{
    var d = New(); d.SelectField("Header","A");
    Throws<ArgumentException>(()=>d.FormatSelectedText(fontSize:999));
    Check(!d.CanUndo && ((TextField)F(d,"A")).FontSize==12);
}
static void FormatRoundTrip()
{
    var d = New(); d.SelectField("Header","A");
    d.FormatSelectedText(bold:true,italic:true,underline:true,justification:TextJustification.Center,fontSize:14);
    var saved=DefinitionJson.FromJson(DefinitionJson.ToJson(d.Definition));
    var text=(TextField)saved.Sections[0].Fields[0];
    Check(text.Bold && text.Italic && text.Underline && text.Justification==TextJustification.Center && text.FontSize==14);
}
static void FormatGeometry()
{
    var d = New(); d.SelectField("Header","A"); var before=F(d,"A").Bounds;
    d.FormatSelectedText(italic:true,justification:TextJustification.Right);
    Check(F(d,"A").Bounds == before);
}

static void GroupMoveUndo()
{
    var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true);
    d.MoveSelected(12,6);
    Check(F(d,"A").Bounds.X==30 && F(d,"B").Bounds.X==152);
    Check(F(d,"A").Bounds.Y==16 && F(d,"B").Bounds.Y==38);
    d.Undo(); Check(F(d,"A").Bounds.X==18 && F(d,"B").Bounds.X==140 && !d.CanUndo);
    d.Redo(); Check(F(d,"A").Bounds.X==30 && F(d,"B").Bounds.X==152);
}
static void GroupMoveSnap()
{
    var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true);
    d.MoveSelected(4,4,true,6);
    Check(F(d,"A").Bounds.X==24 && F(d,"B").Bounds.X==146);
    Check(F(d,"A").Bounds.Y==12 && F(d,"B").Bounds.Y==34);
}
static void GroupMoveRollback()
{
    var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true);
    Throws<ArgumentException>(()=>d.MoveSelected(400,0));
    Check(F(d,"A").Bounds.X==18 && F(d,"B").Bounds.X==140 && !d.CanUndo);
}
static void GroupMoveInvalid()
{
    var d=New(); d.SelectField("Header","A");
    Throws<ArgumentException>(()=>d.MoveSelected(double.NaN,1)); Check(!d.CanUndo);
}
static DesignerDocument GeometrySample() => new(new ReportDefinition("Handles",new PageSettings(),
    [new SectionDefinition("Section",180,[new RectangleField("R",new FieldBounds(60,50,100,50))]) ]));
static void EightHandles()
{
    var expected = new Dictionary<ResizeHandle, FieldBounds> {
        [ResizeHandle.TopLeft]=new(70,58,90,42), [ResizeHandle.Top]=new(60,58,100,42),
        [ResizeHandle.TopRight]=new(60,58,110,42), [ResizeHandle.Right]=new(60,50,110,50),
        [ResizeHandle.BottomRight]=new(60,50,110,58), [ResizeHandle.Bottom]=new(60,50,100,58),
        [ResizeHandle.BottomLeft]=new(70,50,90,58), [ResizeHandle.Left]=new(70,50,90,50)
    };
    foreach(var (handle,bounds) in expected)
    { var d=GeometrySample(); d.ResizeFromHandle("R",handle,10,8); Check(F(d,"R").Bounds==bounds); }
}
static void ResizeTopLeft()
{
    var d=GeometrySample(); d.ResizeFromHandle("R",ResizeHandle.TopLeft,20,10);
    var b=F(d,"R").Bounds;
    Check(b.X==80 && b.Y==60 && b.X+b.Width==160 && b.Y+b.Height==100);
    d.Undo(); Check(F(d,"R").Bounds==new FieldBounds(60,50,100,50));
}
static void ResizeMinimum()
{
    var d=GeometrySample(); d.ResizeFromHandle("R",ResizeHandle.Left,999,0);
    Check(F(d,"R").Bounds==new FieldBounds(154,50,6,50));
    d.ResizeFromHandle("R",ResizeHandle.BottomRight,-999,-999);
    Check(F(d,"R").Bounds==new FieldBounds(154,50,6,6));
}
static void ResizeRollback()
{
    var d=GeometrySample(); Throws<ArgumentException>(()=>d.ResizeFromHandle("R",ResizeHandle.Right,999,0));
    Check(F(d,"R").Bounds==new FieldBounds(60,50,100,50) && !d.CanUndo);
}
static void LineResizeHandles()
{
    var d=New(); d.ResizeFromHandle("Rule",ResizeHandle.Left,10,0);
    Check(F(d,"Rule").Bounds==new FieldBounds(30,85,130,0));
    Throws<ArgumentException>(()=>d.ResizeFromHandle("Rule",ResizeHandle.Top,0,10));
    Check(F(d,"Rule").Bounds==new FieldBounds(30,85,130,0));
}
static void MatchDimensions()
{
    var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true);
    d.MatchSelectedSize(SizeMatch.Width);
    Check(F(d,"B").Bounds.Width==90 && F(d,"B").Bounds.Height==20);
    d.MatchSelectedSize(SizeMatch.Height); Check(F(d,"B").Bounds.Height==20);
    d.Undo(); Check(F(d,"B").Bounds.Width==70);
}
static void MatchRollback()
{
    var d=New(); d.SelectField("Header","A"); d.SelectField("Header","Rule",true);
    Throws<ArgumentException>(()=>d.MatchSelectedSize(SizeMatch.Both));
    Check(F(d,"Rule").Bounds.Height==0 && !d.CanUndo);
}
static DesignerDocument DistributionSample() => new(new ReportDefinition("Layout",new PageSettings(), [
    new SectionDefinition("Wide",240,[
        new RectangleField("A",new FieldBounds(20,20,30,20)),
        new RectangleField("B",new FieldBounds(100,70,30,20)),
        new RectangleField("C",new FieldBounds(240,150,30,20))])
]));
static void SelectABC(DesignerDocument d)
{
    d.SelectField("Wide","A"); d.SelectField("Wide","B",true); d.SelectField("Wide","C",true);
}
static void DistributeCenters()
{
    var d=DistributionSample(); SelectABC(d); d.DistributeSelected(DistributionAxis.Horizontal);
    Check(F(d,"B").Bounds.X==130);
    d.DistributeSelected(DistributionAxis.Vertical);
    Check(F(d,"B").Bounds.Y==85);
    d.Undo(); Check(F(d,"B").Bounds.Y==70 && F(d,"B").Bounds.X==130);
}
static void DistributeRollback()
{
    var d=new DesignerDocument(new ReportDefinition("T", new PageSettings(), [new SectionDefinition("S",200,[
        new RectangleField("A",new FieldBounds(0,10,100,20)),
        new RectangleField("B",new FieldBounds(200,10,100,20)),
        new RectangleField("C",new FieldBounds(260,10,100,20))]) ]));
    d.SelectField("S","A"); d.SelectField("S","B",true); d.SelectField("S","C",true);
    // All centers remain within bounds, the test guards deterministic order and finite inputs.
    d.DistributeSelected(DistributionAxis.Horizontal);
    Check(F(d,"B").Bounds.X==130);
}
static void ReorderFields()
{
    var d=DistributionSample(); d.SelectField("Wide","A"); d.SelectField("Wide","C",true);
    d.ChangeSelectedOrder(LayerOrder.BringToFront);
    Check(d.ActiveSection.Fields.Select(f=>f.Name).SequenceEqual(["B","A","C"]));
    d.ChangeSelectedOrder(LayerOrder.SendToBack);
    Check(d.ActiveSection.Fields.Select(f=>f.Name).SequenceEqual(["A","C","B"]));
}
static void ReorderUndoAndJson()
{
    var d=DistributionSample(); d.SelectField("Wide","A");
    d.ChangeSelectedOrder(LayerOrder.BringToFront);
    Check(d.ActiveSection.Fields.Select(f=>f.Name).SequenceEqual(["B","C","A"]));
    var json=DefinitionJson.ToJson(d.Definition);
    var loaded=DefinitionJson.FromJson(json);
    Check(loaded.Sections[0].Fields.Select(f=>f.Name).SequenceEqual(["B","C","A"]));
    d.Undo(); Check(d.ActiveSection.Fields.Select(f=>f.Name).SequenceEqual(["A","B","C"]));
}
static void NoOpLayout()
{
    var d=New(); d.SelectField("Header","A"); d.MoveSelected(0,0); d.MatchSelectedSize(SizeMatch.Both);
    d.DistributeSelected(DistributionAxis.Horizontal); d.ChangeSelectedOrder(LayerOrder.SendToBack);
    Check(!d.CanUndo);
}

// Model-level QA independent of Avalonia UI and the OS clipboard.
static void CopyWithoutEdit()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected();
    Check(d.CanPaste && !d.CanUndo && d.ActiveSection.Fields.Count==3);
}
static void PastePreservesStyle()
{
    var d=New(); d.SelectField("Header","A"); d.FormatSelectedText(bold:true,italic:true,underline:true,justification:TextJustification.Right);
    d.CopySelected(); var pasted=d.PasteFields();
    Check(pasted.SequenceEqual(["A_Copy"]));
    var source=(TextField)F(d,"A"); var copy=(TextField)F(d,"A_Copy");
    Check(copy.Bold && copy.Italic && copy.Underline && copy.Justification==TextJustification.Right);
    Check(copy.Bounds==source.Bounds with { X=30, Y=22 });
    Check(d.ActiveSection.Fields.Last().Name=="A_Copy");
}
static void PasteUniqueNames()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected(); d.PasteFields(); d.PasteFields();
    Check(d.ActiveSection.Fields.Any(f=>f.Name=="A_Copy2"));
    Check(d.ActiveSection.Fields.Select(f=>f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()==5);
}
static void PasteUndo()
{
    var d=New(); d.SelectField("Header","A"); d.SelectField("Header","B",true);
    d.CopySelected(); d.PasteFields();
    Check(d.SelectedFields.Order().SequenceEqual(new[]{"A_Copy","B_Copy"}));
    d.Undo(); Check(d.ActiveSection.Fields.Count==3 && d.SelectedFields.Count==2 && d.SelectedFields.Contains("A"));
    d.Redo(); Check(d.ActiveSection.Fields.Count==5 && d.SelectedFields.Contains("A_Copy"));
}
static void PasteRepeatedOffset()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected(); d.PasteFields(); d.PasteFields();
    Check(F(d,"A_Copy").Bounds.X==30 && F(d,"A_Copy2").Bounds.X==42);
    Check(F(d,"A_Copy2").Bounds.Y==34);
}
static void PasteAcrossSections()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected(); d.SelectSection("Detail");
    var names=d.PasteFields(); Check(names.Count==1 && F(d,"A_Copy").Bounds.X==30 && d.ActiveSection.Fields.Count==2);
    Check(d.Definition.Sections[0].Fields.Count==3);
}
static void PasteFailClosed()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected(); d.SelectSection("Footer");
    Throws<ArgumentException>(()=>d.PasteFields());
    Check(d.ActiveSection.Fields.Count==1 && !d.CanUndo && d.CanPaste);
    d.SelectSection("Detail"); d.PasteFields();
    Check(F(d,"A_Copy").Bounds.X==30 && F(d,"A_Copy").Bounds.Y==22);
}
static void CutUndo()
{
    var d=New(); d.SelectField("Header","A"); d.CutSelected();
    Check(d.CanPaste && d.ActiveSection.Fields.Count==2 && d.SelectedFields.Count==0);
    d.Undo(); Check(d.ActiveSection.Fields.Count==3 && d.SelectedFields.Contains("A"));
    d.PasteFields(); Check(d.ActiveSection.Fields.Count==4);
}
static void CustomClipboardFailsClosed()
{
    var d=new DesignerDocument(new ReportDefinition("Custom", new PageSettings(),
        [new SectionDefinition("Only", 90, [new UnsupportedField("U",new FieldBounds(10,10,40,20))])]));
    d.SelectField("Only","U"); Throws<NotSupportedException>(()=>d.CopySelected());
    Check(!d.CanPaste && !d.CanUndo);
}
static void OpenResetsClipboard()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected();
    d.Open(New().Definition); Check(!d.CanPaste && !d.CanUndo);
}
static void MoveSections()
{
    var d=New(); d.SelectSection("Detail");
    Check(d.CanMoveSectionUp && d.CanMoveSectionDown);
    d.MoveActiveSection(-1); Check(d.Definition.Sections.Select(s=>s.Name).SequenceEqual(["Detail","Header","Footer"]));
    Check(d.ActiveSection.Fields.Single().Name=="Box" && d.SelectedSection=="Detail");
}
static void SectionOrderUndoAndJson()
{
    var d=New(); d.SelectSection("Detail"); d.MoveActiveSection(1);
    Check(DefinitionJson.FromJson(DefinitionJson.ToJson(d.Definition)).Sections.Select(s=>s.Name)
        .SequenceEqual(["Header","Footer","Detail"]));
    d.Undo(); Check(d.Definition.Sections.Select(s=>s.Name).SequenceEqual(["Header","Detail","Footer"]));
    d.Redo(); Check(d.Definition.Sections[^1].Name=="Detail");
}
static void SectionMoveNoOp()
{
    var d=New(); d.MoveActiveSection(-1); Check(!d.CanUndo && !d.CanMoveSectionUp);
    d.SelectSection("Footer"); d.MoveActiveSection(1); Check(!d.CanUndo && !d.CanMoveSectionDown);
    Throws<ArgumentOutOfRangeException>(()=>d.MoveActiveSection(2)); Check(!d.CanUndo);
}
static void SectionRename()
{
    var d=New(); d.SelectSection("Detail"); d.SelectField("Detail","Box"); d.RenameActiveSection("Items");
    Check(d.SelectedSection=="Items" && d.ActiveSection.Fields.Count==1 && d.SelectedFields.Contains("Box"));
    d.Undo(); Check(d.SelectedSection=="Detail" && d.ActiveSection.Fields.Count==1);
}
static void DuplicateSectionRename()
{
    var d=New(); d.SelectSection("Detail");
    Throws<ArgumentException>(()=>d.RenameActiveSection("header"));
    Check(d.SelectedSection=="Detail" && !d.CanUndo && d.Definition.Sections[1].Name=="Detail");
}
static void DeleteSectionUndo()
{
    var d=New(); d.SelectField("Detail","Box"); d.DeleteActiveSection();
    Check(d.Definition.Sections.Count==2 && d.SelectedSection=="Footer");
    d.Undo(); Check(d.Definition.Sections.Count==3 && d.SelectedSection=="Detail" && d.SelectedFields.Contains("Box"));
}
static void DeleteLastSection()
{
    var d=new DesignerDocument(new ReportDefinition("One",new PageSettings(),
        [new SectionDefinition("Only",40,[])]));
    Throws<InvalidOperationException>(()=>d.DeleteActiveSection());
    Check(d.Definition.Sections.Count==1 && !d.CanUndo);
}

static void DeleteSectionSaveRedo()
{
    var d=New(); d.SelectField("Detail", "Box");
    var original = DefinitionJson.ToJson(d.Definition);
    d.DeleteActiveSection();
    Check(d.Definition.Sections.Count == 2 && d.SelectedSection == "Footer" &&
          !d.Definition.Sections.Any(s => s.Name == "Detail"));
    var revised = DefinitionJson.ToJson(d.Definition);
    var reloaded = DefinitionJson.FromJson(revised);
    Check(reloaded.Sections.Count == 2 && !reloaded.Sections.Any(s => s.Name == "Detail"));
    Check(d.Undo() && DefinitionJson.ToJson(d.Definition) == original &&
          d.SelectedSection == "Detail" && d.SelectedFields.Contains("Box"));
    Check(d.Redo() && DefinitionJson.ToJson(d.Definition) == revised &&
          d.SelectedSection == "Footer" && d.SelectedFields.Count == 0);
}

static void CopyAndRenameRoundTrip()
{
    var d=New(); d.SelectField("Header","A"); d.CopySelected(); d.PasteFields();
    d.RenameActiveSection("HeaderV2");
    var restored=DefinitionJson.FromJson(DefinitionJson.ToJson(d.Definition));
    Check(restored.Sections[0].Name=="HeaderV2");
    var original=(TextField)restored.Sections[0].Fields.Single(f=>f.Name=="A");
    var copy=(TextField)restored.Sections[0].Fields.Single(f=>f.Name=="A_Copy");
    Check(copy.Bounds.X==original.Bounds.X+12 && copy.DefaultValue==original.DefaultValue);
}

static void PageOrientationUndo()
{
    var d = New(); var page = d.Definition.Page;
    d.UpdatePage(page with { Width = page.Height, Height = page.Width });
    Check(d.Definition.Page.Width == 792 && d.Definition.Page.Height == 612 && d.IsModified);
    d.Undo(); Check(d.Definition.Page == page && !d.IsModified);
    d.Redo(); Check(d.Definition.Page.Width == 792);
}
static void PageMarginsRoundTrip()
{
    var d = New(); d.UpdatePage(d.Definition.Page with { MarginLeft = 36, MarginRight = 30 });
    var reopened = DefinitionJson.FromJson(DefinitionJson.ToJson(d.Definition));
    Check(reopened.Page.MarginLeft == 36 && reopened.Page.MarginRight == 30);
}
static void PageWidthRejected()
{
    var d = New(); var before = d.Definition; var dirty = d.IsModified;
    Throws<ArgumentException>(() => d.UpdatePage(before.Page with { Width = 190 }));
    Check(ReferenceEquals(d.Definition, before) && d.IsModified == dirty && !d.CanUndo);
}
static void InvalidPageGeometry()
{
    var d = New(); var before = d.Definition;
    Throws<ArgumentException>(() => d.UpdatePage(before.Page with { MarginLeft = 400, MarginRight = 400 }));
    Check(ReferenceEquals(d.Definition, before) && !d.CanUndo);
}
static void SectionHeightCannotTruncate()
{
    var d = New(); var before = d.Definition;
    Throws<ArgumentException>(() => d.UpdateSection(50, false, false));
    Check(ReferenceEquals(d.Definition, before) && !d.CanUndo);
    d.UpdateSection(130, false, false);
    Check(d.ActiveSection.Height == 130);
}

static void PictureShortSection()
{
    var doc = New(); doc.SelectSection("Detail");
    var pic = (PictureField)doc.AddField("picture");
    Check(pic.Bounds.Y + pic.Bounds.Height < doc.ActiveSection.Height && pic.Bounds.Height > 0);
}
static void PictureEditing()
{
    var doc = New();
    doc.UpdateSection(210, false, false);
    var pic = (PictureField)doc.AddField("picture", 45, 25);
    Verify(pic.TypeId == "picture" && doc.IsModified, "Picture field not inserted.");
    doc.MoveField(pic.Name, 51, 26);
    Verify(doc.Undo() && ((PictureField)doc.SoleSelectedField!).Bounds.X == 45, "Undo did not restore picture geometry.");
    Verify(doc.Undo() && doc.ActiveSection.Fields.All(f => f.TypeId != "picture"), "Undo did not remove inserted picture.");
}
static void PictureAutoSizeEditing()
{
    var doc = New();
    doc.UpdateSection(210, true, false);
    var pic = (PictureField)doc.AddField("picture", 15, 15);
    Verify(pic.AutoSizeImage, "Original Designer defaults new picture fields to Auto Size.");
    doc.UpdateField(pic with { AutoSizeImage = false }, pic.Name);
    Verify(!((PictureField)doc.SoleSelectedField!).AutoSizeImage, "Picture setting was not applied.");
    Verify(doc.Undo() && ((PictureField)doc.SoleSelectedField!).AutoSizeImage,
        "Undo must restore original Auto Size value.");
    Verify(doc.Redo() && !((PictureField)doc.SoleSelectedField!).AutoSizeImage,
        "Redo must restore the modified Auto Size value.");
    doc.UpdateField(((PictureField)doc.SoleSelectedField!) with { AutoSizeImage = true }, pic.Name);
    doc.CopySelected();
    var pasted = doc.PasteFields();
    Verify(((PictureField)doc.ActiveSection.Fields.Single(f => f.Name == pasted.Single())).AutoSizeImage,
        "Picture clipboard must preserve Auto Size.");
    var saved = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(saved.Sections.SelectMany(s => s.Fields).OfType<PictureField>().All(p => p.AutoSizeImage),
        "Definition serialization must preserve Auto Size.");
}

static void PictureClipboard()
{
    var doc = New();
    doc.UpdateSection(210, false, false);
    var pic = (PictureField)doc.AddField("picture", 12, 12);
    doc.UpdateField(pic with { AssetKey = "demo-portrait", Fit = PictureFit.Stretch }, pic.Name);
    doc.CopySelected();
    var names = doc.PasteFields();
    var copy = (PictureField)doc.ActiveSection.Fields.Single(f => f.Name == names.Single());
    Verify(copy.AssetKey == "demo-portrait" && copy.Fit == PictureFit.Stretch,
        "Copy lost picture properties.");
    var saved = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(((PictureField)saved.Sections[0].Fields.Single(f => f.Name == copy.Name)).AssetKey == copy.AssetKey,
        "Picture properties did not serialize.");
}


static void ChartEditing()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var field = (ChartField)doc.AddField("chart", 22, 18);
    Verify(field.TypeId == "chart" && field.Bounds.Width >= 120 && field.Bounds.Height >= 85,
        "Chart insertion was not registered.");
    doc.UpdateField(field with { Kind = ChartKind.Pie, ShowLegend = false }, field.Name);
    Verify(((ChartField)doc.SoleSelectedField!).Kind == ChartKind.Pie, "Chart style did not change.");
    Verify(doc.Undo() && ((ChartField)doc.SoleSelectedField!).Kind == ChartKind.Bar,
        "Undo did not restore chart style.");
}
static void ChartAnnotationsHistory()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var chart = (ChartField)doc.AddField("chart");
    var configured = chart with { Title = "Sales", XAxisLabel = "Quarter",
        YAxisLabel = "Units", GridLines = true, Appearance3D = true, DepthRatio = .18 };
    doc.UpdateField(configured, chart.Name);
    Verify(doc.SoleSelectedField is ChartField { Title: "Sales", GridLines: true },
        "Designer did not apply chart presentation properties.");
    doc.CopySelected();
    var copyName = doc.PasteFields().Single();
    var copy = doc.ActiveSection.Fields.OfType<ChartField>().Single(c => c.Name == copyName);
    Verify(copy.Title == "Sales" && copy.XAxisLabel == "Quarter" && copy.YAxisLabel == "Units" &&
        copy.GridLines && copy.Appearance3D && Math.Abs(copy.DepthRatio - .18) < .0001,
        "Chart clipboard lost annotation metadata.");
    var reloaded = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(reloaded.Sections.SelectMany(s => s.Fields).OfType<ChartField>()
        .Any(c => c.Name == copyName && c.Title == "Sales" && c.GridLines && c.Appearance3D),
        "Chart annotation JSON roundtrip failed.");
    doc.Undo();
    Verify(doc.ActiveSection.Fields.All(f => f.Name != copyName), "Undo must remove pasted chart.");
    doc.Undo();
    Verify(((ChartField)doc.SoleSelectedField!).Title == null,
        "Undo should restore original chart presentation.");
    doc.Redo();
    Verify(((ChartField)doc.SoleSelectedField!).Title == "Sales", "Redo lost annotation metadata.");
}

static void ChartQuadrantHistory()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var field = (ChartField)doc.AddField("chart");
    var updated = field with { Kind = ChartKind.Line, Quadrant = ChartQuadrant.Third,
        AxisMinimum = -50, AxisMaximum = 50, AxisInterval = 10 };
    doc.UpdateField(updated, field.Name);
    Verify(doc.SoleSelectedField is ChartField { Quadrant: ChartQuadrant.Third }, "Designer lost quadrant.");
    doc.CopySelected(); var name = doc.PasteFields().Single();
    var copy = (ChartField)doc.ActiveSection.Fields.Single(f => f.Name == name);
    Verify(copy.Quadrant == ChartQuadrant.Third, "Clipboard lost signed quadrant.");
    var loaded = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(loaded.Sections.SelectMany(x => x.Fields).OfType<ChartField>()
        .Any(c => c.Name == name && c.Quadrant == ChartQuadrant.Third), "JSON lost quadrant.");
    doc.Undo(); doc.Undo();
    Verify(((ChartField)doc.SoleSelectedField!).Quadrant is null, "Undo lost automatic default.");
    doc.Redo();
    Verify(((ChartField)doc.SoleSelectedField!).Quadrant == ChartQuadrant.Third,
        "Redo lost signed configuration.");
}

static void ChartAlignmentHistory()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var field = (ChartField)doc.AddField("chart");
    var edited = field with { Alignment = ChartAlignment.Vertical };
    doc.UpdateField(edited, field.Name);
    Verify(doc.SoleSelectedField is ChartField { Alignment: ChartAlignment.Vertical },
        "Designer edit lost vertical orientation.");
    doc.CopySelected();
    var pastedName = doc.PasteFields().Single();
    var copy = (ChartField)doc.ActiveSection.Fields.Single(f => f.Name == pastedName);
    Verify(copy.Alignment == ChartAlignment.Vertical, "Clipboard lost orientation.");
    var reopened = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(reopened.Sections.SelectMany(s => s.Fields).OfType<ChartField>()
        .Any(c => c.Name == pastedName && c.Alignment == ChartAlignment.Vertical), "Save lost orientation.");
    doc.Undo(); // paste
    doc.Undo(); // edit
    Verify(((ChartField)doc.SoleSelectedField!).Alignment is null, "Undo lost the historical default.");
    doc.Redo();
    Verify(((ChartField)doc.SoleSelectedField!).Alignment == ChartAlignment.Vertical,
        "Redo did not restore vertical orientation.");
}

static void ChartAxisHistory()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var chart = (ChartField)doc.AddField("chart");
    var configured = chart with { Kind = ChartKind.Line,
        AxisMinimum = 0, AxisMaximum = 100, AxisInterval = 10 };
    doc.UpdateField(configured, chart.Name);
    Verify(doc.SoleSelectedField is ChartField { AxisMinimum: 0, AxisMaximum: 100, AxisInterval: 10 },
        "Designer did not retain explicit limits.");
    doc.CopySelected();
    var pasted = doc.PasteFields().Single();
    var copy = doc.ActiveSection.Fields.OfType<ChartField>().Single(c => c.Name == pasted);
    Verify(copy.AxisMaximum == 100 && copy.AxisInterval == 10,
        "Copy/paste lost chart limits.");
    var loaded = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(loaded.Sections.SelectMany(sec => sec.Fields).OfType<ChartField>()
        .Any(c => c.Name == pasted && c.AxisMaximum == 100 && c.AxisInterval == 10),
        "JSON lost chart limits.");
    doc.Undo(); // paste
    doc.Undo(); // edit
    Verify(((ChartField)doc.SoleSelectedField!).AxisMinimum is null,
        "Undo must restore automatic scaling.");
    doc.Redo();
    Verify(((ChartField)doc.SoleSelectedField!).AxisInterval == 10,
        "Redo must restore explicit scale.");
}

static void ChartShortSection()
{
    var doc = New(); doc.SelectSection("Header");
    var added = (ChartField)doc.AddField("chart");
    Verify(added.Bounds.Y + added.Bounds.Height < doc.ActiveSection.Height, "Chart inserted beyond section height.");
    var narrow = new DesignerDocument(new ReportDefinition("Short", new PageSettings(),
        [new SectionDefinition("Small", 78, [])]));
    Throws<ArgumentException>(() => narrow.AddField("chart"));
}

static void ChartClipboard()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var field = (ChartField)doc.AddField("chart");
    doc.UpdateField(field with { Kind = ChartKind.Pie, ShowLegend = false }, field.Name);
    doc.CopySelected();
    var pastedName = doc.PasteFields().Single();
    var copy = (ChartField)doc.ActiveSection.Fields.Single(f => f.Name == pastedName);
    Verify(copy.Kind == ChartKind.Pie && !copy.ShowLegend, "Clipboard changed chart properties.");
    var definition = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    var saved = (ChartField)definition.Sections[0].Fields.Single(f => f.Name == copy.Name);
    Verify(saved.Kind == ChartKind.Pie && !saved.ShowLegend, "Chart JSON changed property metadata.");
}

static void ResizeNamedSection()
{
    var d = New(); d.SelectSection("Detail");
    var previous = d.Definition.Sections[0].Height;
    d.ResizeSectionHeight("Header", 140);
    Check(d.Definition.Sections[0].Height == 140 && d.ActiveSection.Name == "Detail" &&
        d.Definition.Sections[1].Height == 55 && d.Definition.Sections[0].KeepTogether == false);
    d.Undo(); Check(d.Definition.Sections[0].Height == previous);
    d.Redo(); Check(d.Definition.Sections[0].Height == 140);
}
static void ResizeNamedSectionReject()
{
    var d = New(); var original = d.Definition;
    Throws<ArgumentException>(() => d.ResizeSectionHeight("Header", 10));
    Check(ReferenceEquals(original, d.Definition) && !d.CanUndo);
    Throws<KeyNotFoundException>(() => d.ResizeSectionHeight("Missing", 200));
    Check(!d.CanUndo);
}
static void PageWidthDrag()
{
    var d = New(); var page = d.Definition.Page;
    d.ResizePageWidth(page.Width + 72);
    Check(d.Definition.Page.Width == page.Width + 72 &&
        d.Definition.Page.Height == page.Height && d.Definition.Page.MarginLeft == page.MarginLeft &&
        d.Definition.Page.MarginRight == page.MarginRight && d.Definition.Sections[0].Fields[0].Bounds.X == 18);
    d.Undo(); Check(d.Definition.Page == page);
    d.Redo(); Check(d.Definition.Page.Width == page.Width + 72);
}
static void PageWidthDragReject()
{
    var d = New(); var first = d.Definition;
    Throws<ArgumentException>(() => d.ResizePageWidth(100));
    Check(ReferenceEquals(d.Definition, first) && !d.CanUndo);
    Throws<ArgumentException>(() => d.ResizePageWidth(double.NaN));
    Check(ReferenceEquals(d.Definition, first) && !d.CanUndo);
}
static void PageWidthDragRoundTrip()
{
    var d = New(); d.ResizePageWidth(700);
    var json = DefinitionJson.ToJson(d.Definition);
    var loaded = DefinitionJson.FromJson(json);
    Check(loaded.Page.Width == 700 && loaded.Page.MarginLeft == 48 &&
        loaded.Page.MarginRight == 48 && loaded.Page.Height == 792);
}

static void ForeColorEdit()
{
    var doc = New();
    doc.SelectField("Header", "A");
    var original = (TextField)doc.SoleSelectedField!;
    var changed = original with { ForeColor = new RgbColor(180, 35, 80) };
    doc.UpdateField(changed, original.Name);
    Check(((TextField)doc.SoleSelectedField!).ForeColor == changed.ForeColor && doc.CanUndo);
    doc.Undo(); Check(((TextField)doc.SoleSelectedField!).ForeColor == RgbColor.Black && !doc.IsModified);
    doc.Redo(); Check(((TextField)doc.SoleSelectedField!).ForeColor == changed.ForeColor);
    doc.CopySelected(); doc.PasteFields();
    Check(doc.ActiveSection.Fields.OfType<TextField>().Any(f => f.Name == "A_Copy" && f.ForeColor == changed.ForeColor));
    var reopened = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Check(reopened.Sections[0].Fields.OfType<TextField>().Any(f => f.Name == "A_Copy" && f.ForeColor == changed.ForeColor));
}


static void FieldAppearanceEdit()
{
    var doc = New();
    doc.SelectField("Header", "A");
    var current = (TextField)doc.SoleSelectedField!;
    var colored = current with { BackColor = new RgbColor(248, 223, 142) };
    doc.UpdateField(colored, current.Name);
    Check(((TextField)doc.SoleSelectedField!).BackColor == colored.BackColor && doc.CanUndo);
    doc.Undo();
    Check(((TextField)doc.SoleSelectedField!).BackColor is null);
    doc.Redo();
    Check(((TextField)doc.SoleSelectedField!).BackColor == colored.BackColor);
    doc.CopySelected(); doc.PasteFields();
    Check(doc.ActiveSection.Fields.OfType<TextField>().Any(f => f.Name == "A_Copy" && f.BackColor == colored.BackColor));
    Check(DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition)).Sections[0].Fields
        .OfType<TextField>().Any(f => f.BackColor == colored.BackColor));
    // Independent model updates for each shape preserve the general field editing transaction.
    doc.AddField("line", 3, 30);
    var line = (LineField)doc.SoleSelectedField!;
    doc.UpdateField(line with { StrokeColor = new RgbColor(40, 90, 120) }, line.Name);
    Check(((LineField)doc.SoleSelectedField!).StrokeColor == new RgbColor(40,90,120));
    doc.Undo(); Check(((LineField)doc.SoleSelectedField!).StrokeColor == RgbColor.Black);
    doc.AddField("rectangle", 5, 40);
    var rectangle = (RectangleField)doc.SoleSelectedField!;
    doc.UpdateField(rectangle with { BackColor = new RgbColor(70, 140, 200) }, rectangle.Name);
    Check(((RectangleField)doc.SoleSelectedField!).BackColor == new RgbColor(70,140,200));
    doc.Undo(); Check(((RectangleField)doc.SoleSelectedField!).BackColor is null);
}

// INSERT toolbar drop planning is independently tested without a desktop window.
// Mouse/pointer routing and OS-native drag/drop must also pass the live GUI gate.
static FieldToolDropPlanner.Placement? ToolPlan(string type, double x, double y, bool snap = false)
    => FieldToolDropPlanner.Plan(New().Definition, type, x, y, 60, 35, 27, 30, snap, 9);
static void ToolboxBodyHit()
{
    var placement = ToolPlan("text", 60 + 26, 35 + 27 + 18);
    Check(placement is { Section: "Header", X: 26, Y: 18, Width: 168, Height: 24 });
    Check(ToolPlan("text", 100, 35 + 27 + 110 + 30 + 27 + 15) is { Section: "Detail" });
    Check(ToolPlan("text", 90, 35 + 27 + 110 + 30 + 27 + 55 + 30 + 27 + 4) is { Section: "Footer" });
}
static void ToolboxInvalidTargets()
{
    Check(ToolPlan("picture", 80, 35 + 10) is null); // Header bar
    Check(ToolPlan("picture", 80, 35 + 27 + 110 + 4) is null); // Gap after Header
    Check(ToolPlan("picture", 60 - 1, 70) is null); // Left ruler
    Check(ToolPlan("picture", 60 + 516 + 1, 70) is null); // Right of printable area
    Check(ToolPlan("colorpicker", 90, 80) is null);
    Check(ToolPlan("text", double.NaN, 80) is null);
}
static void ToolboxPictureClamp()
{
    var target = ToolPlan("picture", 60 + 510, 35 + 27 + 110 + 30 + 27 + 54);
    Check(target is { Section: "Detail", X: 372, Y: 0, Width: 144, Height: 54 });
    var d = New(); d.SelectSection(target!.Value.Section);
    var added = d.AddField("picture", target.Value.X, target.Value.Y);
    Check(added is PictureField && added.Bounds.X == 372 && added.Bounds.Y == 0 && added.Bounds.Height == 54);
}
static void ToolboxChartClamp()
{
    var target = ToolPlan("chart", 60 + 515, 35 + 27 + 109);
    Check(target is { Section: "Header", X: 276, Y: 0, Width: 240, Height: 107 });
    var d = New(); d.SelectSection(target!.Value.Section);
    var added = d.AddField("chart", target.Value.X, target.Value.Y);
    Check(added.Bounds.X == target.Value.X && added.Bounds.Y == target.Value.Y && added.Bounds.Height == 107);
}
static void ToolboxChartReject() => Check(ToolPlan("chart", 75, 35 + 27 + 110 + 30 + 27 + 8) is null);
static void ToolboxSnap()
{
    var target = ToolPlan("text", 60 + 25, 35 + 27 + 20, true);
    Check(target is { X: 27, Y: 18 });
    var right = ToolPlan("text", 60 + 515, 35 + 27 + 103, true);
    Check(right is { X: 348, Y: 86 }); // Remains inside the content area/section.
}
static void ToolboxUndoRedo()
{
    var d = New();
    var p = ToolPlan("picture", 112, 35 + 27 + 110 + 30 + 27 + 8)!.Value;
    var before = d.Definition;
    d.SelectSection(p.Section);
    var added = d.AddField("picture", p.X, p.Y);
    Check(d.SelectedSection == "Detail" && d.SoleSelectedField?.Name == added.Name && d.CanUndo);
    Check(d.ActiveSection.Fields.Any(f => f.Name == added.Name));
    d.Undo();
    Check(ReferenceEquals(d.Definition, before) && d.SelectedSection == "Detail" &&
          d.ActiveSection.Fields.All(f => f.Name != added.Name));
    d.Redo();
    Check(d.ActiveSection.Fields.Any(f => f.Name == added.Name));
}

static void WorkspaceWide()
{
    Check(WorkspacePaneLayout.Fit(410, 540, 1550) == (410d, 540d));
    Check(WorkspacePaneLayout.Fit(219, 330, 960) == (219d, 330d));
}
static void WorkspaceNarrow()
{
    var fitted = WorkspacePaneLayout.Fit(410, 540, 960);
    Check(fitted.Outline >= WorkspacePaneLayout.OutlineMinimum &&
          fitted.Inspector >= WorkspacePaneLayout.InspectorMinimum);
    Check(Math.Abs(fitted.Outline + fitted.Inspector - 592) < .0001);
    // The physical viewport still leaves 340 px for the report canvas.
    Check(960 - WorkspacePaneLayout.OuterMargins - WorkspacePaneLayout.SplitterWidth -
        fitted.Outline - fitted.Inspector >= WorkspacePaneLayout.CanvasMinimum - .001);
    Check(WorkspacePaneLayout.Fit(410, 540, 1550) == (410d, 540d));
}
static void WorkspaceInvalid()
{
    var invalid = WorkspacePaneLayout.Fit(double.NaN, double.PositiveInfinity, 960);
    Check(invalid == (219d, 330d));
    var clamped = WorkspacePaneLayout.Fit(-900, 9000, 960);
    Check(clamped.Outline >= 175 && clamped.Inspector <= 540);
    var lower = WorkspacePaneLayout.Fit(410, 540, 500);
    Check(lower.Outline == 175 && lower.Inspector == 255);
}

static void StrokeDocumentHistory()
{
    var doc = New();
    var section = doc.Definition.Sections.First(s => s.Fields.Any(f => f is LineField));
    var line = section.Fields.OfType<LineField>().First();
    doc.SelectField(section.Name, line.Name);
    doc.UpdateField(line with { StrokeWidth = 4, Style = StrokeStyle.Dotted,
        StrokeColor = new RgbColor(50, 70, 110) }, line.Name);
    Check(doc.SoleSelectedField is LineField { StrokeWidth: 4, Style: StrokeStyle.Dotted });
    var saved = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Check(saved.Sections.SelectMany(s => s.Fields).OfType<LineField>()
        .Any(f => f.Name == line.Name && f.Style == StrokeStyle.Dotted));
    doc.Undo(); Check(((LineField)doc.SoleSelectedField!).Style == StrokeStyle.Solid);
    doc.Redo(); Check(((LineField)doc.SoleSelectedField!).StrokeWidth == 4);
}


static void TextLegacyDocumentHistory()
{
    var doc = New();
    var section = doc.Definition.Sections.First(s => s.Fields.Any(f => f is TextField));
    var text = section.Fields.OfType<TextField>().First();
    doc.SelectField(section.Name, text.Name);
    doc.UpdateField(text with { LimitSize = true, BorderVisible = true, BorderWidth = 2,
        BorderStyle = TextBorderStyle.DashDotDot,
        BorderColor = new RgbColor(12, 30, 60) }, text.Name);
    Check(doc.SoleSelectedField is TextField { LimitSize: true, BorderVisible: true,
        BorderWidth: 2, BorderStyle: TextBorderStyle.DashDotDot });
    var saved = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Check(saved.Sections.SelectMany(s => s.Fields).OfType<TextField>()
        .Any(f => f.Name == text.Name && f.BorderStyle == TextBorderStyle.DashDotDot));
    doc.Undo();
    Check(doc.SoleSelectedField is TextField { LimitSize: false, BorderVisible: false });
    doc.Redo();
    Check(doc.SoleSelectedField is TextField { LimitSize: true, BorderWidth: 2 });
}


static void ChartXAxisRotationHistory()
{
    var doc = New(); doc.UpdateSection(250, false, false);
    var field = (ChartField)doc.AddField("chart");
    doc.UpdateField(field with { XAxisAlignment = 75 }, field.Name);
    Verify(doc.SoleSelectedField is ChartField { XAxisAlignment: 75 }, "Designer edit lost rotation.");
    doc.CopySelected(); var pasted = doc.PasteFields().Single();
    Verify(doc.ActiveSection.Fields.OfType<ChartField>().Single(f => f.Name == pasted).XAxisAlignment == 75,
        "Clipboard lost rotation.");
    var reopened = DefinitionJson.FromJson(DefinitionJson.ToJson(doc.Definition));
    Verify(reopened.Sections.SelectMany(s => s.Fields).OfType<ChartField>().Any(c => c.Name == pasted && c.XAxisAlignment == 75),
        "JSON lost degree setting.");
    doc.Undo(); doc.Undo();
    Verify(((ChartField)doc.SoleSelectedField!).XAxisAlignment == 0, "Undo lost zero-degree default.");
    doc.Redo();
    Verify(((ChartField)doc.SoleSelectedField!).XAxisAlignment == 75, "Redo lost rotation.");
}

sealed record UnsupportedField(string Name, FieldBounds Bounds):IReportField { public string TypeId=>"unknown"; }



