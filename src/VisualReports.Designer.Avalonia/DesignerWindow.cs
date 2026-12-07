using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Automation;
using Avalonia.Threading;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using VisualReports.Core;
using VisualReports.Charts;
using VisualReports.Designer.Model;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Rendering.Skia;
using VisualReports.Samples;
using VisualReports.Preview.Avalonia;
using VisualReports.Designer.Avalonia.Properties;
using Avalonia.Media.Imaging;
using Avalonia.Styling;

namespace VisualReports.Designer.Avalonia;

/// <summary>Full-document, multi-section visual editor for developer-directed report definitions.</summary>
/// <remarks>
/// This is a controlled UX reconstruction increment, not an accepted production designer.
/// All sections remain visible together and each field uses the same point-based geometry as the
/// reporting definition. The legacy VB6 designer, website examples and help are the parity baseline.
/// </remarks>
public sealed partial class DesignerWindow : Window
{
    private const double LeftRuler = 60;
    private const double TopRuler = 35;
    private const double SectionTitleHeight = 27;
    private const double SectionGap = 30; // 28pt readable, full-width section drag target
    private const double CanvasInset = 16;
    private readonly DesignerDocument _document = new(SampleDefinition());
    private readonly ListBox _sections = new() { MinHeight = 115, MaxHeight = 175 };
    private readonly ListBox _fields = new() { MinHeight = 105, VerticalAlignment = VerticalAlignment.Stretch };
    // Keep navigation and the Fields list in separate grid rows/scrolling regions.
    // A nested Fields scrollbar inside an outer pane scrollbar was clipped on Windows.
    private readonly ScrollViewer _outlineScroll = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        BringIntoViewOnFocusChange = true
    };
    private readonly Dictionary<string, Border> _visibleSectionHeaders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Canvas _surfaceHost = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly Canvas _surface = new() { Background = new SolidColorBrush(Color.Parse("#E6EAF0")), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly StackPanel _preview = new() { Spacing = 15, Margin = new Thickness(22) };
    private readonly ScrollViewer _previewScroll = new()
    {
        HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
    };
    private readonly List<(Canvas Host, Border Page, double Width, double Height)> _previewPages = [];
    // Avalonia Bitmap owns native resources. A canvas rebuild must release the old
    // designer pictures instead of leaving detached image controls to GC finalization.
    private readonly Dictionary<string, Bitmap> _designerPictureCache = new(StringComparer.Ordinal);
    private readonly TextBlock _status = new() { Text = "Ready", Margin = new Thickness(12, 6) };
    private readonly TextBlock _documentLabel = new() { FontWeight = FontWeight.SemiBold, FontSize = 13 };
    private Grid? _workspaceGrid;
    private double _desiredOutlineWidth;
    private double _desiredInspectorWidth;
    private void FitWorkspace()
    {
        if (_workspaceGrid is null || ClientSize.Width <= 0) return;
        var fitted = WorkspacePaneLayout.Fit(
            _desiredOutlineWidth, _desiredInspectorWidth, ClientSize.Width);
        if (Math.Abs(_workspaceGrid.ColumnDefinitions[0].Width.Value - fitted.Outline) > 0.1)
            _workspaceGrid.ColumnDefinitions[0].Width = new GridLength(fitted.Outline);
        if (Math.Abs(_workspaceGrid.ColumnDefinitions[4].Width.Value - fitted.Inspector) > 0.1)
            _workspaceGrid.ColumnDefinitions[4].Width = new GridLength(fitted.Inspector);
    }
    private readonly TabControl _tabs = new();
    private readonly ComboBox _zoomPicker = new() { Width = 114, MinHeight = 30 };
    private readonly ScrollViewer _designScroll = new()
    {
        HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
    };
    private readonly ComboBox _inspectorObjectPicker = new() { MinHeight = 31, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly IdePropertyGrid _propertyGrid;
    private sealed record InspectorObject(string Kind, string Section, string? Field)
    {
        public override string ToString() => Kind switch
        {
            "Page" => "Page  —  Report settings",
            "Section" => $"Section  —  {Section}",
            "Multiple" => $"Multiple fields  —  {Section}",
            _ => $"{Field}  —  {Section} / Field"
        };
    }
    private readonly ComboBox _paperPicker = new() { MinHeight = 30 };
    private readonly ComboBox _orientationPicker = new() { MinHeight = 30 };
    private readonly TextBox _pageWidth = new();
    private readonly TextBox _pageHeight = new();
    private readonly TextBox _pageLeft = new();
    private readonly TextBox _pageRight = new();
    private readonly TextBox _pageTop = new();
    private readonly TextBox _pageBottom = new();
    private MeasurementUnit _unit = MeasurementUnit.Inches;
    private readonly ComboBox _unitPicker = new() { Width = 128, MinHeight = 30 };
    private readonly TextBox _gridSpacing = new();
    private double _snapStepPoints = 9; // 1/8 inch default; user-editable designer preference.
    private readonly TextBlock _workspaceUnitsLabel = new()
    {
        VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.Medium, Foreground = Brushes.DimGray
    };
    private bool _pageFirst;
    private bool _fitWidth = true;
    private double _zoom = 1.0;
    private bool _closingApproved;
    // Property editors commit on Enter/LostFocus. Ctrl+S must commit the focused editor
    // synchronously before Save freezes the immutable report revision.
    private readonly Dictionary<TextBox, Action> _textEditorCommits = new();
    private int _rejectedPropertyEditVersion;
    private bool _unresolvedPropertyValidationError;

    private string? _documentFileName;
    private string? _documentLocalPath;
    // SHA-256 of local report bytes when last opened or successfully saved.
    private byte[]? _documentLocalFingerprint;
    // Async file pickers must not mark a newer or different document revision as saved.
    private int _documentEpoch;
    private void OpenDocument(ReportDefinition definition)
    {
        _documentEpoch++;
        _documentLocalFingerprint = null;
        _document.Open(definition);
    }
    private readonly TextBox _fieldName = new();
    private readonly TextBox _fieldX = new();
    private readonly TextBox _fieldY = new();
    private readonly TextBox _fieldWidth = new();
    private readonly TextBox _fieldHeight = new();
    private readonly TextBox _defaultText = new();
    private readonly TextBox _fontSize = new();
    private readonly Button _foreColorButton = new() { MinHeight = 26, HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly Border _foreColorSwatch = new() { Width = 19, Height = 17, BorderBrush = Brushes.Gray,
        BorderThickness = new Thickness(1) };
    private readonly TextBlock _foreColorHex = new() { FontSize = 11.5 };
    private readonly Button _backColorButton = new() { MinHeight = 26, HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly Border _backColorSwatch = new() { Width = 18, Height = 17,
        BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
    private readonly TextBlock _backColorHex = new() { FontSize = 11.5 };
    private readonly Button _clearBackColorButton = new() { Content = "×", Width = 28, MinHeight = 26 };
    private readonly StackPanel _backColorEditor = new() { Orientation = Orientation.Horizontal, Spacing = 4 };
    private readonly Button _lineColorButton = new() { MinHeight = 26, HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly Border _lineColorSwatch = new() { Width = 18, Height = 17,
        BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
    private readonly TextBlock _lineColorHex = new() { FontSize = 11.5 };
    private readonly TextBox _strokeWidth = new();
    private readonly ComboBox _strokeStyle = new() { MinHeight = 30 };
    private readonly CheckBox _borderVisible = new() { Content = "Show border" };
    private readonly ComboBox _textBorderStyle = new() { MinHeight = 30 };
    private readonly CheckBox _textLimitSize = new() { Content = "Limit size" };
    private readonly ComboBox _fontFamily = new() { MinHeight = 30 };
    private readonly ComboBox _textJustification = new() { MinHeight = 30 };
    private readonly CheckBox _textWordWrap = new() { Content = "Wrap text" };
    private readonly CheckBox _fieldBold = new() { Content = "Bold" };
    private readonly CheckBox _fieldItalic = new() { Content = "Italic" };
    private readonly CheckBox _fieldUnderline = new() { Content = "Underline" };
    private readonly TextBox _pictureAsset = new();
    private readonly ComboBox _pictureFit = new() { MinHeight = 30 };
    private readonly CheckBox _pictureAutoSizeImage = new() { Content = "Auto Size Image" };
    private readonly ComboBox _chartKind = new() { MinHeight = 30 };
    private readonly ComboBox _chartAlignment = new() { MinHeight = 30 };
    private readonly ComboBox _chartQuadrant = new() { MinHeight = 30 };
    private readonly CheckBox _chartShowLegend = new() { Content = "Show category labels", IsChecked = true };
    private readonly TextBox _chartTitle = new();
    private readonly TextBox _chartXAxis = new();
    private readonly TextBox _chartYAxis = new();
    private readonly CheckBox _chartGrid = new() { Content = "Grid lines" };
    private readonly CheckBox _chartAppearance3D = new() { Content = "3-D appearance" };
    private readonly TextBox _chartDepthRatio = new();
    private readonly CheckBox _chartManualAxis = new() { Content = "Use custom axis limits" };
    private readonly TextBox _chartAxisMinimum = new();
    private readonly TextBox _chartAxisMaximum = new();
    private readonly TextBox _chartAxisInterval = new();
    private readonly TextBox _chartXAxisAlignment = new();
    private static readonly IReadOnlyList<SampleCase> GallerySamples =
        SampleCatalog.All.Concat(PublicDataShowcase.All).ToArray();
    private readonly ComboBox _galleryPicker = new() { MinHeight = 32 };
    private SampleCase? _galleryCase;
    private readonly TextBox _sectionHeight = new();
    private readonly TextBox _sectionName = new();
    private readonly CheckBox _keepTogether = new() { Content = "Keep together" };
    private readonly CheckBox _expandable = new() { Content = "Expandable" };
    private readonly TextBlock _previewLabel = new();
    private readonly CheckBox _gridToggle = new() { Content = "Grid", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _snapToggle = new() { Content = "Snap 6 pt", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    // Responsive toolbar captions are presentation-only: command identity, bindings,
    // keyboard access, tooltips and automation names remain stable at every width.
    private readonly List<TextBlock> _toolbarPrimaryCaptions = [];
    private readonly List<TextBlock> _toolbarInsertCaptions = [];
    // Toolbar controls reflect actual editing eligibility: a visible command must never masquerade as implemented.
    private Button? _undoCommand;
    private Button? _redoCommand;
    private Button? _deleteCommand;
    private Button? _insertTextCommand;
    private MenuItem? _undoMenuItem;
    private MenuItem? _redoMenuItem;
    private MenuItem? _deleteMenuItem;
    private MenuItem? _cutMenuItem;
    private MenuItem? _copyMenuItem;
    private MenuItem? _pasteMenuItem;
    private Button? _sectionUpButton;
    private Button? _sectionDownButton;
    // One contextual Delete command for fields and sections; both require confirmation.
    private bool _deletionPromptOpen;
    private readonly List<Button> _alignCommands = [];
    private readonly List<MenuItem> _alignMenuItems = [];
    private ToggleButton? _boldToggle;
    private ToggleButton? _italicToggle;
    private ToggleButton? _underlineToggle;
    private readonly List<ToggleButton> _textAlignCommands = [];
    private readonly List<MenuItem> _textFormatMenuItems = [];
    private readonly List<Button> _sizeCommands = [];
    private readonly List<Button> _distributionCommands = [];
    private readonly List<Button> _layerCommands = [];
    private readonly List<MenuItem> _sizeMenuItems = [];
    private readonly List<MenuItem> _distributionMenuItems = [];
    private readonly List<MenuItem> _layerMenuItems = [];
    private readonly Dictionary<string, Border> _visibleFields = new(StringComparer.OrdinalIgnoreCase);
    // Selection-only edits keep the original canvas controls and decoded pictures alive.
    // Geometry/content edits still rebuild the full canvas from the validated definition.
    private readonly Dictionary<string, List<Border>> _visibleFieldHandles = new(StringComparer.OrdinalIgnoreCase);
    private ReportDefinition? _drawnDefinition;
    private string? _drawnSection;
    private bool _syncing;
    private Gesture? _gesture;
    private sealed record Gesture(string Field, string Section, Point Start,
        ResizeHandle? Handle, FieldBounds Original,
        Dictionary<string, (Border Frame, double Left, double Top)> Visuals);
    private sealed record SectionHeightDrag(string Section, double StartY, double OriginalHeight,
        double GripTop, Border Grip);
    private sealed record PageWidthDrag(double StartX, double OriginalWidth, double GripLeft, Border Grip);
    // In-process only: dragging an INSERT command copies a field template into a target section.
    // Moving existing canvas fields remains a separate, already-supported pointer gesture.
    private sealed record ToolboxDrag(DesignerWindow Origin, string FieldType);
    private static readonly DataFormat<ToolboxDrag> ToolboxDragFormat =
        DataFormat.CreateInProcessFormat<ToolboxDrag>("visualreports-field-tool");
    private readonly Border _toolboxDropPreview = new()
    {
        BorderBrush = new SolidColorBrush(Color.Parse("#1478BC")),
        BorderThickness = new Thickness(2),
        Background = new SolidColorBrush(Color.Parse("#243A9EDD")),
        IsHitTestVisible = false,
        IsVisible = false
    };
    private PageWidthDrag? _pageWidthDrag;
    private SectionHeightDrag? _sectionHeightDrag;

    /// <summary>Create the designer with the entire report visible on one scrollable design surface.</summary>
    public DesignerWindow()
    {
        _propertyGrid = new IdePropertyGrid(_inspectorObjectPicker);
        // UIA metadata supplements existing Fluent native focus/navigation. It does not
        // change editing shortcuts, report semantics, or the visible UI design.
        AutomationProperties.SetName(_galleryPicker, "Choose sample report");
        AutomationProperties.SetHelpText(_galleryPicker, "Select a sample, then choose Open sample or Run sample preview.");
        AutomationProperties.SetName(_unitPicker, "Design workspace units");
        AutomationProperties.SetName(_zoomPicker, "Design workspace zoom");
        AutomationProperties.SetName(_status, "Designer status");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        AutomationProperties.SetName(_documentLabel, "Current report and unsaved changes");
        var colorEditor = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center };
        colorEditor.Children.Add(_foreColorSwatch);
        colorEditor.Children.Add(_foreColorHex);
        colorEditor.Children.Add(new TextBlock { Text = "…", FontSize = 16 });
        _foreColorButton.Content = colorEditor;
        ToolTip.SetTip(_foreColorButton, "Choose foreground color (opaque RGB)");
        _foreColorButton.Click += async (_, _) => await OpenForeColorDialogAsync();
        var backgroundCell = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center };
        backgroundCell.Children.Add(_backColorSwatch);
        backgroundCell.Children.Add(_backColorHex);
        _backColorButton.Content = backgroundCell;
        _backColorButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        _backColorEditor.Children.Add(_backColorButton);
        _backColorEditor.Children.Add(_clearBackColorButton);
        ToolTip.SetTip(_backColorButton, "Choose a background fill color");
        ToolTip.SetTip(_clearBackColorButton, "Clear fill (transparent)");
        _backColorButton.Click += async (_, _) => await OpenBackColorDialogAsync();
        _clearBackColorButton.Click += (_, _) => ClearBackColor();
        var lineCell = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center };
        lineCell.Children.Add(_lineColorSwatch);
        lineCell.Children.Add(_lineColorHex);
        _lineColorButton.Content = lineCell;
        _lineColorButton.Click += async (_, _) => await OpenLineColorDialogAsync();
        ToolTip.SetTip(_lineColorButton, "Choose stroke color or text/rectangle border color");
        Title = ProductIdentity.Name;
        // Load the same stable product icon across supported desktop platforms.
        using (var iconStream = global::Avalonia.Platform.AssetLoader.Open(
            new Uri("avares://VisualReports.Designer.Avalonia/Assets/VisualReports.png")))
            Icon = new WindowIcon(iconStream);
        Width = 1550; Height = 940; MinWidth = 960; MinHeight = 600;
        Background = new SolidColorBrush(Color.Parse("#F4F6F9"));
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(13, 6, 13, 5) };
        var heading = new StackPanel { Spacing = 3 };
        heading.Children.Add(new TextBlock { Text = ProductIdentity.Name.ToUpperInvariant(), FontSize = 19, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse("#193653")) });
        heading.Children.Add(new TextBlock { Text = "Developer-directed report designer  •  sections are reusable, not automatically printed", FontSize = 12, Foreground = Brushes.DimGray });
        header.Children.Add(heading);
        _documentLabel.VerticalAlignment = VerticalAlignment.Center; _documentLabel.Foreground = Brushes.DimGray;
        Grid.SetColumn(_documentLabel, 1); header.Children.Add(_documentLabel);
        Grid.SetRow(header, 0); root.Children.Add(header);

        // Original Designer.frm documents a menu + 26-slot icon toolbar (New/Open/Save,
        // formatting, alignment, section, label/text/picture/line/shape/chart). We retain
        // its information hierarchy, but ONLY enable commands backed by the implementation.
        // All visible field insertion controls have implemented handlers, PDF output, and preview adapters.
        var commands = BuildCommandSurface();
        Grid.SetRow(commands, 1); root.Children.Add(commands);

        var paneWidths = Services.WorkspacePaneSettings.Load();
        _desiredOutlineWidth = paneWidths.Outline;
        _desiredInspectorWidth = paneWidths.Inspector;
        var main = new Grid { ColumnDefinitions = new ColumnDefinitions(
            $"{paneWidths.Outline.ToString(CultureInfo.InvariantCulture)},6,*,6,{paneWidths.Inspector.ToString(CultureInfo.InvariantCulture)}"),
            Margin = new Thickness(8, 0, 8, 4) };
        _workspaceGrid = main;
        // Fixed user preferences can exceed the viewport after moving the window
        // to a smaller display. Fit visible columns without forgetting those
        // preferences; an explicit splitter drag is the only resize that saves.
        SizeChanged += (_, _) => FitWorkspace();
        Opened += (_, _) => FitWorkspace();
        main.ColumnDefinitions[0].MinWidth = 175;
        main.ColumnDefinitions[2].MinWidth = 340;
        main.ColumnDefinitions[4].MinWidth = 255;
        var outlineSplitter = new GridSplitter { Width = 6, Background = new SolidColorBrush(Color.Parse("#D7DEE6")) };
        var inspectorSplitter = new GridSplitter { Width = 6, Background = new SolidColorBrush(Color.Parse("#D7DEE6")) };
        ToolTip.SetTip(outlineSplitter, "Drag to resize the report outline; width is remembered.");
        AutomationProperties.SetName(outlineSplitter, "Resize report outline width");
        AutomationProperties.SetName(inspectorSplitter, "Resize Properties panel width");
        ToolTip.SetTip(inspectorSplitter, "Drag to resize the Properties panel; width is remembered.");
        Grid.SetColumn(outlineSplitter, 1); main.Children.Add(outlineSplitter);
        Grid.SetColumn(inspectorSplitter, 3); main.Children.Add(inspectorSplitter);
        outlineSplitter.DragCompleted += (_, _) =>
        {
            _desiredOutlineWidth = main.ColumnDefinitions[0].Width.Value;
            _desiredInspectorWidth = main.ColumnDefinitions[4].Width.Value;
            FitWorkspace();
        };
        inspectorSplitter.DragCompleted += (_, _) =>
        {
            _desiredOutlineWidth = main.ColumnDefinitions[0].Width.Value;
            _desiredInspectorWidth = main.ColumnDefinitions[4].Width.Value;
            FitWorkspace();
        };
        Closed += (_, _) =>
        {
            Services.WorkspacePaneSettings.Save(_desiredOutlineWidth, _desiredInspectorWidth);
            ReleaseDesignerPictureBitmaps();
            foreach (var page in _previewPages) PreviewPageCanvas.DisposePage(page.Page);
            _previewPages.Clear();
        };
        var left = new Grid { RowDefinitions = new RowDefinitions("3*,Auto,2*,Auto"),
            Margin = new Thickness(5, 7, 8, 0), RowSpacing = 7 };
        var topOutline = new StackPanel { Spacing = 9 };
        topOutline.Children.Add(TitleLabel("SAMPLE GALLERY"));
        foreach (var sample in GallerySamples) _galleryPicker.Items.Add(sample.Title);
        _galleryPicker.SelectedIndex = 0;
        topOutline.Children.Add(_galleryPicker);
        topOutline.Children.Add(Action("Open sample", async () => await OpenGallerySampleAsync()));
        var runPreviewButton = Action("Run sample preview", async () => await OpenSamplePrintPreviewAsync());
        ToolTip.SetTip(runPreviewButton, "Execute the selected C# sample with real PrintSection calls, then open paginated Print Preview.");
        topOutline.Children.Add(runPreviewButton);
        topOutline.Children.Add(Muted("Newly authored runnable samples; original .vrd archives remain reference evidence."));
        topOutline.Children.Add(TitleLabel("REPORT STRUCTURE"));
        topOutline.Children.Add(Muted("All sections are visible together in the design workspace."));
        AutomationProperties.SetName(_sections, "Report section outline");
        topOutline.Children.Add(_sections);
        var sectionTools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        _sectionUpButton = Action("↑ Up", () => MoveSection(-1));
        _sectionDownButton = Action("↓ Down", () => MoveSection(1));
        ToolTip.SetTip(_sectionUpButton, "Move active section earlier in the design outline (not its execution schedule)");
        ToolTip.SetTip(_sectionDownButton, "Move active section later in the design outline (not its execution schedule)");
        sectionTools.Children.Add(_sectionUpButton);
        sectionTools.Children.Add(_sectionDownButton);
        topOutline.Children.Add(sectionTools);
        _outlineScroll.Content = topOutline;
        Grid.SetRow(_outlineScroll, 0); left.Children.Add(_outlineScroll);
        var fieldsHeading = TitleLabel("FIELDS / SELECTED SECTION");
        Grid.SetRow(fieldsHeading, 1); left.Children.Add(fieldsHeading);
        // Focus and selection are separate: the Delete key belongs to the report
        // outline/canvas, while Delete in text/other controls keeps native meaning.
        ToolTip.SetTip(_sections, "Select a report section, then press Delete to confirm removal. Ctrl+Z undoes the change.");
        ToolTip.SetTip(_fields, "Select a report field, then press Delete to confirm removal. Ctrl+Z undoes the change.");
        AutomationProperties.SetName(_fields, "Fields in selected report section");
        AutomationProperties.SetHelpText(_sections, "Select a section; Delete opens a confirmation and Ctrl+Z undoes the change.");
        AutomationProperties.SetHelpText(_fields, "Select a field; Delete opens a confirmation and Ctrl+Z undoes the change.");
        _fields.Margin = new Thickness(0, 0, 3, 0); // protect the native Windows vertical scrollbar edge
        Grid.SetRow(_fields, 2); left.Children.Add(_fields);
        var keyboardHint = Muted("Tab/Shift+Tab to focus, Space/Enter to select. Arrows move selected canvas fields.");
        Grid.SetRow(keyboardHint, 3); left.Children.Add(keyboardHint);
        _sections.SelectionChanged += (_, _) =>
        {
            if (_syncing || _sections.SelectedItem is not string section) return;
            _pageFirst = false; _document.SelectSection(section); _document.ClearSelection(); RefreshEverything();
            _propertyGrid.ScrollToTop();
        };
        _fields.SelectionChanged += (_, _) =>
        {
            if (_syncing || _fields.SelectedItem is not string field) return;
            _pageFirst = false; _document.SelectField(_document.SelectedSection, field); RefreshSelectionOnly();
            _propertyGrid.ScrollToTop();
        };
        Grid.SetColumn(left, 0); main.Children.Add(left);

        var center = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Margin = new Thickness(5, 0) };
        var workspaceHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(14, 5, 10, 5) };
        _workspaceUnitsLabel.Text = "DESIGN WORKSPACE   •   inches";
        // Keep the workspace header for document context and units/zoom only.
        // Grid/Snap are editing commands: place them in the TOP command toolbar so
        // they never compete with the report canvas or reduce its vertical space.
        workspaceHeader.Children.Add(_workspaceUnitsLabel);
        var zoomControls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        zoomControls.Children.Add(new TextBlock { Text = "Units", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray });
        foreach (var unit in Enum.GetValues<MeasurementUnit>()) _unitPicker.Items.Add(unit);
        _unitPicker.SelectedItem = _unit;
        _unitPicker.SelectionChanged += (_, _) =>
        {
            if (_unitPicker.SelectedItem is not MeasurementUnit value || value == _unit) return;
            _unit = value;
            RefreshEverything();
            _status.Text = $"Display units: {Measurements.Symbol(value)}. Saved physical geometry is unchanged.";
        };
        zoomControls.Children.Add(_unitPicker);
        zoomControls.Children.Add(new TextBlock { Text = "Zoom", VerticalAlignment = VerticalAlignment.Center, Foreground = Brushes.DimGray });
        foreach (var value in new[] { "Fit width", "75%", "100%", "125%", "150%", "200%" }) _zoomPicker.Items.Add(value);
        _zoomPicker.SelectedIndex = 0;
        _zoomPicker.SelectionChanged += (_, _) =>
        {
            if (_zoomPicker.SelectedItem is not string label) return;
            if (label == "Fit width")
            {
                _fitWidth = true; ApplyZoom(); ApplyPreviewZoom();
                _status.Text = "Design zoom fits the available workspace; physical report size is unchanged.";
            }
            else if (double.TryParse(label.TrimEnd('%'), CultureInfo.InvariantCulture, out var percent))
                SetZoom(percent / 100.0);
        };
        zoomControls.Children.Add(_zoomPicker); Grid.SetColumn(zoomControls, 1); workspaceHeader.Children.Add(zoomControls);
        center.Children.Add(workspaceHeader);
        _surfaceHost.Children.Add(_surface);
        DragDrop.SetAllowDrop(_surface, true);
        DragDrop.AddDragOverHandler(_surface, OnToolboxDragOver);
        DragDrop.AddDragLeaveHandler(_surface, (_, _) => HideToolboxDropPreview());
        DragDrop.AddDropHandler(_surface, OnToolboxDrop);
        // Route otherwise unhandled canvas clicks (including painted grid lines) to
        // the section beneath the pointer. Field and resize grips mark events handled.
        _surface.PointerPressed += (_, e) =>
        {
            if (e.Handled || !e.GetCurrentPoint(_surface).Properties.IsLeftButtonPressed) return;
            var point = e.GetPosition(_surface);
            var printable = _document.Definition.Page.Width - _document.Definition.Page.MarginLeft - _document.Definition.Page.MarginRight;
            var section = SectionCanvasHitTest.Find(_document.Definition.Sections, point.X, point.Y,
                printable, LeftRuler, TopRuler, SectionTitleHeight, SectionGap);
            if (section is null) return;
            SelectSectionOnCanvas(section);
            // Background/section-body clicks select an object but never used to focus it.
            // Restore focus to its newly redrawn header so the next Delete key works.
            RestoreCanvasFocus(section, null);
            e.Handled = true;
        };
        _designScroll.Content = _surfaceHost;
        _designScroll.SizeChanged += (_, _) => { if (_fitWidth) ApplyZoom(); };
        _tabs.Items.Add(new TabItem { Header = "Design", Content = _designScroll });
        _previewScroll.Content = _preview;
        _previewScroll.SizeChanged += (_, _) => ApplyPreviewZoom();
        _tabs.Items.Add(new TabItem { Header = "Layout preview", Content = _previewScroll });
        _tabs.SelectionChanged += (_, e) =>
        {
            if (!ReferenceEquals(e.Source, _tabs)) return;
            UpdateCommandStates();
            if (_tabs.SelectedIndex == 1) RenderPreview();
        };
        Grid.SetRow(_tabs, 1); center.Children.Add(_tabs);
        Grid.SetColumn(center, 2); main.Children.Add(center);

        foreach (var font in Enum.GetValues<StandardFontFamily>()) _fontFamily.Items.Add(font);
        foreach (var alignment in Enum.GetValues<TextJustification>()) _textJustification.Items.Add(alignment);
        foreach (var fit in Enum.GetValues<PictureFit>()) _pictureFit.Items.Add(fit);
        foreach (var kind in Enum.GetValues<ChartKind>()) _chartKind.Items.Add(kind);
        _chartAlignment.Items.Add("Automatic (chart type)");
        foreach (var alignment in Enum.GetValues<ChartAlignment>()) _chartAlignment.Items.Add(alignment);
        _chartQuadrant.Items.Add("Legacy default (unset)");
        foreach (var quadrant in Enum.GetValues<ChartQuadrant>()) _chartQuadrant.Items.Add(quadrant);
        foreach (var pattern in Enum.GetValues<StrokeStyle>()) _strokeStyle.Items.Add(pattern);
        foreach (var pattern in Enum.GetValues<TextBorderStyle>()) _textBorderStyle.Items.Add(pattern);
        foreach (var item in new[] { "US Letter", "US Legal", "A4", "Custom" }) _paperPicker.Items.Add(item);
        foreach (var item in new[] { "Portrait", "Landscape" }) _orientationPicker.Items.Add(item);
        ToolTip.SetTip(_fontFamily, "Choose a PDF standard family here, or use the Font dialog for installed fonts.");

        // Classic inspector behavior: select an object, edit a cell, press Enter/Tab
        // (or click away) to commit a single validated, undoable edit. Esc discards.
        BindPropertyEditors();
        _inspectorObjectPicker.SelectionChanged += (_, _) =>
        {
            if (_syncing || _inspectorObjectPicker.SelectedItem is not InspectorObject selected) return;
            if (selected.Kind == "Page") { ShowPageProperties(); return; }
            if (selected.Kind == "Multiple") return;
            _pageFirst = false;
            _document.SelectSection(selected.Section);
            if (selected.Kind == "Field" && selected.Field is not null)
                _document.SelectField(selected.Section, selected.Field);
            else _document.ClearSelection();
            RefreshEverything();
            _propertyGrid.ScrollToTop();
        };
        _paperPicker.SelectionChanged += (_, _) =>
        {
            if (_syncing) return;
            var size = (_paperPicker.SelectedItem as string) switch
            {
                "US Letter" => (Width: 612d, Height: 792d),
                "US Legal" => (Width: 612d, Height: 1008d),
                "A4" => (Width: 595.28d, Height: 841.89d),
                _ => (Width: 0d, Height: 0d)
            };
            if (size.Width == 0) return;
            if (_orientationPicker.SelectedItem as string == "Landscape") size = (size.Height, size.Width);
            _pageWidth.Text = U(size.Width); _pageHeight.Text = U(size.Height);
            ApplyPageSetup();
        };
        _orientationPicker.SelectionChanged += (_, _) =>
        {
            if (_syncing || !double.TryParse(_pageWidth.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var w) ||
                !double.TryParse(_pageHeight.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var h)) return;
            if ((_orientationPicker.SelectedItem as string == "Landscape") != (w > h))
            { _pageWidth.Text = U(Measurements.ToPoints(h, _unit)); _pageHeight.Text = U(Measurements.ToPoints(w, _unit)); }
            ApplyPageSetup();
        };
        Grid.SetColumn(_propertyGrid, 4); main.Children.Add(_propertyGrid);
        Grid.SetRow(main, 2); root.Children.Add(main);

        var foot = new Border { BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(0, 1, 0, 0), Child = _status };
        Grid.SetRow(foot, 3); root.Children.Add(foot);
        Content = root;
        ActualThemeVariantChanged += (_, _) => RefreshAppearanceChrome();
        RefreshAppearanceChrome();
        Opened += (_, _) => { RefreshAppearanceChrome(); if (_fitWidth) ApplyZoom(); };
        // Window-level accelerators must run during tunneling. A ListBox, ComboBox or
        // other focused child can mark a bubbled KeyDown handled before a Window
        // KeyDown subscription observes it. Use the *origin* to preserve native
        // TextBox editing and to restrict object Delete to the report workspace.
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        Closing += (_, e) =>
        {
            if (!_closingApproved && _document.IsModified)
            {
                e.Cancel = true;
                _ = ConfirmCloseAsync();
            }
        };
        RefreshEverything();
    }

    // Conventional menus precede compact grouped commands and the editing workspace.
    // At narrow widths only the command strip scrolls horizontally; it never wraps into unstable rows.
    private Control BuildCommandSurface()
    {
        var menu = new Menu { Height = 30, HorizontalAlignment = HorizontalAlignment.Left };
        var file = TopMenu("_File");
        file.Items.Add(MenuAction("_New report   Ctrl+N", async () => await NewDefinitionAsync()));
        file.Items.Add(MenuAction("_Open report…", async () => await OpenDefinitionAsync()));
        file.Items.Add(MenuAction("Open _selected sample", async () => await OpenGallerySampleAsync()));
        file.Items.Add(MenuAction("Run sample — _Print Preview…", async () => await OpenSamplePrintPreviewAsync()));
        file.Items.Add(MenuAction("_Save report   Ctrl+S", async () => await SaveDefinitionAsync()));
        file.Items.Add(MenuAction("Save report _as…", async () => await SaveDefinitionAsync(forceAs: true)));
        file.Items.Add(new global::Avalonia.Controls.Separator());
        file.Items.Add(MenuAction("Pa_ge setup…", ShowPageProperties));
        file.Items.Add(MenuAction("Export layout proof _PDF…", async () => await ExportAsync()));

        var edit = TopMenu("_Edit");
        _undoMenuItem = MenuAction("_Undo   Ctrl+Z", UndoChange); edit.Items.Add(_undoMenuItem);
        _redoMenuItem = MenuAction("_Redo   Ctrl+Y", RedoChange); edit.Items.Add(_redoMenuItem);
        edit.Items.Add(new global::Avalonia.Controls.Separator());
        _deleteMenuItem = MenuAction("_Delete selected item…   Del", ConfirmDeleteSelectionAsync); edit.Items.Add(_deleteMenuItem);
        edit.Items.Add(new global::Avalonia.Controls.Separator());
        _cutMenuItem = MenuAction("Cu_t selected fields   Ctrl+X", CutSelection); edit.Items.Add(_cutMenuItem);
        _copyMenuItem = MenuAction("_Copy selected fields   Ctrl+C", CopySelection); edit.Items.Add(_copyMenuItem);
        _pasteMenuItem = MenuAction("_Paste fields   Ctrl+V", PasteFields); edit.Items.Add(_pasteMenuItem);
        edit.Items.Add(new global::Avalonia.Controls.Separator());
        edit.Items.Add(MenuAction("_Preferences…", async () => await OpenAppearancePreferencesAsync()));

        var insert = TopMenu("_Insert");
        insert.Items.Add(MenuAction("_Section", AddSection));
        insert.Items.Add(MenuAction("Move section _up", () => MoveSection(-1)));
        insert.Items.Add(MenuAction("Move section _down", () => MoveSection(1)));
        insert.Items.Add(MenuAction("_Text field", () => AddField("text")));
        insert.Items.Add(MenuAction("_Line", () => AddField("line")));
        insert.Items.Add(MenuAction("_Rectangle", () => AddField("rectangle")));
        insert.Items.Add(MenuAction("_Picture", () => AddField("picture")));
        insert.Items.Add(MenuAction("_Chart", () => AddField("chart")));

        var format = TopMenu("F_ormat");
        foreach (var (name, direction) in new (string, AlignmentDirection)[]
        {
            ("Align _left", AlignmentDirection.Left), ("Align _top", AlignmentDirection.Top),
            ("Align _right", AlignmentDirection.Right), ("Align _bottom", AlignmentDirection.Bottom)
        })
        {
            var item = MenuAction(name, () => Align(direction));
            format.Items.Add(item); _alignMenuItems.Add(item);
        }

        format.Items.Add(new Separator());
        foreach (var (label, size) in new (string, SizeMatch)[]
        {
            ("Same _width", SizeMatch.Width), ("Same _height", SizeMatch.Height),
            ("Same _size", SizeMatch.Both)
        })
        {
            var item = MenuAction(label, () => MatchSize(size));
            format.Items.Add(item); _sizeMenuItems.Add(item);
        }
        foreach (var (label, axis) in new (string, DistributionAxis)[]
        {
            ("Distribute _horizontally", DistributionAxis.Horizontal),
            ("Distribute _vertically", DistributionAxis.Vertical)
        })
        {
            var item = MenuAction(label, () => Distribute(axis));
            format.Items.Add(item); _distributionMenuItems.Add(item);
        }
        foreach (var (label, layer) in new (string, LayerOrder)[]
        {
            ("Bring to _front", LayerOrder.BringToFront),
            ("Send to _back", LayerOrder.SendToBack)
        })
        {
            var item = MenuAction(label, () => ArrangeLayer(layer));
            format.Items.Add(item); _layerMenuItems.Add(item);
        }
        format.Items.Add(new Separator());
        foreach (var (label, apply) in new (string, Action)[]
        {
            ("_Bold text", () => ToggleStyle("bold")),
            ("_Italic text", () => ToggleStyle("italic")),
            ("_Underline text", () => ToggleStyle("underline")),
            ("Text align _left", () => ApplyTextAlignment(TextJustification.Left)),
            ("Text align _center", () => ApplyTextAlignment(TextJustification.Center)),
            ("Text align _right", () => ApplyTextAlignment(TextJustification.Right))
        })
        {
            var item = MenuAction(label, apply);
            format.Items.Add(item); _textFormatMenuItems.Add(item);
        }

        var view = TopMenu("_View");
        var gridMenu = new MenuItem { Header = "Show _grid", IsChecked = true };
        var snapMenu = new MenuItem { Header = "_Snap to grid", IsChecked = true };
        gridMenu.Click += (_, _) => _gridToggle.IsChecked = !_gridToggle.IsChecked;
        snapMenu.Click += (_, _) => _snapToggle.IsChecked = !_snapToggle.IsChecked;
        _gridToggle.PropertyChanged += (_, args) =>
        {
            if (args.Property != global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty) return;
            gridMenu.IsChecked = _gridToggle.IsChecked == true;
            DrawDesigner();
        };
        _snapToggle.PropertyChanged += (_, args) =>
        {
            if (args.Property == global::Avalonia.Controls.Primitives.ToggleButton.IsCheckedProperty)
                snapMenu.IsChecked = _snapToggle.IsChecked == true;
        };
        view.Items.Add(gridMenu); view.Items.Add(snapMenu);
        var zoomMenu = new MenuItem { Header = "_Zoom" };
        zoomMenu.Items.Add(MenuAction("Fit _width", () => _zoomPicker.SelectedItem = "Fit width"));
        foreach (var percent in new[] { 75, 100, 125, 150, 200 })
        {
            var local = percent;
            zoomMenu.Items.Add(MenuAction($"{percent}%", () => _zoomPicker.SelectedItem = $"{local}%"));
        }
        view.Items.Add(zoomMenu);
        view.Items.Add(new global::Avalonia.Controls.Separator());
        view.Items.Add(MenuAction("_Page setup…", ShowPageProperties));

        menu.Items.Add(file); menu.Items.Add(edit); menu.Items.Add(insert); menu.Items.Add(format); menu.Items.Add(view);

        var strip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Margin = new Thickness(14, 7, 14, 6) };
        strip.Children.Add(Group("FILE",
            Command("Open", IconOpen, async () => await OpenDefinitionAsync(), "Open a report definition (Ctrl+O)"),
            Command("Save", IconSave, async () => await SaveDefinitionAsync(), "Save the current definition (Ctrl+S)"),
            Command("PDF", IconPdf, async () => await ExportAsync(), "Export design-time sample as PDF"),
            Command("Page", IconPage, ShowPageProperties, "Set paper size, orientation and margins")));

        _undoCommand = Command("Undo", IconUndo, UndoChange, "Undo last edit (Ctrl+Z)");
        _redoCommand = Command("Redo", IconRedo, RedoChange, "Redo last undone edit (Ctrl+Y)");
        _deleteCommand = Command("Delete", IconDelete, ConfirmDeleteSelectionAsync, "Delete selected field(s) or section (Del); confirmation required");
        strip.Children.Add(Group("EDIT", _undoCommand, _redoCommand, _deleteCommand));

        _insertTextCommand = InsertToolCommand("Text", IconText, "text");
        strip.Children.Add(Group("INSERT",
            Command("Section", IconSection, AddSection, "Add a reusable section", insert: true),
            _insertTextCommand,
            InsertToolCommand("Line", IconLine, "line"),
            InsertToolCommand("Shape", IconRectangle, "rectangle"),
            InsertToolCommand("Picture", IconPicture, "picture"),
            InsertToolCommand("Chart", IconChart, "chart")));

        _boldToggle = StyleToggle("B", FontWeight.Bold, FontStyle.Normal, "Bold selected text");
        _italicToggle = StyleToggle("I", FontWeight.Normal, FontStyle.Italic, "Italic selected text");
        _underlineToggle = StyleToggle("U̲", FontWeight.Normal, FontStyle.Normal, "Underline selected text");
        _boldToggle.Click += (_, _) => SetStyle("bold", _boldToggle.IsChecked == true);
        _italicToggle.Click += (_, _) => SetStyle("italic", _italicToggle.IsChecked == true);
        _underlineToggle.Click += (_, _) => SetStyle("underline", _underlineToggle.IsChecked == true);
        var textLeft = TextAlignToggle(IconTextAlignLeft, "Left-justify text within each field", TextJustification.Left);
        var textCenter = TextAlignToggle(IconTextAlignCenter, "Center text within each field", TextJustification.Center);
        var textRight = TextAlignToggle(IconTextAlignRight, "Right-justify text within each field", TextJustification.Right);
        _textAlignCommands.AddRange([textLeft, textCenter, textRight]);
        strip.Children.Add(Group("TEXT", _boldToggle, _italicToggle, _underlineToggle, textLeft, textCenter, textRight));

        var alignLeft = Command("", IconAlignLeft, () => Align(AlignmentDirection.Left), "Align selected fields by left edge");
        var alignTop = Command("", IconAlignTop, () => Align(AlignmentDirection.Top), "Align selected fields by top edge");
        var alignRight = Command("", IconAlignRight, () => Align(AlignmentDirection.Right), "Align selected fields by right edge");
        var alignBottom = Command("", IconAlignBottom, () => Align(AlignmentDirection.Bottom), "Align selected fields by bottom edge");
        _alignCommands.AddRange([alignLeft, alignTop, alignRight, alignBottom]);
        var alignGroup = Group("ALIGN", alignLeft, alignTop, alignRight, alignBottom);
        // These pinned groups are outside the scrolling StackPanel, so they need
        // the same 7/6 vertical inset as the scrolling FILE/EDIT/INSERT/TEXT groups.
        alignGroup.Margin = new Thickness(0, 7, 0, 6);
        alignGroup.VerticalAlignment = VerticalAlignment.Center;

        var sameWidth = Command("", IconSameWidth, () => MatchSize(SizeMatch.Width), "Match selected widths");
        var sameHeight = Command("", IconSameHeight, () => MatchSize(SizeMatch.Height), "Match selected heights");
        var spreadH = Command("", IconDistribute, () => Distribute(DistributionAxis.Horizontal), "Distribute 3+ field centers evenly (horizontal)");
        _sizeCommands.AddRange([sameWidth, sameHeight]);
        _distributionCommands.Add(spreadH);
        // Layout commands are adjacent: ALIGN and ARRANGE form one predictable editing cluster.
        // Page Setup remains discoverable in FILE; VIEW is pinned on the top-right.
        var arrangeGroup = Group("ARRANGE", sameWidth, sameHeight, spreadH);
        arrangeGroup.Margin = new Thickness(0, 7, 0, 6);
        arrangeGroup.VerticalAlignment = VerticalAlignment.Center;

        // Primary display/snapping options return to the top command surface.
        // The View menu remains an equivalent keyboard-accessible path.
        ToolTip.SetTip(_gridToggle, "Show or hide the report alignment grid (View > Show grid)");
        ToolTip.SetTip(_snapToggle, "Snap geometry to the configured grid interval (View > Snap to grid)");
        _gridToggle.Margin = new Thickness(2, 0, 0, 0);
        _snapToggle.Margin = new Thickness(0, 0, 0, 0);
        // Pin these controls to the toolbar edge. Horizontal scrolling of the
        // larger command groups must never push Grid/Snap out of view.
        var viewGroup = Group("VIEW", _gridToggle, _snapToggle);
        viewGroup.Margin = new Thickness(3, 7, 10, 6);
        viewGroup.VerticalAlignment = VerticalAlignment.Center;

        var outer = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto"),
            Background = new SolidColorBrush(Color.Parse("#FFFFFF")) };
        var menuBar = new Border { Child = menu, Background = new SolidColorBrush(Color.Parse("#F8FAFC")),
            BorderBrush = new SolidColorBrush(Color.Parse("#DCE4EB")), BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(9, 0) };
        outer.Children.Add(menuBar);
        var scroll = new ScrollViewer { Name = "DesignerCommandScroll", Content = strip,
            HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        // At desktop widths all groups occupy one row. At narrower widths the whole
        // FILE/EDIT/INSERT/TEXT strip gets a full-width row, while the unchanged,
        // adjacent ALIGN/ARRANGE/VIEW groups occupy a second row. At those widths,
        // optional visible button captions collapse (never their UIA names or tips).
        // The ScrollViewer is a fallback for extreme width/font settings, not a
        // required navigation mechanism at supported 960–1536 DIP widths.
        var commandRow = new Grid { Name = "DesignerCommandGrid",
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        commandRow.Children.Add(scroll);
        Grid.SetColumn(alignGroup, 1); commandRow.Children.Add(alignGroup);
        Grid.SetColumn(arrangeGroup, 2); commandRow.Children.Add(arrangeGroup);
        Grid.SetColumn(viewGroup, 3); commandRow.Children.Add(viewGroup);
        void ReflowToolbar(double availableWidth)
        {
            if (availableWidth < 100) return; // Wait for first real layout measure.
            var stacked = availableWidth < 1400;
            var showPrimary = availableWidth >= 1190;
            foreach (var label in _toolbarPrimaryCaptions)
                if (label.IsVisible != showPrimary) label.IsVisible = showPrimary;
            // INSERT is less recognizable from icons alone. When we gain the
            // full-width stacked row, retain every tool caption even at 960 DIP.
            // In the wide single row, selectively label ambiguous tools while
            // preserving ALIGN/ARRANGE/VIEW and zero horizontal overflow.
            foreach (var label in _toolbarInsertCaptions)
            {
                var showInsertCaption = stacked || availableWidth >= 1780 ||
                    (availableWidth >= 1500 && label.Text is "Section" or "Shape" or "Picture" or "Chart");
                if (label.IsVisible != showInsertCaption) label.IsVisible = showInsertCaption;
            }
            if (Grid.GetColumnSpan(scroll) != (stacked ? 4 : 1))
                Grid.SetColumnSpan(scroll, stacked ? 4 : 1);
            var targetRow = stacked ? 1 : 0;
            if (Grid.GetRow(alignGroup) != targetRow) Grid.SetRow(alignGroup, targetRow);
            if (Grid.GetRow(arrangeGroup) != targetRow) Grid.SetRow(arrangeGroup, targetRow);
            if (Grid.GetRow(viewGroup) != targetRow) Grid.SetRow(viewGroup, targetRow);
        }
        commandRow.SizeChanged += (_, _) => ReflowToolbar(commandRow.Bounds.Width);
        var bar = new Border { Child = commandRow, BorderBrush = new SolidColorBrush(Color.Parse("#C8D4DF")),
            BorderThickness = new Thickness(0, 0, 0, 1) };
        Grid.SetRow(bar, 1); outer.Children.Add(bar);
        return outer;
    }

    private async Task OpenAppearancePreferencesAsync() =>
        await AppearancePreferencesDialog.ShowAsync(this, ResetAppearanceWorkspace);

    private void ResetAppearanceWorkspace()
    {
        // Reset persists through normal closing, without altering report geometry.
        _desiredOutlineWidth = 219;
        _desiredInspectorWidth = 330;
        if (_workspaceGrid is not null)
        {
            _workspaceGrid.ColumnDefinitions[0].Width = new GridLength(219);
            _workspaceGrid.ColumnDefinitions[4].Width = new GridLength(330);
            FitWorkspace();
        }
        Services.WorkspacePaneSettings.Save(219, 330);
        _status.Text = "Appearance and workspace preferences restored to defaults.";
    }

    private void RefreshAppearanceChrome()
    {
        Background = ActualThemeVariant == ThemeVariant.Dark
            ? new SolidColorBrush(Color.Parse("#171D26"))
            : new SolidColorBrush(Color.Parse("#F4F6F9"));
        _status.Foreground = ActualThemeVariant == ThemeVariant.Dark
            ? new SolidColorBrush(Color.Parse("#E3EAF4")) : Brushes.Black;
        if (Content is Control root)
            ThemeChrome.Apply(root, ActualThemeVariant == ThemeVariant.Dark,
                // Never recolor the designed report, its authoring section headers,
                // rulers, resize dividers, or the print-layout preview. Their
                // colors must accurately represent report content in every theme.
                _designScroll, _previewScroll, _foreColorSwatch, _backColorSwatch,
                _lineColorSwatch, _toolboxDropPreview);
    }

    private static MenuItem TopMenu(string name) => new() { Header = name };
    private static MenuItem MenuAction(string title, Action action)
    {
        var item = new MenuItem { Header = title };
        item.Click += (_, _) => action(); return item;
    }
    private static MenuItem MenuAction(string title, Func<Task> action)
    {
        var item = new MenuItem { Header = title };
        item.Click += async (_, _) => await action(); return item;
    }
    private static Border Group(string name, params Control[] controls)
    {
        var items = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Left };
        foreach (var control in controls) items.Children.Add(control);
        var group = new StackPanel { Spacing = 3 };
        group.Children.Add(items);
        group.Children.Add(new TextBlock { Text = name, FontSize = 10, FontWeight = FontWeight.Medium,
            TextAlignment = TextAlignment.Center, Foreground = new SolidColorBrush(Color.Parse("#68798A")) });
        return new Border { Child = group, BorderBrush = new SolidColorBrush(Color.Parse("#DCE3EB")),
            BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 0, 9, 0) };
    }
    // Line-art vector icons are intentionally framework primitives, not third-party icon fonts or image assets.
    private Button Command(string title, string geometry, Action action, string tip, bool insert = false)
    {
        var button = CommandVisual(title, geometry, tip, insert);
        button.Click += (_, _) => action(); return button;
    }
    private Button Command(string title, string geometry, Func<Task> action, string tip)
    {
        var button = CommandVisual(title, geometry, tip);
        button.Click += async (_, _) => await action(); return button;
    }
    /// <summary>Click to insert in the selected section, or physically drag to place in another section.</summary>
    private Button InsertToolCommand(string title, string geometry, string type)
    {
        var tip = $"{title}: drag onto a report section to place, or click to add to the selected section.";
        var button = CommandVisual(title, geometry, tip, insert: true);
        // INSERT tools are interactive draggable objects, not decorative labels.
        // Provide a permanent surface/border so their hit targets are discernible.
        button.Background = new SolidColorBrush(Color.Parse("#EBF3FA"));
        button.BorderBrush = new SolidColorBrush(Color.Parse("#CEDDEB"));
        PointerPressedEventArgs? press = null;
        Point start = default;
        bool dragging = false;
        button.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
            press = e;
            start = e.GetPosition(button);
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        button.PointerReleased += (_, _) => press = null;
        button.PointerCaptureLost += (_, _) => press = null;
        button.PointerMoved += async (_, e) =>
        {
            if (press is null || dragging || !e.GetCurrentPoint(button).Properties.IsLeftButtonPressed) return;
            var difference = e.GetPosition(button) - start;
            if (Math.Abs(difference.X) < 6 && Math.Abs(difference.Y) < 6 &&
                difference.X * difference.X + difference.Y * difference.Y < 64) return;
            var originalPress = press;
            press = null;
            dragging = true;
            try
            {
                var data = new DataTransfer();
                data.Add(DataTransferItem.Create(ToolboxDragFormat, new ToolboxDrag(this, type)));
                await DragDrop.DoDragDropAsync(originalPress, data, DragDropEffects.Copy);
            }
            catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException)
            {
                _status.Text = $"Tool drag unavailable: {exception.Message}";
            }
            finally
            {
                dragging = false;
                HideToolboxDropPreview();
            }
        };
        button.Click += (_, _) => { if (!dragging) AddField(type); };
        return button;
    }

    private FieldToolDropPlanner.Placement? PlanToolboxDrop(ToolboxDrag payload, Point canvasPosition)
    {
        if (!ReferenceEquals(payload.Origin, this) || _tabs.SelectedIndex != 0) return null;
        return FieldToolDropPlanner.Plan(_document.Definition, payload.FieldType,
            canvasPosition.X, canvasPosition.Y, LeftRuler, TopRuler,
            SectionTitleHeight, SectionGap, _snapToggle.IsChecked == true, _snapStepPoints);
    }

    private void OnToolboxDragOver(object? sender, DragEventArgs e)
    {
        var payload = e.DataTransfer.TryGetValue(ToolboxDragFormat);
        var placement = payload is null ? null : PlanToolboxDrop(payload, e.GetPosition(_surface));
        e.DragEffects = placement is null ? DragDropEffects.None : DragDropEffects.Copy;
        if (placement is { } plan)
        {
            if (!_surface.Children.Contains(_toolboxDropPreview)) _surface.Children.Add(_toolboxDropPreview);
            _toolboxDropPreview.Width = plan.Width;
            _toolboxDropPreview.Height = Math.Max(2, plan.Height);
            Canvas.SetLeft(_toolboxDropPreview, LeftRuler + plan.X);
            Canvas.SetTop(_toolboxDropPreview, SectionOriginY(plan.Section) + plan.Y);
            _toolboxDropPreview.IsVisible = true;
        }
        else HideToolboxDropPreview();
        e.Handled = true;
    }

    private void HideToolboxDropPreview() => _toolboxDropPreview.IsVisible = false;

    private void OnToolboxDrop(object? sender, DragEventArgs e)
    {
        HideToolboxDropPreview();
        var payload = e.DataTransfer.TryGetValue(ToolboxDragFormat);
        var placement = payload is null ? null : PlanToolboxDrop(payload, e.GetPosition(_surface));
        if (placement is not { } plan)
        {
            e.DragEffects = DragDropEffects.None;
            _status.Text = "Drop rejected: move the tool over a section body with enough room for the field.";
            e.Handled = true;
            return;
        }
        // Selection changes do not mutate report content. AddField commits exactly one undo unit.
        Edit(() =>
        {
            _document.SelectSection(plan.Section);
            _document.AddField(payload!.FieldType, plan.X, plan.Y);
        }, $"{payload!.FieldType} field dropped into {plan.Section}");
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private Button CommandVisual(string title, string geometry, string tip, bool insert = false)
    {
        var icon = new global::Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(geometry), Stretch = Stretch.Uniform,
            Stroke = new SolidColorBrush(Color.Parse("#234764")), StrokeThickness = 1.7,
            StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
            Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center
        };
        var inner = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center };
        inner.Children.Add(icon);
        if (title.Length > 0)
        {
            var caption = new TextBlock { Text = title, FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center };
            inner.Children.Add(caption);
            (insert ? _toolbarInsertCaptions : _toolbarPrimaryCaptions).Add(caption);
        }
        var button = new Button { Content = inner, Padding = new Thickness(5, 6), MinHeight = 37,
            MinWidth = 34,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(button, tip);
        global::Avalonia.Automation.AutomationProperties.SetName(button, tip);
        return button;
    }
    private static ToggleButton StyleToggle(string label, FontWeight weight, FontStyle style, string tip)
    {
        var b = new ToggleButton { Content = new TextBlock { Text = label, FontSize = 15, FontWeight = weight,
                FontStyle = style, HorizontalAlignment = HorizontalAlignment.Center },
            MinWidth = 33, MinHeight = 37, Padding = new Thickness(6, 5),
            HorizontalContentAlignment = HorizontalAlignment.Center, Background = Brushes.Transparent,
            BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4) };
        ToolTip.SetTip(b, tip);
        AutomationProperties.SetName(b, tip);
        return b;
    }
    private ToggleButton TextAlignToggle(string iconGeometry, string tooltip, TextJustification alignment)
    {
        var icon = new global::Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(iconGeometry),
            Stretch = Stretch.Uniform, Stroke = new SolidColorBrush(Color.Parse("#234764")),
            StrokeThickness = 1.5, Width = 17, Height = 17 };
        var button = new ToggleButton { Content = icon, MinWidth = 31, MinHeight = 37,
            Padding = new Thickness(6, 5), HorizontalContentAlignment = HorizontalAlignment.Center,
            Background = Brushes.Transparent, BorderBrush = Brushes.LightGray,
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4) };
        ToolTip.SetTip(button, tooltip);
        AutomationProperties.SetName(button, tooltip);
        button.Click += (_, _) => ApplyTextAlignment(alignment);
        return button;
    }

    private void SetStyle(string property, bool enabled)
    {
        Edit(() =>
        {
            switch (property)
            {
                case "bold": _document.FormatSelectedText(bold: enabled); break;
                case "italic": _document.FormatSelectedText(italic: enabled); break;
                case "underline": _document.FormatSelectedText(underline: enabled); break;
                default: throw new ArgumentOutOfRangeException(nameof(property));
            }
        }, $"Text {property}: {(enabled ? "on" : "off")}");
    }
    private void ToggleStyle(string property)
    {
        var chosen = _document.ActiveSection.Fields.OfType<TextField>()
            .Where(f => _document.SelectedFields.Contains(f.Name)).ToArray();
        if (!_document.CanFormatText || chosen.Length == 0) return;
        var allOn = property switch
        {
            "bold" => chosen.All(t => t.Bold),
            "italic" => chosen.All(t => t.Italic),
            "underline" => chosen.All(t => t.Underline),
            _ => throw new ArgumentOutOfRangeException(nameof(property))
        };
        SetStyle(property, !allOn);
    }
    private void ApplyTextAlignment(TextJustification value)
        => Edit(() => _document.FormatSelectedText(justification: value), $"Text justification: {value}");

    private void UndoChange() { if (_document.Undo()) RefreshEverything(); }
    private void RedoChange() { if (_document.Redo()) RefreshEverything(); }
    // A single Windows-style object deletion path: the selected field(s) take priority,
    // otherwise the active section is the target. The modal is shared by toolbar,
    // Edit menu, and Delete key, with no mutation until explicit confirmation.
    private async Task ConfirmDeleteSelectionAsync()
    {
        if (_deletionPromptOpen || _pageFirst) return;
        var isFieldDeletion = _document.SelectedFields.Count > 0;
        if (!isFieldDeletion && _document.Definition.Sections.Count <= 1) return;
        var section = _document.SelectedSection;
        var fields = _document.ActiveSection.Fields
            .Where(f => _document.SelectedFields.Contains(f.Name))
            .Select(f => f.Name).ToArray();
        if (isFieldDeletion && fields.Length == 0) return;
        var before = _document.Definition;
        var fieldCount = isFieldDeletion ? fields.Length : _document.ActiveSection.Fields.Count;
        var label = !isFieldDeletion ? "Delete Section" : fields.Length == 1 ? "Delete Field" : "Delete Fields";
        var question = !isFieldDeletion ? $"Delete section '{section}'?" : fields.Length == 1
            ? $"Delete field '{fields[0]}'?" : $"Delete {fields.Length} selected fields?";
        _deletionPromptOpen = true;
        UpdateCommandStates();
        try
        {
            var dialog = new Window
            {
                Title = !isFieldDeletion ? "Delete report section" :
                    fields.Length == 1 ? "Delete report field" : "Delete report fields",
                Width = 540, Height = isFieldDeletion ? 225 : 255, CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            var layout = new StackPanel { Spacing = 13, Margin = new Thickness(22) };
            layout.Children.Add(new TextBlock
            {
                Text = question,
                FontSize = 16, FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            if (isFieldDeletion)
            {
                var names = string.Join(", ", fields.Take(4).Select(f => $"'{f}'"));
                var remainder = fields.Length > 4 ? $" and {fields.Length - 4} more" : "";
                layout.Children.Add(new TextBlock
                {
                    Text = $"Remove {names}{remainder} from section '{section}'? " +
                        "You can undo this change with Ctrl+Z until the document is closed.",
                    TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                layout.Children.Add(new TextBlock
                {
                    Text = $"This removes the section and all {fieldCount} of its fields from the report. " +
                        "You can undo this change with Ctrl+Z until the document is closed.",
                    TextWrapping = TextWrapping.Wrap
                });
                layout.Children.Add(new TextBlock
                {
                    Text = $"Application code calling PrintSection(\"{section}\") must be reviewed and updated.",
                    TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DarkRed
                });
            }
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            var cancel = new Button { Content = "Cancel", MinWidth = 100 };
            var confirm = new Button { Content = label, MinWidth = 125 };
            AutomationProperties.SetName(cancel, "Cancel deletion");
            AutomationProperties.SetName(confirm, isFieldDeletion
                ? $"Confirm deletion of {fields.Length} field(s) in {section}"
                : $"Confirm deletion of section {section}");
            cancel.Click += (_, _) => dialog.Close(false);
            confirm.Click += (_, _) => dialog.Close(true);
            actions.Children.Add(cancel);
            actions.Children.Add(confirm);
            layout.Children.Add(actions);
            dialog.Content = layout;
            dialog.Opened += (_, _) => cancel.Focus();
            dialog.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { dialog.Close(false); e.Handled = true; }
            };
            if (!await dialog.ShowDialog<bool>(this)) return;
            // An async confirmation cannot authorize a different selection or document.
            if (!ReferenceEquals(before, _document.Definition) ||
                !string.Equals(section, _document.SelectedSection, StringComparison.Ordinal) ||
                (isFieldDeletion &&
                    !_document.SelectedFields.ToHashSet(StringComparer.OrdinalIgnoreCase)
                        .SetEquals(fields)) ||
                (!isFieldDeletion &&
                    (_document.SelectedFields.Count != 0 || _document.Definition.Sections.Count <= 1)))
            {
                _status.Text = "Delete cancelled: selection or report changed.";
                return;
            }
            if (isFieldDeletion)
                Edit(() => _document.DeleteSelected(),
                    $"Deleted {fieldCount} field(s) from '{section}'. Ctrl+Z to undo.");
            else
                Edit(() => _document.DeleteActiveSection(),
                    $"Section '{section}' deleted with its {fieldCount} fields. Ctrl+Z to undo; review PrintSection callers.");
        }
        finally
        {
            _deletionPromptOpen = false;
            UpdateCommandStates();
        }
    }
    private void CopySelection() => Edit(() => _document.CopySelected(), "Selected fields copied inside this report");
    private void CutSelection() => Edit(() => _document.CutSelected(), "Selected fields cut; undo restores original placement");
    private void PasteFields() => Edit(() => _document.PasteFields(), "Fields pasted into selected section; Ctrl+Z to undo");
    private void MoveSection(int direction) => Edit(() => _document.MoveActiveSection(direction),
        direction < 0 ? "Section moved up in designer order" : "Section moved down in designer order");
    private void RenameSection() => Edit(() => _document.RenameActiveSection(_sectionName.Text ?? ""),
        "Section renamed — update application PrintSection calls to match");
    private void AddField(string type) => Edit(() => _document.AddField(type), $"{type} field added");
    private void MatchSize(SizeMatch size) => Edit(() => _document.MatchSelectedSize(size), $"Matched selected {size} (two or more required)");
    private void Distribute(DistributionAxis axis) => Edit(() => _document.DistributeSelected(axis), $"Distributed selected fields: {axis} (three or more required)");
    private void ArrangeLayer(LayerOrder layer) => Edit(() => _document.ChangeSelectedOrder(layer), $"Field drawing order: {layer}");

    private void UpdateCommandStates()
    {
        var designActive = _tabs.SelectedIndex == 0;
        var selectionCount = _document.SelectedFields.Count;
        foreach (var b in _sizeCommands) b.IsEnabled = designActive && selectionCount >= 2;
        foreach (var m in _sizeMenuItems) m.IsEnabled = designActive && selectionCount >= 2;
        foreach (var b in _distributionCommands) b.IsEnabled = designActive && selectionCount >= 3;
        foreach (var m in _distributionMenuItems) m.IsEnabled = designActive && selectionCount >= 3;
        foreach (var b in _layerCommands) b.IsEnabled = designActive && selectionCount > 0;
        foreach (var m in _layerMenuItems) m.IsEnabled = designActive && selectionCount > 0;
        var canAlign = designActive && _document.SelectedFields.Count >= 2;
        foreach (var b in _alignCommands) b.IsEnabled = canAlign;
        foreach (var m in _alignMenuItems) m.IsEnabled = canAlign;
        if (_undoCommand is not null) _undoCommand.IsEnabled = designActive && _document.CanUndo;
        if (_redoCommand is not null) _redoCommand.IsEnabled = designActive && _document.CanRedo;
        var canDelete = designActive && !_pageFirst && !_deletionPromptOpen &&
            (selectionCount > 0 || _document.Definition.Sections.Count > 1);
        if (_deleteCommand is not null) _deleteCommand.IsEnabled = canDelete;
        if (_undoMenuItem is not null) _undoMenuItem.IsEnabled = designActive && _document.CanUndo;
        if (_redoMenuItem is not null) _redoMenuItem.IsEnabled = designActive && _document.CanRedo;
        if (_deleteMenuItem is not null) _deleteMenuItem.IsEnabled = canDelete;
        if (_copyMenuItem is not null) _copyMenuItem.IsEnabled = designActive && selectionCount > 0;
        if (_cutMenuItem is not null) _cutMenuItem.IsEnabled = designActive && selectionCount > 0;
        if (_pasteMenuItem is not null) _pasteMenuItem.IsEnabled = designActive && _document.CanPaste;
        if (_sectionUpButton is not null) _sectionUpButton.IsEnabled = designActive && _document.CanMoveSectionUp;
        if (_sectionDownButton is not null) _sectionDownButton.IsEnabled = designActive && _document.CanMoveSectionDown;
        var canFormat = designActive && _document.CanFormatText;
        for (var i = 0; i < _textAlignCommands.Count; i++)
        {
            var b = _textAlignCommands[i]; b.IsEnabled = canFormat;
            b.IsChecked = canFormat && chosenAlignment((TextJustification)i);
        }
        bool chosenAlignment(TextJustification value) => _document.ActiveSection.Fields.OfType<TextField>()
            .Where(f => _document.SelectedFields.Contains(f.Name)).All(f => f.Justification == value);
        foreach (var m in _textFormatMenuItems) m.IsEnabled = canFormat;
        var chosenText = _document.ActiveSection.Fields.OfType<TextField>()
            .Where(f => _document.SelectedFields.Contains(f.Name)).ToArray();
        if (_boldToggle is not null) { _boldToggle.IsEnabled = canFormat; _boldToggle.IsChecked = canFormat && chosenText.All(t => t.Bold); }
        if (_italicToggle is not null) { _italicToggle.IsEnabled = canFormat; _italicToggle.IsChecked = canFormat && chosenText.All(t => t.Italic); }
        if (_underlineToggle is not null) { _underlineToggle.IsEnabled = canFormat; _underlineToggle.IsChecked = canFormat && chosenText.All(t => t.Underline); }
    }
    private const string IconOpen = "M3 7 L3 4 L10 4 L12 6 L19 6 L19 17 L3 17 Z M3 10 L19 10";
    private const string IconSave = "M4 3 L17 3 L20 6 L20 20 L4 20 Z M7 3 L7 9 L16 9 L16 3 M8 14 L16 14 L16 20 L8 20 Z";
    private const string IconPdf = "M6 3 L15 3 L19 7 L19 21 L6 21 Z M15 3 L15 8 L19 8 M8 13 L17 13 M8 17 L16 17";
    private const string IconUndo = "M9 6 L4 11 L9 16 M4 11 L13 11 Q19 11 19 18";
    private const string IconRedo = "M15 6 L20 11 L15 16 M20 11 L11 11 Q5 11 5 18";
    private const string IconDelete = "M5 7 L19 7 M9 7 L9 4 L15 4 L15 7 M7 7 L8 20 L16 20 L17 7 M11 10 L11 17 M14 10 L14 17";
    private const string IconSection = "M3 4 L21 4 L21 20 L3 20 Z M3 9 L21 9 M3 15 L21 15";
    private const string IconText = "M4 5 L20 5 M12 5 L12 20 M7 20 L17 20";
    private const string IconLine = "M4 19 L20 5";
    private const string IconRectangle = "M4 5 L20 5 L20 19 L4 19 Z";
    private const string IconChart = "M3 21 H21 M5 19 V12 H9 V19 M11 19 V5 H15 V19 M17 19 V9 H21 V19";
    private const string IconAlignLeft = "M4 3 L4 21 M7 7 L19 7 M7 12 L14 12 M7 17 L17 17";
    private const string IconAlignRight = "M20 3 L20 21 M5 7 L17 7 M10 12 L17 12 M7 17 L17 17";
    private const string IconAlignTop = "M3 4 L21 4 M7 7 L7 19 M12 7 L12 14 M17 7 L17 17";
    private const string IconAlignBottom = "M3 20 L21 20 M7 7 L7 17 M12 12 L12 17 M17 5 L17 17";
    private const string IconTextAlignLeft = "M3 5 L21 5 M3 10 L15 10 M3 15 L18 15 M3 20 L11 20";
    private const string IconTextAlignCenter = "M3 5 L21 5 M6 10 L18 10 M4 15 L20 15 M8 20 L16 20";
    private const string IconTextAlignRight = "M3 5 L21 5 M9 10 L21 10 M6 15 L21 15 M13 20 L21 20";
    private const string IconSameWidth = "M3 3 L3 21 M21 3 L21 21 M6 8 L18 8 M6 15 L18 15";
    private const string IconSameHeight = "M3 3 L21 3 M3 21 L21 21 M8 6 L8 18 M15 6 L15 18";
    private const string IconDistribute = "M3 3 L3 21 M21 3 L21 21 M7 8 L9 8 L9 17 L7 17 Z M13 8 L15 8 L15 17 L13 17 Z M18 8 L20 8 L20 17 L18 17 Z";
    private const string IconFront = "M3 9 L15 9 L15 21 L3 21 Z M9 3 L21 3 L21 15 L17 15";
    private const string IconBack = "M3 9 L15 9 L15 21 L3 21 Z M9 3 L21 3 L21 15 L17 15";
    private const string IconPicture = "M3 4 H21 V20 H3 Z M5 17 L10 11 L13 14 L17 9 L20 17 Z M7 8 A1 1 0 1 0 9 8 A1 1 0 1 0 7 8 Z";
    private const string IconPreview = "M2 12 Q12 2 22 12 Q12 22 2 12 Z M9 12 A3 3 0 1 0 15 12 A3 3 0 1 0 9 12";
    private const string IconPage = "M5 2 L17 2 L21 6 L21 22 L5 22 Z M17 2 L17 6 L21 6 M8 10 L18 10 M8 14 L18 14";

    private static TextBlock TitleLabel(string text) => new() { Text = text, FontWeight = FontWeight.Bold, FontSize = 12, Foreground = new SolidColorBrush(Color.Parse("#183858")) };
    private static TextBlock Muted(string text) => new() { Text = text, FontSize = 11, Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap };
    private static TextBlock Label(string s) => new() { Text = s, FontSize = 12, Foreground = Brushes.DimGray };
    private static Border Separator() => new() { Width = 1, Height = 26, Background = Brushes.LightGray, Margin = new Thickness(4, 0) };
    private static Button Action(string s, Action action)
    {
        var b = new Button { Content = s, MinHeight = 30, Padding = new Thickness(10, 5) };
        b.Click += (_, _) => action(); return b;
    }
    private static Button Action(string s, Func<Task> action)
    {
        var b = new Button { Content = s, MinHeight = 30, Padding = new Thickness(10, 5) };
        b.Click += async (_, _) => await action(); return b;
    }
    private void BindPropertyEditors()
    {
        foreach (var (box, action) in new (TextBox Box, Action Commit)[]
        {
            (_fieldName, ApplyFieldProperties), (_fieldX, ApplyFieldProperties),
            (_fieldY, ApplyFieldProperties), (_fieldWidth, ApplyFieldProperties),
            (_fieldHeight, ApplyFieldProperties), (_defaultText, ApplyFieldProperties),
            (_fontSize, ApplyFieldProperties), (_strokeWidth, ApplyFieldProperties), (_pictureAsset, ApplyFieldProperties),
            (_chartTitle, ApplyFieldProperties), (_chartXAxis, ApplyFieldProperties), (_chartYAxis, ApplyFieldProperties),
            (_chartDepthRatio, ApplyFieldProperties),
            (_chartAxisMinimum, ApplyFieldProperties), (_chartAxisMaximum, ApplyFieldProperties),
            (_chartAxisInterval, ApplyFieldProperties), (_chartXAxisAlignment, ApplyFieldProperties),
            (_sectionName, RenameSection), (_sectionHeight, ApplySectionProperties),
            (_pageWidth, ApplyPageSetup), (_pageHeight, ApplyPageSetup),
            (_pageLeft, ApplyPageSetup), (_pageRight, ApplyPageSetup),
            (_pageTop, ApplyPageSetup), (_pageBottom, ApplyPageSetup),
            (_gridSpacing, ApplyGridSpacing)
        })
        {
            _textEditorCommits.Add(box, action);
            box.LostFocus += (_, _) => { if (!_syncing && !_propertyGrid.IsRebuilding) action(); };
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    if (!_syncing && !_propertyGrid.IsRebuilding) action();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    _syncing = true;
                    try { FillProperties(); } finally { _syncing = false; }
                    e.Handled = true;
                }
            };
        }
        foreach (var picker in new[] { _pictureFit, _chartKind, _chartAlignment, _chartQuadrant, _fontFamily, _textJustification, _strokeStyle, _textBorderStyle })
            picker.SelectionChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _chartShowLegend.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _chartGrid.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _chartManualAxis.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _chartAppearance3D.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _pictureAutoSizeImage.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _borderVisible.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        foreach (var check in new[] { _textWordWrap, _textLimitSize, _fieldBold, _fieldItalic, _fieldUnderline })
            check.IsCheckedChanged += (_, _) => { if (!_syncing) ApplyFieldProperties(); };
        _keepTogether.IsCheckedChanged += (_, _) => { if (!_syncing) ApplySectionProperties(); };
        _expandable.IsCheckedChanged += (_, _) => { if (!_syncing) ApplySectionProperties(); };
    }

    private void SelectSectionOnCanvas(string name)
    {
        _pageFirst = false;
        _document.SelectSection(name);
        _document.ClearSelection();
        RefreshEverything();
        _propertyGrid.ScrollToTop();
        _status.Text = $"Selected section '{name}' — edit its properties in the Inspector.";
    }

    // Selection changes must not recreate the underlying ListBoxItem containers:
    // resetting ItemsSource on every arrow-key selection would drop keyboard focus.
    private static void SyncOutlineItems(ListBox list, IEnumerable<string> names)
    {
        var updated = names.ToArray();
        if (list.ItemsSource is not IEnumerable<string> existing ||
            !existing.SequenceEqual(updated, StringComparer.Ordinal))
            list.ItemsSource = updated;
    }

    private void RefreshEverything()
    {
        _syncing = true;
        try
        {
            _documentLabel.Text = $"{(_document.IsModified ? "● " : "")}{_document.Definition.Name}  ·  {_document.Definition.Sections.Count} sections";
            Title = ProductIdentity.DocumentTitle(_documentFileName ?? _document.Definition.Name, _document.IsModified);
            SyncOutlineItems(_sections, _document.Definition.Sections.Select(s => s.Name));
            _sections.SelectedItem = _document.SelectedSection;
            SyncOutlineItems(_fields, _document.ActiveSection.Fields.Select(f => f.Name));
            _fields.SelectedItem = _document.SoleSelectedField?.Name;
            RefreshUnitLabels(); FillProperties(); DrawDesigner(); UpdateCommandStates();
            if (_tabs.SelectedIndex == 1) RenderPreview();
        }
        finally { _syncing = false; }
    }

    /// <summary>Update selection adorners and inspector without rebuilding the reporting canvas.</summary>
    /// <remarks>Only valid for selection changes: content/geometry changes require RefreshEverything.</remarks>
    private void RefreshSelectionOnly()
    {
        // Selection may cross sections or a prior edit may have replaced the definition;
        // in either case rebuild from the authoritative document rather than stale visuals.
        if (!ReferenceEquals(_drawnDefinition, _document.Definition) ||
            !string.Equals(_drawnSection, _document.SelectedSection, StringComparison.OrdinalIgnoreCase))
        {
            RefreshEverything();
            return;
        }
        var syncing = _syncing;
        _syncing = true;
        try
        {
            _fields.SelectedItem = _document.SoleSelectedField?.Name;
            foreach (var section in _document.Definition.Sections)
            foreach (var field in section.Fields)
            {
                var key = section.Name + "\u001f" + field.Name;
                if (!_visibleFields.TryGetValue(key, out var frame))
                {
                    RefreshEverything(); // Visual index no longer agrees with the source.
                    return;
                }
                var selected = string.Equals(section.Name, _document.SelectedSection, StringComparison.OrdinalIgnoreCase) &&
                    _document.SelectedFields.Contains(field.Name);
                frame.BorderBrush = frame.IsFocused ? Brushes.DarkBlue :
                    new SolidColorBrush(Color.Parse(selected ? "#0878CF" : "#8C9CA9"));
                frame.BorderThickness = new Thickness(selected || frame.IsFocused ? 2 : 1);
                AutomationProperties.SetName(frame,
                    $"{field.Name}, {(selected ? "selected" : "not selected")}, field in {section.Name} section");
                if (selected && !_visibleFieldHandles.ContainsKey(key))
                    AddFieldSelectionHandles(key, section, field, frame, LeftRuler, SectionOriginY(section.Name));
                else if (!selected && _visibleFieldHandles.Remove(key, out var oldHandles))
                    foreach (var handle in oldHandles) _surface.Children.Remove(handle);
            }
            FillProperties();
            UpdateCommandStates();
        }
        finally { _syncing = syncing; }
    }

    private void FillProperties()
    {
        // Fill is also called during field-pointer gestures (outside RefreshEverything).
        // Suppress property-grid SelectionChanged / LostFocus commits during synchronization.
        var wasSyncing = _syncing;
        _syncing = true;
        try
        {
        var f = _document.SoleSelectedField;
        _fieldName.Text = f?.Name ?? "";
        _fieldX.Text = U(f?.Bounds.X); _fieldY.Text = U(f?.Bounds.Y);
        _fieldWidth.Text = U(f?.Bounds.Width); _fieldHeight.Text = U(f?.Bounds.Height);
        _defaultText.Text = (f as TextField)?.DefaultValue ?? "";
        _fontSize.Text = F((f as TextField)?.FontSize);
        var foreground = (f as TextField)?.ForeColor ?? RgbColor.Black;
        _foreColorHex.Text = foreground.ToHex();
        _foreColorSwatch.Background = new SolidColorBrush(Color.FromRgb(foreground.R, foreground.G, foreground.B));
        RgbColor? background = f switch { TextField t => t.BackColor, RectangleField rec => rec.BackColor, _ => null };
        _backColorHex.Text = background?.ToHex() ?? "Transparent";
        _backColorSwatch.Background = background is { } bg
            ? new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B)) : Brushes.Transparent;
        _clearBackColorButton.IsEnabled = background is not null;
        var strokeColor = f switch { LineField line => line.StrokeColor,
            RectangleField rectangle => rectangle.BorderColor,
            TextField text => text.BorderColor ?? text.ForeColor, _ => RgbColor.Black };
        _lineColorHex.Text = strokeColor.ToHex();
        _lineColorSwatch.Background = new SolidColorBrush(Color.FromRgb(strokeColor.R, strokeColor.G, strokeColor.B));
        _strokeWidth.Text = (f switch { LineField line => line.StrokeWidth,
            RectangleField rectangle => rectangle.BorderWidth,
            TextField text => text.BorderWidth, _ => 1 }).ToString("0.###", CultureInfo.InvariantCulture);
        _strokeStyle.SelectedItem = f switch { LineField line => line.Style,
            RectangleField rectangle => rectangle.BorderStyle, _ => StrokeStyle.Solid };
        _textBorderStyle.SelectedItem = (f as TextField)?.BorderStyle ?? TextBorderStyle.Solid;
        _borderVisible.IsChecked = f switch { RectangleField r => r.BorderVisible,
            TextField t => t.BorderVisible, _ => true };
        _lineColorButton.IsEnabled = f is LineField or RectangleField or TextField;
        _strokeWidth.IsEnabled = f is LineField or RectangleField or TextField;
        _strokeStyle.IsEnabled = f is LineField or RectangleField;
        _textBorderStyle.IsEnabled = f is TextField;
        _defaultText.IsEnabled = f is TextField; _fontSize.IsEnabled = f is TextField;
        // Preserve the actual installed family in the inline Name cell; switching
        // back to a PDF standard family clears the optional installed-font name.
        foreach (var old in _fontFamily.Items.OfType<string>().ToArray()) _fontFamily.Items.Remove(old);
        if (f is TextField { FontName: { } fontName })
        {
            _fontFamily.Items.Add(fontName);
            _fontFamily.SelectedItem = fontName;
        }
        else _fontFamily.SelectedItem = (f as TextField)?.FontFamily ?? StandardFontFamily.Helvetica;
        _textJustification.SelectedItem = (f as TextField)?.Justification ?? TextJustification.Left;
        _textWordWrap.IsChecked = (f as TextField)?.WordWrap ?? true;
        _textLimitSize.IsChecked = (f as TextField)?.LimitSize ?? false;
        _fieldBold.IsChecked = (f as TextField)?.Bold ?? false;
        _fieldItalic.IsChecked = (f as TextField)?.Italic ?? false;
        _fieldUnderline.IsChecked = (f as TextField)?.Underline ?? false;
        _chartKind.SelectedItem = (f as ChartField)?.Kind ?? ChartKind.Bar;
        _chartAlignment.SelectedItem = (f as ChartField)?.Alignment is { } align ? align : "Automatic (chart type)";
        _chartAlignment.IsEnabled = (f as ChartField)?.Kind is ChartKind.Bar or ChartKind.Column;
        _chartQuadrant.SelectedItem = (f as ChartField)?.Quadrant is { } q ? q : "Legacy default (unset)";
        _chartXAxisAlignment.Text = ((f as ChartField)?.XAxisAlignment ?? 0).ToString(CultureInfo.InvariantCulture);
        _chartQuadrant.IsEnabled = (f as ChartField)?.Kind is ChartKind.Bar or ChartKind.Column or
            ChartKind.Line or ChartKind.Area or ChartKind.StepLine or ChartKind.Scatter;
        _chartShowLegend.IsChecked = (f as ChartField)?.ShowLegend ?? true;
        _chartTitle.Text = (f as ChartField)?.Title ?? "";
        _chartXAxis.Text = (f as ChartField)?.XAxisLabel ?? "";
        _chartYAxis.Text = (f as ChartField)?.YAxisLabel ?? "";
        _chartGrid.IsChecked = (f as ChartField)?.GridLines ?? false;
        _chartAppearance3D.IsChecked = (f as ChartField)?.Appearance3D ?? false;
        _chartDepthRatio.Text = ((f as ChartField)?.DepthRatio ?? 0.10).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        _chartManualAxis.IsChecked = (f as ChartField)?.AxisMinimum is not null;
        _chartAxisMinimum.Text = FormatChartLimit((f as ChartField)?.AxisMinimum, 0);
        _chartAxisMaximum.Text = FormatChartLimit((f as ChartField)?.AxisMaximum, 100);
        _chartAxisInterval.Text = FormatChartLimit((f as ChartField)?.AxisInterval, 10);
        _pictureAsset.Text = (f as PictureField)?.AssetKey ?? "";
        _pictureFit.SelectedItem = (f as PictureField)?.Fit ?? PictureFit.Contain;
        _pictureAutoSizeImage.IsChecked = (f as PictureField)?.AutoSizeImage ?? false;
        _pictureFit.IsEnabled = (f as PictureField)?.AutoSizeImage != true;
        _sectionName.Text = _document.ActiveSection.Name;
        _sectionHeight.Text = U(_document.ActiveSection.Height);
        _keepTogether.IsChecked = _document.ActiveSection.KeepTogether;
        _expandable.IsChecked = _document.ActiveSection.Expandable;
        var pg = _document.Definition.Page;
        _pageWidth.Text = U(pg.Width); _pageHeight.Text = U(pg.Height);
        _pageLeft.Text = U(pg.MarginLeft); _pageRight.Text = U(pg.MarginRight);
        _pageTop.Text = U(pg.MarginTop); _pageBottom.Text = U(pg.MarginBottom);
        _gridSpacing.Text = U(_snapStepPoints);
        _orientationPicker.SelectedItem = pg.Width > pg.Height ? "Landscape" : "Portrait";
        var (shortSide, longSide) = (Math.Min(pg.Width, pg.Height), Math.Max(pg.Width, pg.Height));
        _paperPicker.SelectedItem = Math.Abs(shortSide - 612) < .1 && Math.Abs(longSide - 792) < .1 ? "US Letter" :
            Math.Abs(shortSide - 612) < .1 && Math.Abs(longSide - 1008) < .1 ? "US Legal" :
            Math.Abs(shortSide - 595.28) < .1 && Math.Abs(longSide - 841.89) < .1 ? "A4" : "Custom";
        var objects = new List<InspectorObject> { new("Page", "", null) };
        if (_document.SelectedFields.Count > 1)
            objects.Add(new InspectorObject("Multiple", _document.SelectedSection, null));
        foreach (var sec in _document.Definition.Sections)
        {
            objects.Add(new InspectorObject("Section", sec.Name, null));
            objects.AddRange(sec.Fields.Select(field => new InspectorObject("Field", sec.Name, field.Name)));
        }
        _inspectorObjectPicker.ItemsSource = objects;
        _inspectorObjectPicker.SelectedItem = _pageFirst ? objects[0] :
            _document.SelectedFields.Count > 1 ? objects.First(o => o.Kind == "Multiple") :
            f is not null ? objects.First(o => o.Kind == "Field" && o.Section == _document.SelectedSection && o.Field == f.Name) :
            objects.First(o => o.Kind == "Section" && o.Section == _document.SelectedSection);
        var target = _pageFirst ? "Report page" : f is not null ? $"{f.TypeId}  ·  {f.Name}"
            : _document.SelectedFields.Count > 1 ? $"{_document.SelectedFields.Count} selected fields" : $"Section  ·  {_document.SelectedSection}";
        _propertyGrid.Show(target, !_pageFirst && _document.SelectedFields.Count > 1 ? [] : PropertiesFor(f));
        }
        finally { _syncing = wasSyncing; }
    }
    private IReadOnlyList<PropertyGridEntry> PropertiesFor(IReportField? selectedField)
    {
        var editors = new Dictionary<string, Control>(StringComparer.Ordinal)
        {
            ["page.paper"] = _paperPicker, ["page.orientation"] = _orientationPicker,
            ["page.width"] = _pageWidth, ["page.height"] = _pageHeight,
            ["page.left"] = _pageLeft, ["page.right"] = _pageRight,
            ["page.top"] = _pageTop, ["page.bottom"] = _pageBottom,
            ["page.grid"] = _gridSpacing,
            ["section.name"] = _sectionName, ["section.height"] = _sectionHeight,
            ["section.together"] = _keepTogether, ["section.expandable"] = _expandable,
            ["field.name"] = _fieldName, ["field.x"] = _fieldX, ["field.y"] = _fieldY,
            ["field.width"] = _fieldWidth, ["field.height"] = _fieldHeight,
            ["text.value"] = _defaultText, ["text.wrap"] = _textWordWrap,
            ["text.limitSize"] = _textLimitSize,
            ["text.borderVisible"] = _borderVisible, ["text.borderWidth"] = _strokeWidth,
            ["text.borderColor"] = _lineColorButton, ["text.borderStyle"] = _textBorderStyle,
            ["text.justification"] = _textJustification, ["text.foreColor"] = _foreColorButton,
            ["text.backColor"] = _backColorEditor,
            ["rectangle.backColor"] = _backColorEditor,
            ["rectangle.borderVisible"] = _borderVisible,
            ["rectangle.borderColor"] = _lineColorButton,
            ["rectangle.borderWidth"] = _strokeWidth,
            ["rectangle.borderStyle"] = _strokeStyle,
            ["line.strokeColor"] = _lineColorButton,
            ["line.strokeWidth"] = _strokeWidth,
            ["line.style"] = _strokeStyle,
            ["text.family"] = _fontFamily,
            ["text.size"] = _fontSize, ["text.bold"] = _fieldBold,
            ["text.italic"] = _fieldItalic, ["text.underline"] = _fieldUnderline,
            ["picture.asset"] = _pictureAsset, ["picture.fit"] = _pictureFit,
            ["picture.autoSizeImage"] = _pictureAutoSizeImage,
            ["chart.kind"] = _chartKind, ["chart.alignment"] = _chartAlignment,
            ["chart.quadrant"] = _chartQuadrant, ["chart.labels"] = _chartShowLegend,
            ["chart.title"] = _chartTitle, ["chart.xAxis"] = _chartXAxis,
            ["chart.yAxis"] = _chartYAxis, ["chart.grid"] = _chartGrid,
            ["chart.appearance3D"] = _chartAppearance3D, ["chart.depthRatio"] = _chartDepthRatio,
            ["chart.customAxis"] = _chartManualAxis,
            ["chart.axisMinimum"] = _chartAxisMinimum, ["chart.axisMaximum"] = _chartAxisMaximum,
            ["chart.axisInterval"] = _chartAxisInterval, ["chart.xAxisAlignment"] = _chartXAxisAlignment
        };
        IEnumerable<DesignerProperty> definition = _pageFirst ? PropertyCatalog.Page : selectedField is null
            ? PropertyCatalog.Section : PropertyCatalog.Field.Concat(selectedField switch
            {
                TextField => PropertyCatalog.Text, LineField => PropertyCatalog.Line,
                RectangleField => PropertyCatalog.Rectangle, PictureField => PropertyCatalog.Picture,
                ChartField => PropertyCatalog.Chart, _ => Array.Empty<DesignerProperty>()
            });
        var schema = definition.ToArray();
        PropertyCatalog.Validate(schema);
        return schema.Select(d => new PropertyGridEntry(d,
            editors.TryGetValue(d.Key, out var editor) ? editor : null,
            d.Key switch
            {
                "text.font" when selectedField is TextField t => () =>
                    $"{t.FontName ?? t.FontFamily.ToString()}, {t.FontSize:0.##} pt" + (t.Bold ? ", Bold" : "") +
                    (t.Italic ? ", Italic" : "") + (t.Underline ? ", Underline" : ""),
                "page.margins" => () => $"L {U(_document.Definition.Page.MarginLeft)}, " +
                    $"R {U(_document.Definition.Page.MarginRight)}, " +
                    $"T {U(_document.Definition.Page.MarginTop)}, " +
                    $"B {U(_document.Definition.Page.MarginBottom)} {Measurements.Symbol(_unit)}",
                _ => null
            },
            d.Key == "text.font" && selectedField is TextField ? OpenFontSelectionDialogAsync : null)).ToArray();
    }

    /// <summary>Apply the dialog's five font settings as one validated undoable edit.</summary>
    private void CommitFontSelection(string sectionName, string fieldName, FontSelection choice)
    {
        choice.Validate();
        if (_document.SelectedSection != sectionName ||
            _document.SoleSelectedField is not TextField active || active.Name != fieldName)
        {
            _status.Text = "Font change cancelled: the selected field changed while the dialog was open.";
            return;
        }
        var changed = choice.Apply(active);
        if (changed == active) return; // OK without edits is not an undo transaction.
        Edit(() => _document.UpdateField(changed, active.Name), "Font updated");
    }

    private async Task OpenFontSelectionDialogAsync()
    {
        if (_document.SoleSelectedField is not TextField current) return;
        var section = _document.SelectedSection;
        var name = current.Name;
        var dialog = new FontSelectionDialog(FontSelection.From(current));
        FontSelection? choice = await dialog.ShowDialog<FontSelection?>(this);
        if (choice is not null) CommitFontSelection(section, name, choice);
    }

    /// <summary>Stage a color; commit once only if the same field remains selected.</summary>
    private async Task OpenForeColorDialogAsync()
    {
        if (_document.SoleSelectedField is not TextField current) return;
        var section = _document.SelectedSection;
        var field = current.Name;
        var choice = await new ColorSelectionDialog(current.ForeColor).ShowDialog<RgbColor?>(this);
        if (choice is null) return;
        if (_document.SelectedSection != section ||
            _document.SoleSelectedField is not TextField active || active.Name != field)
        {
            _status.Text = "Color change cancelled: the selected field changed while the dialog was open.";
            return;
        }
        if (active.ForeColor == choice.Value) return;
        Edit(() => _document.UpdateField(active with { ForeColor = choice.Value }, field), "Text foreground color updated");
    }

    /// <summary>Background is absent by default; user may choose an opaque fill or clear it.</summary>
    private async Task OpenBackColorDialogAsync()
    {
        var current = _document.SoleSelectedField;
        RgbColor? existing = current switch
        {
            TextField t => t.BackColor,
            RectangleField rec => rec.BackColor,
            _ => null
        };
        if (current is not (TextField or RectangleField)) return;
        var section = _document.SelectedSection;
        var name = current.Name;
        var selection = await new ColorSelectionDialog(existing ?? new RgbColor(255, 255, 255), "background")
            .ShowDialog<RgbColor?>(this);
        if (selection is not { } color) return;
        if (_document.SelectedSection != section || _document.SoleSelectedField?.Name != name)
        {
            _status.Text = "Background change cancelled: the selected field changed while the dialog was open.";
            return;
        }
        IReportField? changed = _document.SoleSelectedField switch
        {
            TextField t => t with { BackColor = color },
            RectangleField rec => rec with { BackColor = color },
            _ => null
        };
        if (changed is not null && !Equals(changed, _document.SoleSelectedField))
            Edit(() => _document.UpdateField(changed, name), "Field background color updated");
    }

    private void ClearBackColor()
    {
        if (_syncing || _document.SoleSelectedField is not { } active) return;
        IReportField? cleared = active switch
        {
            TextField t when t.BackColor is not null => t with { BackColor = null },
            RectangleField rec when rec.BackColor is not null => rec with { BackColor = null },
            _ => null
        };
        if (cleared is not null) Edit(() => _document.UpdateField(cleared, active.Name), "Field background cleared (transparent)");
    }

    private async Task OpenLineColorDialogAsync()
    {
        var original = _document.SoleSelectedField;
        if (original is not (LineField or RectangleField or TextField)) return;
        var section = _document.SelectedSection;
        var name = original.Name;
        var existing = original switch { LineField line => line.StrokeColor,
            RectangleField rectangle => rectangle.BorderColor,
            TextField text => text.BorderColor ?? text.ForeColor, _ => RgbColor.Black };
        var selection = await new ColorSelectionDialog(existing, "stroke")
            .ShowDialog<RgbColor?>(this);
        if (selection is not { } color) return;
        if (_document.SelectedSection != section || _document.SoleSelectedField?.Name != name)
        {
            _status.Text = "Stroke color change cancelled: the selected field changed while the dialog was open.";
            return;
        }
        IReportField? updated = _document.SoleSelectedField switch
        {
            LineField line => line with { StrokeColor = color },
            RectangleField rectangle => rectangle with { BorderColor = color },
            TextField text => text with { BorderColor = color },
            _ => null
        };
        if (updated is not null && !Equals(updated, _document.SoleSelectedField))
            Edit(() => _document.UpdateField(updated, name), "Stroke color updated");
    }

    private static string F(double? number) => number?.ToString("0.###", CultureInfo.InvariantCulture) ?? "";
    private string U(double? points) => points is null ? "" :
        Measurements.FromPoints(points.Value, _unit).ToString(
            _unit switch { MeasurementUnit.Inches => "0.###", MeasurementUnit.Centimeters => "0.###",
                MeasurementUnit.Millimeters => "0.##", MeasurementUnit.Points => "0.###",
                _ => "0.#" }, CultureInfo.InvariantCulture);
    // Physical resize gestures honor the same user-configured snap interval as field editing.
    // Disable Snap for precise freeform dragging, or enter a number in the inspector.
    private double SnapPhysicalLength(double candidate, double minimum)
    {
        var points = Math.Max(minimum, candidate);
        if (_snapToggle.IsChecked == true && _snapStepPoints > 0)
            points = Math.Max(minimum, Math.Round(points / _snapStepPoints, MidpointRounding.AwayFromZero) * _snapStepPoints);
        return Math.Round(points, 3);
    }

    private static double Parse(TextBox box) => double.Parse(box.Text ?? "", NumberStyles.Float, CultureInfo.InvariantCulture);
    private double ParseLength(TextBox box, double originalPoints)
    {
        // Preserve exact saved points on a no-op property apply (including repeated unit switches).
        if (string.Equals(box.Text?.Trim(), U(originalPoints), StringComparison.Ordinal)) return originalPoints;
        return Measurements.ToPoints(Parse(box), _unit);
    }
    private void RefreshUnitLabels()
    {
        _workspaceUnitsLabel.Text = $"DESIGN WORKSPACE   •   {Measurements.Symbol(_unit)}";
        // Short, stable toolbar label avoids clipping when the application is narrow.
        // Exact snap interval remains visible in the tooltip and Page Setup inspector.
        _snapToggle.Content = "Snap";
        ToolTip.SetTip(_snapToggle, $"Snap fields, sections, and page width to {U(_snapStepPoints)} {Measurements.Symbol(_unit)} (change spacing in Page Setup)");
    }
    private void Edit(Action action, string label)
    {
        try
        {
            var prior = _document.Definition;
            action();
            if (ReferenceEquals(prior, _document.Definition))
            {
                // Clipboard and no-op commands must not discard existing live controls.
                RefreshSelectionOnly();
            }
            else if (!TryRefreshEditedFields(prior)) RefreshEverything();
            _unresolvedPropertyValidationError = false;
            _status.Text = label;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException or FormatException or OverflowException)
        {
            // An invalid value must not remain visible as though it had been saved.
            RefreshEverything();
            _rejectedPropertyEditVersion++;
            _unresolvedPropertyValidationError = true;
            _status.Text = $"Edit rejected: {e.Message}";
        }
    }
    private void Align(AlignmentDirection direction) => Edit(() => _document.AlignSelected(direction), $"Aligned selected fields: {direction} (two or more required)");
    private void AddSection()
    {
        var n = 1; while (_document.Definition.Sections.Any(s => s.Name.Equals($"Section{n}", StringComparison.OrdinalIgnoreCase))) n++;
        Edit(() => _document.AddSection($"Section{n}"), "Section added. Sections print only when invoked by the developer.");
    }
    private void ApplyFieldProperties()
    {
        var f = _document.SoleSelectedField;
        if (f is null) { _status.Text = "Select exactly one field to edit its properties."; return; }
        Edit(() =>
        {
            var bounds = new FieldBounds(ParseLength(_fieldX, f.Bounds.X), ParseLength(_fieldY, f.Bounds.Y),
                ParseLength(_fieldWidth, f.Bounds.Width), ParseLength(_fieldHeight, f.Bounds.Height));
            IReportField change = f switch
            {
                TextField t => t with { Name = _fieldName.Text ?? "", Bounds = bounds, DefaultValue = _defaultText.Text ?? "",
                    FontSize = Parse(_fontSize), FontFamily = _fontFamily.SelectedItem is StandardFontFamily font ? font : t.FontFamily,
                    FontName = _fontFamily.SelectedItem is StandardFontFamily ? null : t.FontName,
                    Justification = _textJustification.SelectedItem is TextJustification j ? j : t.Justification,
                    WordWrap = _textWordWrap.IsChecked == true, LimitSize = _textLimitSize.IsChecked == true,
                    BorderVisible = _borderVisible.IsChecked == true, BorderWidth = Parse(_strokeWidth),
                    BorderStyle = _textBorderStyle.SelectedItem is TextBorderStyle bs ? bs : t.BorderStyle,
                    Bold = _fieldBold.IsChecked == true,
                    Italic = _fieldItalic.IsChecked == true, Underline = _fieldUnderline.IsChecked == true },
                LineField l => l with { Name = _fieldName.Text ?? "", Bounds = bounds,
                    StrokeWidth = Parse(_strokeWidth),
                    Style = _strokeStyle.SelectedItem is StrokeStyle style ? style : l.Style },
                RectangleField r => r with { Name = _fieldName.Text ?? "", Bounds = bounds,
                    BorderWidth = Parse(_strokeWidth), BorderVisible = _borderVisible.IsChecked == true,
                    BorderStyle = _strokeStyle.SelectedItem is StrokeStyle style ? style : r.BorderStyle },
                ChartField chart => chart with { Name = _fieldName.Text ?? "", Bounds = bounds,
                    Kind = _chartKind.SelectedItem is ChartKind kind ? kind : ChartKind.Bar,
                    Alignment = _chartKind.SelectedItem is ChartKind.Bar or ChartKind.Column &&
                                _chartAlignment.SelectedItem is ChartAlignment alignment ? alignment : null,
                    Quadrant = _chartKind.SelectedItem is ChartKind.Bar or ChartKind.Column or
                        ChartKind.Line or ChartKind.Area or ChartKind.StepLine or ChartKind.Scatter &&
                        _chartQuadrant.SelectedItem is ChartQuadrant quadrant ? quadrant : null,
                    ShowLegend = _chartShowLegend.IsChecked == true,
                    Title = string.IsNullOrEmpty(_chartTitle.Text) ? null : _chartTitle.Text,
                    XAxisLabel = string.IsNullOrEmpty(_chartXAxis.Text) ? null : _chartXAxis.Text,
                    YAxisLabel = string.IsNullOrEmpty(_chartYAxis.Text) ? null : _chartYAxis.Text,
                    GridLines = _chartGrid.IsChecked == true,
                    Appearance3D = _chartAppearance3D.IsChecked == true,
                    DepthRatio = Parse(_chartDepthRatio),
                    AxisMinimum = _chartManualAxis.IsChecked == true ? Parse(_chartAxisMinimum) : null,
                    AxisMaximum = _chartManualAxis.IsChecked == true ? Parse(_chartAxisMaximum) : null,
                    AxisInterval = _chartManualAxis.IsChecked == true ? Parse(_chartAxisInterval) : null,
                    XAxisAlignment = checked((short)Parse(_chartXAxisAlignment)) },
                PictureField pic => pic with { Name = _fieldName.Text ?? "", Bounds = bounds,
                    AssetKey = string.IsNullOrWhiteSpace(_pictureAsset.Text) ? null : _pictureAsset.Text.Trim(),
                    Fit = _pictureFit.SelectedItem is PictureFit fit ? fit : PictureFit.Contain,
                    AutoSizeImage = _pictureAutoSizeImage.IsChecked == true },
                _ => throw new NotSupportedException($"No properties registered for '{f.TypeId}'.")
            };
            if (!Equals(change, f)) _document.UpdateField(change, f.Name);
        }, "Field properties updated");
    }
    private void ApplySectionProperties() => Edit(() =>
    {
        var current = _document.ActiveSection;
        var height = ParseLength(_sectionHeight, current.Height);
        var together = _keepTogether.IsChecked == true;
        var expandable = _expandable.IsChecked == true;
        if (height != current.Height || together != current.KeepTogether || expandable != current.Expandable)
            _document.UpdateSection(height, together, expandable);
    }, "Section properties updated");
    private void ApplyGridSpacing()
    {
        try
        {
            var step = Measurements.ToPoints(Parse(_gridSpacing), _unit);
            if (step < 1 || step > 72 || !double.IsFinite(step))
                throw new ArgumentOutOfRangeException(nameof(step), "Grid spacing must be between 1 pt and 1 inch.");
            _snapStepPoints = step;
            RefreshEverything();
            _unresolvedPropertyValidationError = false;
            _status.Text = $"Grid / snap spacing: {U(step)} {Measurements.Symbol(_unit)} (designer preference).";
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        { _rejectedPropertyEditVersion++; _unresolvedPropertyValidationError = true;
            _status.Text = "Grid spacing rejected: " + ex.Message; }
    }
    private void ApplyPageSetup()
    {
        Edit(() => _document.UpdatePage(new PageSettings(
            ParseLength(_pageWidth, _document.Definition.Page.Width),
            ParseLength(_pageHeight, _document.Definition.Page.Height),
            ParseLength(_pageLeft, _document.Definition.Page.MarginLeft),
            ParseLength(_pageTop, _document.Definition.Page.MarginTop),
            ParseLength(_pageRight, _document.Definition.Page.MarginRight),
            ParseLength(_pageBottom, _document.Definition.Page.MarginBottom))), "Page setup applied. New dimensions and margins are saved with the report.");
    }
    private void ShowPageProperties()
    {
        _pageFirst = true;
        _syncing = true;
        try { FillProperties(); }
        finally { _syncing = false; }
        _propertyGrid.ScrollToTop();
        _status.Text = "Page setup: choose orientation and paper dimensions, then Apply page setup.";
    }
    // Document replacement is a focus transition as well as a data transition.
    // Keep the editing context on the newly selected section rather than the
    // sample gallery button/ComboBox, which intentionally owns Delete when focused.
    // Guard the deferred action against a second document switch before Loaded.
    private void FocusActiveSectionAfterDocumentOpen()
    {
        var openedEpoch = _documentEpoch;
        var section = _document.SelectedSection;
        Dispatcher.UIThread.Post(() =>
        {
            if (openedEpoch != _documentEpoch || _tabs.SelectedIndex != 0 || !IsVisible ||
                !string.Equals(_document.SelectedSection, section, StringComparison.OrdinalIgnoreCase))
                return;
            if (_visibleSectionHeaders.TryGetValue(section, out var header) && header.Focus())
            {
                header.BringIntoView();
                return;
            }
            // Fallback for a still-unrealized canvas: focus the selected outline item.
            var selected = _sections.GetVisualDescendants().OfType<ListBoxItem>()
                .FirstOrDefault(item => item.IsSelected);
            if (selected?.Focus() != true) _sections.Focus();
        }, DispatcherPriority.Loaded);
    }

    // Repainting the report creates new field controls. Re-focus the corresponding
    // new element after a keyboard activation so the next Tab reaches the next field.
    private void RestoreCanvasFocus(string section, string? field)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var target = field is null
                ? (_visibleSectionHeaders.TryGetValue(section, out var header) ? header : null)
                : (_visibleFields.TryGetValue(section + "\u001f" + field, out var frame) ? frame : null);
            if (target?.Focus() == true) target.BringIntoView();
        }, DispatcherPriority.Loaded);
    }

    // Use the origin of a routed key event, rather than the remembered report selection,
    // to decide whether a document-object shortcut may run. A focused ComboBox, gallery,
    // property editor, toolbar or layout preview must never delete a report field/section.
    private static bool IsWithinVisual(object? origin, Visual target)
    {
        if (origin is not Visual visual) return false;
        return ReferenceEquals(visual, target) ||
            visual.GetVisualAncestors().Any(parent => ReferenceEquals(parent, target));
    }

    private bool IsObjectKeyboardContext(object? origin) => _tabs.SelectedIndex == 0 &&
        (IsWithinVisual(origin, _sections) || IsWithinVisual(origin, _fields) ||
         IsWithinVisual(origin, _surface));

    private static TextBox? TextEditorForKeyOrigin(object? origin)
    {
        if (origin is TextBox editor) return editor;
        return origin is Visual visual
            ? visual.GetVisualAncestors().OfType<TextBox>().FirstOrDefault()
            : null;
    }

    private bool TryCommitEditorBeforeSave(object? keyOrigin)
    {
        var editor = TextEditorForKeyOrigin(keyOrigin);
        if (editor is null) return true;
        if (!_textEditorCommits.TryGetValue(editor, out var commit))
        {
            // Never silently save a stale report when a future property-grid editor
            // gains a text control without a commit/validation registration.
            if (!IsWithinVisual(editor, _propertyGrid)) return true;
            _status.Text = "Save blocked: finish editing this property before saving.";
            return false;
        }
        if (_syncing || _propertyGrid.IsRebuilding)
        {
            _status.Text = "Save blocked: property editor is still updating.";
            return false;
        }
        var priorFailures = _rejectedPropertyEditVersion;
        commit();
        return _rejectedPropertyEditVersion == priorFailures;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        // Document-level shortcuts are available even with a text caret in Properties.
        // Ctrl+S commits/validates the pending editor synchronously before serialization.
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.S)
        {
            if (TryCommitEditorBeforeSave(e.Source)) _ = SaveDefinitionAsync();
            e.Handled = true;
            return;
        }
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.N)
        { if (TryCommitEditorBeforeSave(e.Source)) _ = NewDefinitionAsync(); e.Handled = true; return; }
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.O)
        { if (TryCommitEditorBeforeSave(e.Source)) _ = OpenDefinitionAsync(); e.Handled = true; return; }
        // Standard caret/text-selection operations remain owned by the TextBox.
        if (TextEditorForKeyOrigin(e.Source) is not null) return;
        if (e.Key == Key.Escape && _gesture is not null && IsObjectKeyboardContext(e.Source))
        { _gesture = null; RefreshEverything(); e.Handled = true; return; }
        // Only the currently focused canvas field is eligible for geometry shortcuts.
        if (IsObjectKeyboardContext(e.Source) && e.Source is Border focusedField &&
            _visibleFields.Any(pair => ReferenceEquals(pair.Value, focusedField) &&
                pair.Key.StartsWith(_document.SelectedSection + "\u001f", StringComparison.OrdinalIgnoreCase) &&
                _document.SelectedFields.Contains(pair.Key[(pair.Key.IndexOf('\u001f') + 1)..])) &&
            e.Key is (Key.Left or Key.Right or Key.Up or Key.Down) && _document.SelectedFields.Count > 0)
        {
            var step = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 6.0 : 1.0;
            var (dx, dy) = e.Key switch
            {
                Key.Left => (-step, 0.0), Key.Right => (step, 0.0),
                Key.Up => (0.0, -step), _ => (0.0, step)
            };
            var focusedKey = _visibleFields.First(pair => ReferenceEquals(pair.Value, focusedField)).Key;
            var separator = focusedKey.IndexOf('\u001f');
            Edit(() => _document.MoveSelected(dx, dy), "Selection nudged with keyboard");
            RestoreCanvasFocus(focusedKey[..separator], focusedKey[(separator + 1)..]);
            e.Handled = true; return;
        }
        // Undo/Redo are document commands, not canvas-only commands: a section
        // confirmation dialog can return focus to a toolbar, outline or the window.
        // TextBox Ctrl+Z/Y must remain native text-editing operations (see above).
        if (_tabs.SelectedIndex == 0 && e.KeyModifiers == KeyModifiers.Control && e.Key == Key.Z)
        {
            if (_document.CanUndo) { UndoChange(); e.Handled = true; }
            return;
        }
        if (_tabs.SelectedIndex == 0 && e.KeyModifiers == KeyModifiers.Control && e.Key == Key.Y)
        {
            if (_document.CanRedo) { RedoChange(); e.Handled = true; }
            return;
        }
        if (_tabs.SelectedIndex == 0 && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) && e.Key == Key.Z)
        {
            if (_document.CanRedo) { RedoChange(); e.Handled = true; }
            return;
        }
        if (!IsObjectKeyboardContext(e.Source)) return;
        if (e.Key == Key.Delete && e.KeyModifiers == KeyModifiers.None)
        {
            if (_deleteCommand?.IsEnabled == true)
            { _ = ConfirmDeleteSelectionAsync(); e.Handled = true; }
            return;
        }
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.C) { CopySelection(); e.Handled = true; }
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.X) { CutSelection(); e.Handled = true; }
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.V) { PasteFields(); e.Handled = true; }
    }

    private void SetZoom(double factor)
    {
        if (!double.IsFinite(factor) || factor < .5 || factor > 2.5)
            throw new ArgumentOutOfRangeException(nameof(factor), "Supported zoom is 50%–250%.");
        _fitWidth = false;
        _zoom = factor;
        ApplyZoom(); ApplyPreviewZoom();
        _status.Text = $"Design zoom: {_zoom:P0}; field coordinates remain in report points.";
    }

    private void ApplyZoom()
    {
        if (_fitWidth && _surface.Width > 0 && _designScroll.Bounds.Width > 0)
            _zoom = Math.Clamp((_designScroll.Bounds.Width - 34) / _surface.Width, .5, 2.5);
        _surface.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
        _surface.RenderTransform = new ScaleTransform(_zoom, _zoom);
        _surfaceHost.Width = _surface.Width * _zoom;
        _surfaceHost.Height = _surface.Height * _zoom;
    }

    private void DrawDesigner()
    {
        _surface.Children.Clear();
        ReleaseDesignerPictureBitmaps();
        _visibleFields.Clear(); _visibleFieldHandles.Clear(); _visibleSectionHeaders.Clear();
        _drawnDefinition = _document.Definition;
        _drawnSection = _document.SelectedSection;
        var width = _document.Definition.Page.Width - _document.Definition.Page.MarginLeft - _document.Definition.Page.MarginRight;
        var total = _document.Definition.Sections.Sum(s => SectionTitleHeight + s.Height + SectionGap);
        _surface.Width = Math.Max(width + LeftRuler + 62, 200);
        _surface.Height = TopRuler + total + 28;
        ApplyZoom();
        // Physical ruler marks measured from the section-origin, not the window border.
        var majorSpace = _unit is MeasurementUnit.Millimeters or MeasurementUnit.Centimeters
            ? Measurements.ToPoints(1, MeasurementUnit.Centimeters) : 72.0;
        for (var tickIndex = 0; tickIndex * majorSpace / 4 <= width + .001; tickIndex++)
        {
            var x = tickIndex * majorSpace / 4;
            var major = tickIndex % 4 == 0;
            AddLine(LeftRuler + x, TopRuler - (major ? 20 : 12), LeftRuler + x, TopRuler - 3, Brushes.SlateGray, 1);
            if (major) AddLabel(RulerLabel(x), LeftRuler + x + 2, 0, 10, Brushes.DimGray);
        }
        var y = TopRuler;
        var index = 0;
        foreach (var section in _document.Definition.Sections)
        {
            var isActive = section.Name.Equals(_document.SelectedSection, StringComparison.OrdinalIgnoreCase);
            var title = new Border
            {
                Focusable = true, IsTabStop = true,
                Width = width, Height = SectionTitleHeight,
                Background = new SolidColorBrush(Color.Parse(isActive ? "#BCDDF5" : "#DCE2E8")),
                BorderBrush = new SolidColorBrush(Color.Parse(isActive ? "#0878CF" : "#8899AA")),
                BorderThickness = new Thickness(isActive ? 2 : 1),
                Child = new TextBlock { Text = $"{section.Name}    ·    {U(section.Height)} {Measurements.Symbol(_unit)}    ·    {section.Fields.Count} {(section.Fields.Count == 1 ? "field" : "fields")}" + (section.KeepTogether ? "    ·    keep together" : ""),
                    FontSize = 12, FontWeight = FontWeight.SemiBold,
                    // Section headers are authoring chrome on a permanently light page canvas.
                    // Their contrast must not depend on the application's Dark/Light theme.
                    Foreground = new SolidColorBrush(Color.Parse("#173B59")),
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0) }
            };
            var captured = section.Name;
            _visibleSectionHeaders[captured] = title;
            AutomationProperties.SetName(title, $"Report section {captured}");
            ToolTip.SetTip(title, $"{captured} section. Space/Enter selects; Delete opens confirmation; Ctrl+Z undoes.");
            title.GotFocus += (_, _) => title.BorderBrush = Brushes.DarkBlue;
            title.LostFocus += (_, _) => title.BorderBrush = new SolidColorBrush(Color.Parse(
                _document.SelectedSection.Equals(captured, StringComparison.OrdinalIgnoreCase) ? "#0878CF" : "#8899AA"));
            title.KeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Space or Key.Enter) || e.KeyModifiers != KeyModifiers.None) return;
                SelectSectionOnCanvas(captured);
                RestoreCanvasFocus(captured, null);
                e.Handled = true;
            };
            title.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(_surface).Properties.IsLeftButtonPressed) return;
                SelectSectionOnCanvas(captured);
                RestoreCanvasFocus(captured, null);
                e.Handled = true;
            };
            Canvas.SetLeft(title, LeftRuler); Canvas.SetTop(title, y); _surface.Children.Add(title);
            y += SectionTitleHeight;
            var body = new Border { Width = width, Height = section.Height,
                Background = new SolidColorBrush(Color.Parse(isActive ? "#F5FAFF" : "#FFFFFF")),
                BorderBrush = new SolidColorBrush(Color.Parse(isActive ? "#0878CF" : "#B8C2CC")),
                BorderThickness = new Thickness(isActive ? 2 : 1) };
            Canvas.SetLeft(body, LeftRuler); Canvas.SetTop(body, y); _surface.Children.Add(body);
            var step = _snapStepPoints;
            if (_gridToggle.IsChecked == true)
            {
                for (var gx = step; gx < width; gx += step * 2)
                    AddLine(LeftRuler + gx, y, LeftRuler + gx, y + section.Height, new SolidColorBrush(Color.Parse("#EFF1F4")), .5);
                for (var gy = step * 2; gy < section.Height; gy += step * 2)
                    AddLine(LeftRuler, y + gy, LeftRuler + width, y + gy, new SolidColorBrush(Color.Parse("#EFF1F4")), .5);
            }
            for (var tickIndex = 0; tickIndex * majorSpace / 4 < section.Height; tickIndex++)
            {
                var tick = tickIndex * majorSpace / 4;
                var major = tickIndex % 4 == 0;
                AddLine(LeftRuler - (major ? 18 : 10), y + tick, LeftRuler - 2, y + tick, Brushes.SlateGray, 1);
                if (major) AddLabel(RulerLabel(tick), LeftRuler - 46, y + tick - 7, 10, Brushes.DimGray);
            }
            foreach (var field in section.Fields) DrawField(section, field, LeftRuler, y);
            // A full-width divider between sections, always available without a prior click.
            // The resize is a single validated undo step on release, never live mutation of the model.
            var dividerY = y + section.Height + 1;
            var divider = new Border
            {
                Width = width, Height = SectionGap - 2,
                Background = new SolidColorBrush(Color.Parse(isActive ? "#B4D5EB" : "#DBE5EE")),
                BorderBrush = new SolidColorBrush(Color.Parse("#9EB4C4")),
                BorderThickness = new Thickness(0, 1, 0, 1),
                Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
                // The original right-anchored 11pt-tall divider clipped the text
                // (both vertically and when the report was wider than the viewport).
                // Keep a readable 28pt target with its label anchored to the visible
                // left page edge; truncate gracefully for unusually narrow pages.
                Child = new TextBlock
                {
                    Text = $"↕  Drag to resize {section.Name} section  ·  {U(section.Height)} {Measurements.Symbol(_unit)}",
                    FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#30516D")),
                    FontWeight = FontWeight.Medium,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    TextWrapping = TextWrapping.NoWrap,
                    Margin = new Thickness(8, 0, 8, 0)
                }
            };
            ToolTip.SetTip(divider, $"Resize {section.Name} section height by dragging this divider. One undo step on release.");
            Canvas.SetLeft(divider, LeftRuler); Canvas.SetTop(divider, dividerY);
            _surface.Children.Add(divider);
            var capturedSection = section.Name;
            var startingHeight = section.Height;
            divider.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(_surface).Properties.IsLeftButtonPressed) return;
                _document.SelectSection(capturedSection);
                _document.ClearSelection();
                _pageFirst = false;
                _sectionHeightDrag = new SectionHeightDrag(capturedSection,
                    e.GetPosition(_surface).Y, startingHeight, dividerY, divider);
                e.Pointer.Capture(divider);
                e.Handled = true;
            };
            divider.PointerMoved += (_, e) =>
            {
                if (_sectionHeightDrag is not { } drag || !ReferenceEquals(drag.Grip, divider)) return;
                var delta = e.GetPosition(_surface).Y - drag.StartY;
                Canvas.SetTop(divider, drag.GripTop + delta);
                var target = SnapPhysicalLength(drag.OriginalHeight + delta, 12);
                _status.Text = $"{capturedSection} height: {U(target)} {Measurements.Symbol(_unit)} (release to apply)";
                e.Handled = true;
            };
            divider.PointerReleased += (_, e) =>
            {
                if (_sectionHeightDrag is not { } drag || !ReferenceEquals(drag.Grip, divider)) return;
                var delta = e.GetPosition(_surface).Y - drag.StartY;
                _sectionHeightDrag = null;
                e.Pointer.Capture(null);
                // A click (without meaningful movement) only selects the section.
                // Do not quantize an existing non-grid-aligned height on a no-op click.
                if (Math.Abs(delta) < 1.0)
                {
                    SelectSectionOnCanvas(capturedSection);
                    RestoreCanvasFocus(capturedSection, null);
                    e.Handled = true;
                    return;
                }
                var requested = SnapPhysicalLength(drag.OriginalHeight + delta, 12);
                Edit(() => _document.ResizeSectionHeight(capturedSection, requested),
                    $"Section '{capturedSection}' height: {U(requested)} {Measurements.Symbol(_unit)}");
                // A rejected drag still has a transiently moved divider: repaint from the
                // unchanged validated model so no false geometry remains on screen.
                RefreshEverything();
                e.Handled = true;
            };
            divider.PointerCaptureLost += (_, _) =>
            {
                if (_sectionHeightDrag is { } drag && ReferenceEquals(drag.Grip, divider))
                {
                    _sectionHeightDrag = null;
                    RefreshEverything();
                }
            };
            y += section.Height + SectionGap;
            index++;
        }
        // The grip adjusts the physical page width (not zoom and not section height).
        // Existing margins, page height, and field locations remain unchanged. A shrink
        // that would crop an existing field is rejected by the same model validator as Page Setup.
        var edgeX = LeftRuler + width;
        AddLine(edgeX, TopRuler, edgeX, _surface.Height - 16,
            new SolidColorBrush(Color.Parse("#1875AB")), 1.5);
        var widthGrip = new Border
        {
            Width = 49, Height = 26,
            Background = new SolidColorBrush(Color.Parse("#146FA5")),
            BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Cursor = new Cursor(StandardCursorType.SizeWestEast),
            Child = new TextBlock { Text = "↔ WIDTH", FontSize = 9,
                FontWeight = FontWeight.Bold, Foreground = Brushes.White,
                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        ToolTip.SetTip(widthGrip, "Drag to change physical page width. Margins remain fixed. Invalid widths are rejected; Ctrl+Z restores the previous width.");
        var widthGripLeft = edgeX - 11;
        Canvas.SetLeft(widthGrip, widthGripLeft);
        Canvas.SetTop(widthGrip, TopRuler - 29);
        _surface.Children.Add(widthGrip);
        widthGrip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_surface).Properties.IsLeftButtonPressed) return;
            _pageFirst = true;
            _pageWidthDrag = new PageWidthDrag(e.GetPosition(_surface).X,
                _document.Definition.Page.Width, widthGripLeft, widthGrip);
            e.Pointer.Capture(widthGrip); e.Handled = true;
        };
        widthGrip.PointerMoved += (_, e) =>
        {
            if (_pageWidthDrag is not { } drag || !ReferenceEquals(drag.Grip, widthGrip)) return;
            var delta = e.GetPosition(_surface).X - drag.StartX;
            Canvas.SetLeft(widthGrip, drag.GripLeft + delta);
            var widthPoints = SnapPhysicalLength(drag.OriginalWidth + delta, 36);
            _status.Text = $"Page width: {U(widthPoints)} {Measurements.Symbol(_unit)} (release to apply; margins unchanged)";
            e.Handled = true;
        };
        widthGrip.PointerReleased += (_, e) =>
        {
            if (_pageWidthDrag is not { } drag || !ReferenceEquals(drag.Grip, widthGrip)) return;
            var delta = e.GetPosition(_surface).X - drag.StartX;
            _pageWidthDrag = null;
            e.Pointer.Capture(null);
            if (Math.Abs(delta) < 1.0)
            {
                ShowPageProperties();
                e.Handled = true;
                return;
            }
            var requested = SnapPhysicalLength(drag.OriginalWidth + delta, 36);
            Edit(() => _document.ResizePageWidth(requested),
                $"Page width: {U(requested)} {Measurements.Symbol(_unit)} (custom size; margins unchanged)");
            // Also reset the temporary blue grip if validation rejects a narrower page.
            RefreshEverything();
            e.Handled = true;
        };
        widthGrip.PointerCaptureLost += (_, _) =>
        {
            if (_pageWidthDrag is { } drag && ReferenceEquals(drag.Grip, widthGrip))
            {
                _pageWidthDrag = null;
                RefreshEverything();
            }
        };
    }
    private static Control DrawLineFieldVisual(LineField line)
    {
        var canvas = new Canvas();
        var b = line.Bounds;
        StrokeVisuals.AddLine(canvas, 0, 0, b.Width, b.Height,
            line.StrokeColor, line.StrokeWidth, line.Style);
        return canvas;
    }

    private static Control DrawRectangleFieldVisual(RectangleField rectangle)
    {
        var canvas = new Canvas();
        if (rectangle.BorderVisible)
        {
            var b = rectangle.Bounds;
            StrokeVisuals.AddRectangle(canvas, 0, 0, b.Width, b.Height,
                rectangle.BorderColor, rectangle.BorderWidth, rectangle.BorderStyle);
        }
        return canvas;
    }

    private static Control DrawTextFieldVisual(TextField text)
    {
        var grid = new Grid { ClipToBounds = text.LimitSize || text.WordWrap };
        var label = new TextBlock { Text = string.IsNullOrWhiteSpace(text.DefaultValue) ? $"[{text.Name}]" : text.DefaultValue,
            FontFamily = text.FontName is not null ? new FontFamily(text.FontName) : PreviewPageCanvas.Font(text.FontFamily),
            FontFeatures = text.FontName is null ? PreviewPageCanvas.StandardPdfTextFeatures : null,
            Foreground = new SolidColorBrush(Color.FromRgb(text.ForeColor.R, text.ForeColor.G, text.ForeColor.B)),
            FontSize = text.FontSize, FontWeight = text.Bold ? FontWeight.Bold : FontWeight.Normal,
            FontStyle = text.Italic ? FontStyle.Italic : FontStyle.Normal,
            TextDecorations = text.Underline ? TextDecorations.Underline : null,
            TextAlignment = text.Justification switch { TextJustification.Left => TextAlignment.Left,
                TextJustification.Center => TextAlignment.Center, _ => TextAlignment.Right },
            TextWrapping = text.WordWrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.None,
            Margin = new Thickness(text.BorderVisible ? text.BorderWidth : 0) };
        grid.Children.Add(label);
        if (text.BorderVisible && TextBorderGeometry.Stroke(text.BorderStyle) is { } stroke)
        {
            var b = text.Bounds;
            var outline = TextBorderGeometry.Outline(new FieldBounds(0, 0, b.Width, b.Height),
                text.BorderWidth, text.BorderStyle);
            var lines = new Canvas { IsHitTestVisible = false };
            StrokeVisuals.AddRectangle(lines, outline.X, outline.Y, outline.Width, outline.Height,
                text.BorderColor ?? text.ForeColor, text.BorderWidth, stroke);
            grid.Children.Add(lines);
        }
        return grid;
    }

    private void DrawField(SectionDefinition section, IReportField field, double originX, double originY)
    {
        var b = field.Bounds;
        var selected = section.Name.Equals(_document.SelectedSection, StringComparison.OrdinalIgnoreCase) && _document.SelectedFields.Contains(field.Name);
        var frame = new Border
        {
            Focusable = true, IsTabStop = true,
            Width = Math.Max(b.Width, 8), Height = Math.Max(b.Height, 8),
            BorderBrush = new SolidColorBrush(Color.Parse(selected ? "#0878CF" : "#8C9CA9")),
            BorderThickness = new Thickness(selected ? 2 : 1),
            Background = field switch
            {
                TextField { BackColor: { } fill } => new SolidColorBrush(Color.FromRgb(fill.R, fill.G, fill.B)),
                RectangleField { BackColor: { } fill } => new SolidColorBrush(Color.FromRgb(fill.R, fill.G, fill.B)),
                _ => Brushes.Transparent
            },
            Child = field switch
            {
                TextField t => DrawTextFieldVisual(t),
                LineField line => DrawLineFieldVisual(line),
                RectangleField rectangle => DrawRectangleFieldVisual(rectangle),
                PictureField pic => DrawPictureFieldPlaceholder(pic),
                ChartField chart => DrawChartFieldPlaceholder(chart),
                _ => new Border { BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Margin = new Thickness(3) }
            }
        };
        Canvas.SetLeft(frame, originX + b.X); Canvas.SetTop(frame, originY + b.Y);
        _surface.Children.Add(frame);
        _visibleFields[section.Name + "\u001f" + field.Name] = frame;
        AutomationProperties.SetName(frame,
            $"{field.Name}, {(selected ? "selected" : "not selected")}, field in {section.Name} section");
        ToolTip.SetTip(frame, $"{field.Name}: Tab to focus, Space or Enter to select, arrow keys to move when focused.");
        frame.GotFocus += (_, _) => { frame.BorderBrush = Brushes.DarkBlue; frame.BorderThickness = new Thickness(2); };
        frame.LostFocus += (_, _) =>
        {
            var currentlySelected = _document.SelectedSection.Equals(section.Name, StringComparison.OrdinalIgnoreCase) &&
                _document.SelectedFields.Contains(field.Name);
            frame.BorderBrush = new SolidColorBrush(Color.Parse(currentlySelected ? "#0878CF" : "#8C9CA9"));
            frame.BorderThickness = new Thickness(currentlySelected ? 2 : 1);
        };
        frame.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter) ||
                e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Control)) return;
            // Same model selection as a pointer click, but without initiating a drag.
            _pageFirst = false;
            _document.SelectField(section.Name, field.Name, e.KeyModifiers.HasFlag(KeyModifiers.Control));
            RefreshSelectionOnly();
            _propertyGrid.ScrollToTop();
            e.Handled = true;
        };
        frame.PointerPressed += (_, e) =>
        {
            frame.Focus();
            BeginGesture(e, section, field, frame, null);
        };
        frame.PointerMoved += (_, e) => MoveGesture(e);
        frame.PointerReleased += (_, e) => EndGesture(e);
        if (selected)
            AddFieldSelectionHandles(section.Name + "\u001f" + field.Name,
                section, field, frame, originX, originY);
    }

    private void AddFieldSelectionHandles(string key, SectionDefinition section, IReportField field,
        Border frame, double originX, double originY)
    {
        var b = field.Bounds;
        var grips = new List<Border>();
        var handles = field is LineField
            ? new[] { ResizeHandle.Left, ResizeHandle.Right }
            : Enum.GetValues<ResizeHandle>();
        foreach (var handle in handles)
        {
            var (fx, fy) = HandlePosition(handle);
            var grip = new Border
            {
                Width = 9, Height = 9, Background = new SolidColorBrush(Color.Parse("#0878CF")),
                BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
                Cursor = new Cursor(StandardCursorType.BottomRightCorner)
            };
            Canvas.SetLeft(grip, originX + b.X + fx * Math.Max(b.Width, 8) - 4.5);
            Canvas.SetTop(grip, originY + b.Y + fy * Math.Max(b.Height, 8) - 4.5);
            _surface.Children.Add(grip);
            grip.PointerPressed += (_, e) => BeginGesture(e, section, field, frame, handle);
            grip.PointerMoved += (_, e) => MoveGesture(e);
            grip.PointerReleased += (_, e) => EndGesture(e);
            grips.Add(grip);
        }
        _visibleFieldHandles[key] = grips;
    }

    private void ReleaseDesignerPictureBitmaps()
    {
        foreach (var bitmap in _designerPictureCache.Values) bitmap.Dispose();
        _designerPictureCache.Clear();
    }

    private Control DrawPictureFieldPlaceholder(PictureField field)
    {
        var data = _galleryCase is null ? null : SampleCatalog.GetSampleImage(field.AssetKey);
        if (data is not null)
        {
            var key = field.AssetKey ?? "";
            if (!_designerPictureCache.TryGetValue(key, out var bitmap))
            {
                using var imageStream = new MemoryStream(data.Content.ToArray());
                bitmap = new Bitmap(imageStream);
                _designerPictureCache.Add(key, bitmap);
            }
            return new Image { Source = bitmap, Stretch = field.Fit == PictureFit.Stretch ? Stretch.Fill : Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        }
        return new Border { BorderBrush = Brushes.SlateGray, BorderThickness = new Thickness(1),
            Margin = new Thickness(4), Child = new TextBlock { Text = "▣  PICTURE\n" + (field.AssetKey ?? "Runtime image") +
                (field.AutoSizeImage ? "\nAuto Size at runtime" : ""),
            TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11, Foreground = Brushes.SlateGray } };
    }

    private Control DrawChartFieldPlaceholder(ChartField field)
    {
        // Designer-only data demonstrates the selected quadrant without mutating a report definition.
        // Signed charts require explicit runtime opt-in; the installed sample dashboard is unchanged.
        var data = field.Quadrant switch
        {
            ChartQuadrant.Third => new ChartData([new("Loss", -30, 3), new("Gain", 50, 7)], allowSigned: true),
            ChartQuadrant.Second when field.Kind == ChartKind.Scatter =>
                new ChartData([new("A", 30, -5), new("B", 50, -2)], allowSigned: true),
            ChartQuadrant.Fourth when field.Kind == ChartKind.Scatter =>
                new ChartData([new("A", -30, -5), new("B", 50, -2)], allowSigned: true),
            _ => SampleCatalog.GetSampleChart()
        };
        // Show the actual three named data series for the editable multi-series
        // gallery sample. Other reports preserve the existing placeholder policy.
        IReadOnlyList<ChartPrimitive> primitives = _galleryCase?.Id == "chart-multi-series" &&
            field.Quadrant is null
            ? ChartLayout.Plan(field, SampleCatalog.GetSampleChartSeries())
            : ChartLayout.Plan(field, data);
        var canvas = new Canvas { Width = field.Bounds.Width, Height = field.Bounds.Height };
        foreach (var primitive in primitives)
        {
            switch (primitive)
            {
                case ChartBar bar:
                    var rect = new Border { Width = bar.Width, Height = bar.Height,
                        Background = new SolidColorBrush(Color.FromRgb(bar.Color.R, bar.Color.G, bar.Color.B)) };
                    Canvas.SetLeft(rect, bar.X - field.Bounds.X); Canvas.SetTop(rect, bar.Y - field.Bounds.Y);
                    canvas.Children.Add(rect); break;
                case ChartSector sector:
                    canvas.Children.Add(new global::Avalonia.Controls.Shapes.Polygon
                    {
                        Points = new Points(sector.Vertices.Select(v =>
                            new Point(v.X - field.Bounds.X, v.Y - field.Bounds.Y))),
                        Fill = new SolidColorBrush(Color.FromRgb(sector.Color.R, sector.Color.G, sector.Color.B))
                    }); break;
                case ChartStroke stroke:
                    var line = new global::Avalonia.Controls.Shapes.Line {
                        StartPoint = new Point(stroke.X1 - field.Bounds.X, stroke.Y1 - field.Bounds.Y),
                        EndPoint = new Point(stroke.X2 - field.Bounds.X, stroke.Y2 - field.Bounds.Y),
                        Stroke = new SolidColorBrush(Color.FromRgb(stroke.Color.R, stroke.Color.G, stroke.Color.B)),
                        StrokeThickness = 1
                    };
                    canvas.Children.Add(line); break;
                case ChartCaption caption:
                    var label = new TextBlock { Text = caption.Text, FontSize = caption.Size,
                        FontFamily = PreviewPageCanvas.Font(StandardFontFamily.Helvetica),
                        FontFeatures = PreviewPageCanvas.StandardPdfTextFeatures,
                        Foreground = Brushes.Black };
                    if (caption.RotationDegrees != 0)
                    {
                        label.RenderTransform = new RotateTransform(caption.RotationDegrees);
                        // The chart caption anchor is a baseline, not a TextBlock top edge.
                        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        label.RenderTransformOrigin = new RelativePoint(0, label.TextLayout.Baseline, RelativeUnit.Absolute);
                    }
                    Canvas.SetLeft(label, caption.X - field.Bounds.X);
                    // ChartCaption uses a physical baseline, like DrawText in the report engine.
                    // Using FontSize as an ascent estimate displaced labels across fonts/styles.
                    label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Canvas.SetTop(label, caption.BaselineY - field.Bounds.Y - label.TextLayout.Baseline);
                    canvas.Children.Add(label); break;
            }
        }
        return canvas;
    }

    private static (double X, double Y) HandlePosition(ResizeHandle handle) => handle switch
    {
        ResizeHandle.TopLeft => (0, 0), ResizeHandle.Top => (.5, 0),
        ResizeHandle.TopRight => (1, 0), ResizeHandle.Right => (1, .5),
        ResizeHandle.BottomRight => (1, 1), ResizeHandle.Bottom => (.5, 1),
        ResizeHandle.BottomLeft => (0, 1), _ => (0, .5)
    };

    private void BeginGesture(PointerPressedEventArgs e, SectionDefinition section, IReportField field,
        Border frame, ResizeHandle? handle)
    {
        if (!e.GetCurrentPoint(_surface).Properties.IsLeftButtonPressed) return;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && handle is null)
        {
            _document.SelectField(section.Name, field.Name, true);
            RefreshSelectionOnly();
            RestoreCanvasFocus(section.Name, field.Name);
            e.Handled = true;
            return;
        }
        // Dragging a selected field moves the ENTIRE selection. Clicking an unselected field starts a new one.
        if (!section.Name.Equals(_document.SelectedSection, StringComparison.OrdinalIgnoreCase) ||
            !_document.SelectedFields.Contains(field.Name))
            _document.SelectField(section.Name, field.Name);
        var selected = _document.SelectedFields.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var visuals = new Dictionary<string, (Border Frame, double Left, double Top)>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in selected)
        {
            if (!_visibleFields.TryGetValue(section.Name + "\u001f" + name, out var visual)) continue;
            visuals.Add(name, (visual, Canvas.GetLeft(visual), Canvas.GetTop(visual)));
        }
        _gesture = new Gesture(field.Name, section.Name, e.GetPosition(_surface), handle, field.Bounds, visuals);
        e.Pointer.Capture(e.Source as global::Avalonia.Input.IInputElement ?? frame);
        FillProperties(); UpdateCommandStates();
        e.Handled = true;
    }

    private void MoveGesture(PointerEventArgs e)
    {
        if (_gesture is not { } gesture) return;
        var delta = e.GetPosition(_surface) - gesture.Start;
        if (gesture.Handle is { } handle)
        {
            var left = handle is ResizeHandle.Left or ResizeHandle.TopLeft or ResizeHandle.BottomLeft;
            var right = handle is ResizeHandle.Right or ResizeHandle.TopRight or ResizeHandle.BottomRight;
            var top = handle is ResizeHandle.Top or ResizeHandle.TopLeft or ResizeHandle.TopRight;
            var bottom = handle is ResizeHandle.Bottom or ResizeHandle.BottomLeft or ResizeHandle.BottomRight;
            if (gesture.Visuals.TryGetValue(gesture.Field, out var v))
            {
                var b = gesture.Original;
                var dx = left ? Math.Clamp(delta.X, -b.X, b.Width - 6) : 0;
                var dy = top ? Math.Clamp(delta.Y, -b.Y, b.Height - 6) : 0;
                var width = left ? b.Width - dx : right ? Math.Max(6, b.Width + delta.X) : b.Width;
                var height = top ? b.Height - dy : bottom ? Math.Max(6, b.Height + delta.Y) : b.Height;
                v.Frame.Width = Math.Max(6, width);
                v.Frame.Height = Math.Max(8, height);
                Canvas.SetLeft(v.Frame, v.Left + dx);
                Canvas.SetTop(v.Frame, v.Top + dy);
            }
        }
        else
        {
            foreach (var v in gesture.Visuals.Values)
            {
                Canvas.SetLeft(v.Frame, v.Left + delta.X);
                Canvas.SetTop(v.Frame, v.Top + delta.Y);
            }
        }
        e.Handled = true;
    }

    private void EndGesture(PointerReleasedEventArgs e)
    {
        if (_gesture is not { } gesture) return;
        _gesture = null;
        e.Pointer.Capture(null);
        var delta = e.GetPosition(_surface) - gesture.Start;
        if (Math.Abs(delta.X) < .2 && Math.Abs(delta.Y) < .2)
        {
            RefreshSelectionOnly();
            RestoreCanvasFocus(gesture.Section, gesture.Field);
            e.Handled = true;
            return;
        }
        var snap = _snapToggle.IsChecked == true;
        if (gesture.Handle is { } handle)
            Edit(() => _document.ResizeFromHandle(gesture.Field, handle, delta.X, delta.Y, snap, _snapStepPoints), $"Field resized ({handle})");
        else
            Edit(() => _document.MoveSelected(delta.X, delta.Y, snap, _snapStepPoints), "Selected fields moved together");
        RestoreCanvasFocus(gesture.Section, gesture.Field);
        e.Handled = true;
    }
    private double SectionOriginY(string section)
    {
        var top = TopRuler;
        foreach (var s in _document.Definition.Sections)
        {
            top += SectionTitleHeight;
            if (s.Name.Equals(section, StringComparison.OrdinalIgnoreCase)) return top;
            top += s.Height + SectionGap;
        }
        throw new KeyNotFoundException(section);
    }
    private string RulerLabel(double points)
    {
        var value = Measurements.FromPoints(points, _unit);
        return value.ToString(value % 1 == 0 ? "0" : "0.#", CultureInfo.InvariantCulture);
    }
    private void AddLine(double x1, double y1, double x2, double y2, IBrush brush, double thickness)
        => _surface.Children.Add(new global::Avalonia.Controls.Shapes.Line
        { StartPoint = new Point(x1, y1), EndPoint = new Point(x2, y2), Stroke = brush, StrokeThickness = thickness });
    private void AddLabel(string text, double x, double y, double size, IBrush brush)
    {
        var t = new TextBlock { Text = text, FontSize = size, Foreground = brush };
        Canvas.SetLeft(t, x); Canvas.SetTop(t, y); _surface.Children.Add(t);
    }

    private ComposedReport ComposeSample()
    {
        // This is a design-time SAMPLE, not a claim that a report definition schedules its own sections.
        // Real reporting applications call PrintSection explicitly with application-supplied values.
        var installedFonts = _document.Definition.Sections.SelectMany(s => s.Fields)
            .OfType<TextField>().Any(t => t.FontName is not null);
        // A gallery sample retains its exact application-directed PrintSection order
        // even when its editable definition uses an installed font.
        using var installedMetrics = installedFonts ? new SkiaMixedTextMetrics() : null;
        if (_galleryCase is not null) return _galleryCase.Run(_document.Definition, installedMetrics);
        var execution = new ReportExecution(_document.Definition,
            FieldHandlerRegistry.BuiltIn(installedMetrics));
        foreach (var section in _document.Definition.Sections)
        {
            foreach (var f in section.Fields.OfType<TextField>()) execution.SetValue(section.Name, f.Name, f.DefaultValue);
            execution.PrintSection(section.Name);
        }
        return execution.Finish();
    }
    private void ShowPreview()
    {
        _tabs.SelectedIndex = 1;
        RenderPreview();
    }
    private void RenderPreview()
    {
        try
        {
            var report = ComposeSample();
            foreach (var old in _previewPages) PreviewPageCanvas.DisposePage(old.Page);
            _preview.Children.Clear(); _previewPages.Clear();
            _preview.Children.Add(Muted(_galleryCase is null
                ? "Design-time layout preview: prints each section once. Actual execution order and data belong to the calling application."
                : $"Sample execution: {_galleryCase.Description}. This is application-directed, not definition-driven."));
            _previewLabel.Text = $"{report.Pages.Count} composed page(s)";
            _preview.Children.Add(_previewLabel);
            foreach (var page in report.Pages)
            {
                var pageFrame = PreviewPageCanvas.CreatePage(page);
                var pageHost = new Canvas();
                pageHost.Children.Add(pageFrame);
                _previewPages.Add((pageHost, pageFrame, page.Width, page.Height));
                _preview.Children.Add(pageHost);
            }
            ApplyPreviewZoom();
            // Recalculate after the Preview tab receives its first measured viewport.
            global::Avalonia.Threading.Dispatcher.UIThread.Post(ApplyPreviewZoom,
                global::Avalonia.Threading.DispatcherPriority.Background);
            _status.Text = $"Preview composed: {report.Pages.Count} page(s), {report.Pages.Sum(p => p.Operations.Count)} drawing operations.";
        }
        catch (Exception ex)
        {
            foreach (var old in _previewPages) PreviewPageCanvas.DisposePage(old.Page);
            _previewPages.Clear();
            _preview.Children.Clear();
            _preview.Children.Add(new TextBlock { Text = "Preview unavailable: " + ex.Message, TextWrapping = TextWrapping.Wrap });
            _status.Text = $"Preview FAILED: {ex.GetType().Name}: {ex.Message}";
        }
    }

    private void ApplyPreviewZoom()
    {
        foreach (var (host, frame, width, height) in _previewPages)
        {
            var available = Math.Max(_tabs.Bounds.Width,
                Math.Max(_previewScroll.Bounds.Width, _designScroll.Bounds.Width));
            var scale = _fitWidth && available > 0
                ? Math.Clamp((available - 68) / width, .5, 2.5)
                : _zoom;
            frame.RenderTransformOrigin = new RelativePoint(0, 0, RelativeUnit.Relative);
            frame.RenderTransform = new ScaleTransform(scale, scale);
            host.Width = width * scale;
            host.Height = height * scale;
        }
    }

    private enum UnsavedAction { Cancel = 0, Discard = 1, Save = 2 }

    private async Task<UnsavedAction> AskUnsavedActionAsync()
    {
        var dialog = new Window
        {
            Title = "Unsaved report changes",
            Width = 470, MinWidth = 360, MinHeight = 190,
            SizeToContent = SizeToContent.Height, CanResize = true,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var layout = new StackPanel { Spacing = 18, Margin = new Thickness(22) };
        layout.Children.Add(new TextBlock { Text = "This report has changes that have not been saved.",
            FontSize = 15, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
        layout.Children.Add(new TextBlock { Text = "Save your changes before continuing, discard them, or cancel.",
            TextWrapping = TextWrapping.Wrap });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Right };
        Button? cancel = null;
        foreach (var (label, outcome) in new[] {
            ("Cancel", UnsavedAction.Cancel), ("Discard", UnsavedAction.Discard), ("Save…", UnsavedAction.Save) })
        {
            var button = new Button { Content = label, MinWidth = 95,
                IsCancel = outcome == UnsavedAction.Cancel,
                IsDefault = outcome == UnsavedAction.Cancel };
            AutomationProperties.SetName(button, outcome switch
            {
                UnsavedAction.Cancel => "Cancel and keep editing the report",
                UnsavedAction.Discard => "Discard unsaved report changes",
                _ => "Save report changes before continuing"
            });
            button.Click += (_, _) => dialog.Close(outcome);
            if (outcome == UnsavedAction.Cancel) cancel = button;
            actions.Children.Add(button);
        }
        layout.Children.Add(actions);
        dialog.Content = new ScrollViewer { Content = layout };
        dialog.Opened += (_, _) => cancel?.Focus();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            dialog.Close(UnsavedAction.Cancel);
            e.Handled = true;
        };
        // Closing by the title bar also returns the zero-valued Cancel action.
        return await dialog.ShowDialog<UnsavedAction>(this);
    }

    private async Task<bool> ConfirmContinueAsync()
    {
        if (!_document.IsModified) return true;
        return await AskUnsavedActionAsync() switch
        {
            UnsavedAction.Discard => true,
            UnsavedAction.Save => await SaveDefinitionAsync() && !_document.IsModified,
            _ => false
        };
    }

    private async Task ConfirmCloseAsync()
    {
        if (!await ConfirmContinueAsync()) return;
        _closingApproved = true; Close();
    }

    /// <summary>Execute a sample's C# PrintSection sequence and open paginated print preview.</summary>
    public async Task OpenSamplePrintPreviewAsync(string? sampleId = null)
    {
        try
        {
            var selected = sampleId is null
                ? GallerySamples.ElementAtOrDefault(Math.Max(0, _galleryPicker.SelectedIndex))
                : GallerySamples.FirstOrDefault(s => s.Id.Equals(sampleId, StringComparison.OrdinalIgnoreCase));
            if (selected is null) throw new ArgumentException("Sample not found: " + sampleId);
            var definition = _galleryCase?.Id == selected.Id ? _document.Definition : selected.Definition;
            // Use the real application-authored execution sequence, never print sections by convention.
            using var installedMetrics = definition.Sections.SelectMany(s => s.Fields)
                .OfType<TextField>().Any(t => t.FontName is not null) ? new SkiaMixedTextMetrics() : null;
            var pageStore = new HybridPageStore();
            HybridPageStore? pendingOwnership = pageStore;
            try
            {
                var pageCount = await Task.Run(() => selected.RunTo(pageStore,
                    definition, installedMetrics));
                _status.Text = $"Executed sample '{selected.Title}': {pageCount} page(s).";
                // Preview is a normal owned window, not a modal dialog. The Preview
                // owns indexed page storage until it closes (or its active print ends).
                new ReportPreviewWindow(pageStore.AsComposedReport(), selected.Title,
                    ownedPageStore: pageStore, usesInstalledFonts: pageStore.UsesInstalledFonts).Show(this);
                pendingOwnership = null;
            }
            finally { pendingOwnership?.Dispose(); }
        }
        catch (Exception ex) { _status.Text = $"Sample print preview failed: {ex.Message}"; }
    }

    private static ReportDefinition SampleDefinition() => new("Visual Reports / Customer Summary", new PageSettings(),
    [
        new SectionDefinition("Header", 138, [
            new TextField("ReportTitle", new FieldBounds(110, 12, 300, 36), 22, "Customer List", Bold: true, Underline: true, Justification: TextJustification.Center),
            new TextField("ReportDate", new FieldBounds(430, 12, 80, 24), 10, "Date"),
            new TextField("CustomerId", new FieldBounds(5, 96, 93, 22), 11, "Customer ID"),
            new TextField("CompanyName", new FieldBounds(100, 96, 120, 22), 11, "Company Name", Bold: true),
            new TextField("Address", new FieldBounds(224, 96, 105, 22), 11, "Address"),
            new TextField("City", new FieldBounds(334, 96, 65, 22), 11, "City"),
            new TextField("Country", new FieldBounds(402, 96, 70, 22), 11, "Country"),
            new TextField("Phone", new FieldBounds(474, 96, 41, 22), 9, "Phone")]),
        new SectionDefinition("Detail", 60, [
            new TextField("Id", new FieldBounds(5, 8, 93, 20), 10, "[ID]"),
            new TextField("Company", new FieldBounds(100, 8, 120, 20), 10, "[Company]"),
            new TextField("Street", new FieldBounds(224, 8, 105, 20), 10, "[Address]"),
            new TextField("Town", new FieldBounds(334, 8, 65, 20), 10, "[City]"),
            new TextField("Nation", new FieldBounds(402, 8, 70, 20), 10, "[Country]"),
            new TextField("Telephone", new FieldBounds(474, 8, 41, 20), 9, "[Phone]")]),
        new SectionDefinition("Footer", 45, [
            new LineField("FooterRule", new FieldBounds(5, 4, 505, 0)),
            new TextField("PageLabel", new FieldBounds(275, 14, 170, 19), 10, "Page / application controlled", Italic: true)])
    ]);
}
