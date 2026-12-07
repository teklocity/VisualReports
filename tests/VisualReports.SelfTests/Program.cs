using System.Text;
using VisualReports.Core;
using VisualReports.Charts;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;

// Dependency-free executable regression suite; use `dotnet run --project tests/VisualReports.SelfTests`.
var cases = new (string Name, Action Test)[]
{
    ("Historical degree-based x-axis tick rotation retains rendering and PDF matrix", HistoricalXAxisRotation),
    ("Streaming execution emits thousands of pages without engine retention", StreamingExecutionNoRetention),
    ("Hybrid page store spills, indexes and evicts under memory budget", HybridStoreLargeReport),
    ("Hybrid store spills by page count even when pages are tiny", HybridStorePageCountThreshold),
    ("Disk-backed page codec preserves all drawing operations and PDF export", DiskPageRoundTripAndPdf),
    ("Streaming sink errors abort execution without continuing composition", StreamingSinkFailure),
    ("Temporary storage quota fails closed and removes spool data", HybridStoreQuota),
    ("Disk-backed PDF export streams thousands of pages to a non-seekable destination", DiskBackedLargePdf),
    ("Executable report samples preserve composed output through streaming storage", SampleStreamingParity),
    ("Developer-defined section order and repetition", SectionOrder),
    ("Clear section restores defaults", ClearDefaults),
    ("Concurrent executions isolate values", ExecutionIsolation),
    ("Implicit page-break plus header/footer callbacks", PageCallbacks),
    ("Explicit page break", ExplicitPage),
    ("KeepTogether moves a section", KeepTogether),
    ("Expandable text continues to another page", Expandable),
    ("Custom DI-registered field without engine changes", Plugin),
    ("Unregistered field fails closed", UnknownField),
    ("Report definition validation", Validation),
    ("Output contains direct multi-page PDF objects and xref", Pdf),
    ("PDF escaping and no EMF intermediates", PdfEscaping),
    ("Finished reports reject further mutations", FinishEnforcement),
    ("Non-expandable overflow fails", OverflowsFail),
    ("Footer cannot transition pages", FooterGuard),
    ("Page number callback agrees with output", PageNumber),
    ("Versioned JSON round-trip preserves field and section semantics", JsonRoundTrip),
    ("JSON rejects unknown schema versions and unrecognized members", JsonRejectsUnknown),
    ("Original v1 invoice fixture opens and remains serializable", VersionOneGoldenInvoice),
    ("Unknown custom fields cannot be silently serialized", JsonRejectsPlugin),
    ("All four standard Helvetica faces emitted to PDF", StyledPdf),
    ("Text alignment uses measured glyph widths", StyledAlignment),
    ("Underline uses measured drawing coordinates", StyledUnderline),
    ("Bold advance widths affect wrapping", StyledWrap),
    ("Word-wrap preserves explicit leading and repeated spaces", PreserveTextWhitespace),
    ("Original Limit Size preserves non-wrapped overflow and measured truncation", TextLimitSize),
    ("Original text border seven-style enumeration, inset and color compose correctly", OriginalTextBorder),
    ("Text Limit Size and border attributes survive version-1 JSON and old defaults", OriginalTextBorderJson),
    ("Text border PDF patterns and fragment geometry render without EMF", OriginalTextBorderPdf),
    ("Old v1 JSON definitions default to plain left text", OldJsonDefaults),
    ("Invalid justification rejected at definition boundary", InvalidJustification),
    ("Underlined expandable text preserves strokes across pages", StyledExpandable),
    ("Measurement units round-trip without changing physical geometry", MeasureUnits),
    ("Picture field JSON round-trip preserves fit and asset identifier", PictureDefinition),
    ("Picture execution composes page-independent image operations", PictureCompose),
    ("Unsupported picture data fails without file or network reads", PictureGuard),
    ("Image fitting preserves aspect and detects image headers", PictureAspect),
    ("Legacy Picture AutoSize retains native geometry and strict JSON defaults", PictureAutoSizeGeometryAndJson),
    ("Auto-sized pictures expand section height without overlapping subsequent sections", PictureAutoSizeSectionFlow),
    ("Auto-sized pictures retain original placement across page fragments", PictureAutoSizePageFragments),
    ("Auto-sized image validation and fixed-section overflow fail closed", PictureAutoSizeGuard),
    ("All runnable sample gallery cases validate and produce PDF", GalleryRuns),
    ("Chart showcases cover nine single and six multi-series kinds in both application galleries", ChartShowcaseGallery),
    ("Northwind JSON tables retain relationship integrity and price math", NorthwindDataValidation),
    ("Northwind dashboard invoice accepts runtime order selection", NorthwindInvoiceParameters),
    ("Northwind sales overview composes charts and reconciled totals on one page", NorthwindOverview),
    ("Northwind table reports draw explicit column separator rules", NorthwindColumnRules),
    ("Gallery images are native PDF image objects, not EMF", GalleryPicturePdf),
    ("Synthetic Northwind illustrations match release asset manifest", NorthwindPortraitIntegrity),
    ("Chart definition JSON round-trip preserves style without runtime data", ChartJson),
    ("Original Visual Charts captions and grids survive JSON and compose vector output", LegacyChartPresentation),
    ("Explicit chart value-axis limits and tick intervals apply to single and named multi-series", LegacyChartAxisLimits),
    ("Original 0/1 chart alignment reuses Bar/Column vector layouts and preserves old defaults", HistoricalChartAlignment),
    ("Signed quadrants preserve old defaults and position axes at zero", HistoricalSignedQuadrants),
    ("Signed quadrants reject invalid axes, kinds and mismatched signs", SignedQuadrantGuards),
    ("Explicit chart limits guard invalid ranges and preserve strict JSON compatibility", LegacyChartAxisLimitsGuards),
    ("Original chart groups retain custom color, display caption and caller-owned data isolation", LegacyChartGroupPresentation),
    ("Historical named chart group authoring supports Add Remove Count and immutable snapshots", HistoricalChartGroupAuthoring),
    ("Expanded chart collections reject cramped geometry rather than dropping data", ExpandedChartCollections),
    ("Original Visual Charts optional captions fail closed on invalid or unsupported input", LegacyChartPresentationGuards),
    ("Original Visual Charts shaded 3-D option renders Bar, Line, Pie without COM", LegacyChartDepthAppearance),
    ("Chart values validate and isolate caller-owned series", ChartGuards),
    ("Bar charts compose portable filled vector operations", ChartBars),
    ("Pie charts compose portable filled sectors and labels", ChartPies),
    ("Vector PDF charts render filled paths without image XObjects", ChartPdf),
    ("Chart field without runtime data cannot invent values", ChartUnassigned),
    ("Chart data type mismatch and invalid field bounds fail", ChartInvalid),
    ("Selected standard font family survives definition JSON round-trip", FontFamilyJson),
    ("Times and Courier have distinct exact PDF advance widths", FontFamilyMetrics),
    ("Times and Courier are emitted as native PDF text faces", FontFamilyPdf),
    ("Invalid font enum and unexpected family on line fail closed", FontFamilyValidation),
    ("Installed family name survives JSON and validates without an OS binding", InstalledFontJson),
    ("Installed font fails closed without metrics or a font-aware PDF backend", InstalledFontBackendGuard),
    ("RGB hex parse requires exact six digits and round-trips", ForegroundHex),
    ("Text foreground color survives definition JSON and old defaults", ForegroundJson),
    ("Runtime foreground and underline compose same RGB and direct PDF color", ForegroundPdf),
    ("Non-text definitions reject text-only foreground metadata", ForegroundNonText),
    ("Text and rectangle BackColor plus line stroke survive versioned JSON", FieldColorsJson),
    ("Transparent legacy defaults and type-specific color metadata validation", FieldColorsDefaults),
    ("Field fills precede glyphs and outlines in direct PDF rendering", FieldColorsPdf),
    ("Page fragment clipping preserves filled text across multiple pages", BackgroundPageBreak),
    ("Wrapped text background expands to actual text height", BackgroundTextExpansion),
    ("Section-level vector rectangle and line boundaries clip without invented edges", VectorBoundaryClipping),
    ("All nine chart types compose native PDF vector operations", ExpandedChartTypes),
    ("Scatter requires actual finite caller-owned X coordinates", ScatterGuard),
    ("Atomic file replacement preserves old bytes on failure and truncates new output", AtomicFileWrites),
    ("Local report save rejects external edits and removals without data loss", ExternalReportEditConflict),
    ("Canceled atomic writes preserve destination and remove temporary files", AtomicCancellation),
    ("Cooperative PDF cancellation rolls back local export after starting serialization", PdfWorkerCancellation),
    ("Invalid atomic destination fails without damaging nearby report data", AtomicInvalidDestination),
    ("Multi-series legend toggle preserves axes and restores plot area", SeriesLegendToggle),
    ("Multi-series charts render grouped bars/columns and separate trend lines", MultipleSeriesVectors),
    ("Multi-series chart input is deep snapshotted and validates alignment", MultipleSeriesGuards),
    ("Multi-series report charts remain vector PDF without embedded data in JSON", MultipleSeriesPdf),
    ("Expandable pictures clip across pages without stretching image or losing content", PicturePageBreak),
    ("Repeated pictures share one encoded PDF image across all pages", RepeatedPicturePdfReuse),
    ("PDF visual geometry and baseline preserve output-neutral draw coordinates", PdfGeometryGolden),
    ("All twelve Standard-14 faces preserve exact measured ASCII advances", StandardFourteenFaceMatrix),
    ("Standard-14 width APIs consistently reject nonfinite and nonpositive sizes", StandardFourteenInvalidSize),
    ("PDF streaming supports non-seekable output and preserves identical bytes", PdfStreamingNonSeekable),
    ("Atomic PDF export commits only completed data and preserves old file on failure", AtomicPdfExport),
    ("PDF full-report preflight rejects a late invalid page without writing output", PdfPreflightLateFailure),
    ("PDF large-report non-seekable streaming preserves pages and cross references", PdfLargeReport),
    ("Atomic local export rolls back after complete PDF write and later callback failure", AtomicPdfPostWriteFailure),
    ("Line and rectangle stroke styles round-trip and preserve legacy defaults", StrokeDefinitionRoundTrip),
    ("Dotted, dashed, double and split strokes appear in direct PDF vectors", StrokePatternPdf),
    ("Borderless rectangles retain fill and page fragments retain styled outlines", StrokeBorderlessPageBreak),
    ("Invalid stroke weights, styles, and foreign fields are rejected", StrokeValidation),
};
var fails = 0;
foreach (var (name, test) in cases)
{
    try { test(); Console.WriteLine($"PASS {name}"); }
    catch (Exception e) { fails++; Console.Error.WriteLine($"FAIL {name}: {e}"); }
}
Console.WriteLine($"RESULT {cases.Length - fails}/{cases.Length} PASS");
if (fails == 0 && Environment.GetEnvironmentVariable("VR_PDF_RESOURCE_DIAGNOSTIC") == "1")
    PdfResourceDiagnostic();
return fails == 0 ? 0 : 1;

static void StreamingExecutionNoRetention()
{
    var definition = Definition();
    var sink = new CountingPageSink();
    var run = new ReportExecution(definition, FieldHandlerRegistry.BuiltIn(), sink);
    const int pages = 1500;
    for (var i = 0; i < pages; i++)
    {
        run.SetValue("Detail", "Name", $"Item {i:0000}");
        run.PrintSection("Detail");
        if (i < pages - 1) run.PrintNewPage();
    }
    Check(run.PageNumber == pages, "Page number must remain correct with zero stored pages.");
    Check(run.CompleteStreaming() == pages && sink.Count == pages, "Stream did not deliver each page exactly once.");
    Check(sink.LastText == "Item 1499", "Page content was not delivered in developer-directed order.");
    Throws<InvalidOperationException>(() => run.PrintSection("Detail"));
    Throws<InvalidOperationException>(() => run.Finish());
}

static void HybridStoreLargeReport()
{
    var store = new HybridPageStore(2048);
    string? file;
    try
    {
        const int pages = 4000;
        for (var i = 0; i < pages; i++)
            store.WritePage(new ComposedPage(300, 120,
                [new DrawText($"Page {i:0000}", 20, 36, 12)]));
        Check(store.IsDiskBacked && store.PageCount == pages, "Spill threshold or index count failed.");
        file = store.TemporaryFilePath;
        Check(file is not null && File.Exists(file), "Temporary backing store was not created.");
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(file!);
            Check((mode & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite |
                UnixFileMode.OtherRead | UnixFileMode.OtherWrite)) == 0,
                "Temporary report cache is readable by other Unix users.");
        }
        Check(store.RetainedPageBytes <= 2048 && store.CachedPageCount < pages,
            "Disk-backed cache retained an unbounded page set.");
        foreach (var i in new[] { 3999, 0, 1729, 1, 3998, 2400 })
        {
            var page = store.GetPage(i);
            Check(page.Operations.OfType<DrawText>().Single().Text == $"Page {i:0000}",
                "Random access returned a different page.");
            Check(store.RetainedPageBytes <= 2048, "LRU violated the memory budget.");
        }
        var lazy = store.AsComposedReport();
        Check(lazy.Pages.Count == pages && lazy.Pages[3999].Operations.OfType<DrawText>().Single().Text == "Page 3999",
            "Existing ComposedReport consumers cannot read a lazy page list.");
    }
    finally
    {
        file = store.TemporaryFilePath;
        store.Dispose();
        Check(file is null || !File.Exists(file), "Temporary page file leaked after Dispose.");
    }
    Throws<ObjectDisposedException>(() => store.GetPage(0));
}

static void DiskPageRoundTripAndPdf()
{
    var picture = SampleCatalog.GetSampleImage("demo-badge")
        ?? throw new InvalidOperationException("Missing built-in image fixture.");
    var input = new ComposedPage(612, 792, [
        new DrawText("Stored page", 20, 40, 11, Bold: true, RotationDegrees: 25),
        new DrawLine(10, 70, 300, 70, new RgbColor(5, 10, 15), 2, StrokeStyle.Dashed),
        new DrawRectangle(15, 75, 120, 35, new RgbColor(2, 3, 4), 1.5, StrokeStyle.Dotted),
        new DrawFilledRectangle(20, 125, 40, 20, new RgbColor(20, 40, 60)),
        new DrawFilledPolygon([new VectorPoint(100, 150), new VectorPoint(120, 170),
            new VectorPoint(95, 175)], new RgbColor(80, 120, 140)),
        new DrawPicture(picture, 100, 190, 80, 80, ClipY: 205, ClipHeight: 55)
    ]);
    using var store = new HybridPageStore(1);
    store.WritePage(input);
    Check(store.IsDiskBacked, "Small forced-budget test did not go to disk.");
    var page = store.GetPage(0);
    Check(page.Operations.Count == input.Operations.Count && page.Width == input.Width,
        "Decoded page lost draw operations or geometry.");
    Check(page.Operations.OfType<DrawText>().Single().RotationDegrees == 25,
        "Rotated text was not preserved by disk codec.");
    Check(page.Operations.OfType<DrawPicture>().Single().Data.Content.Span.SequenceEqual(picture.Content.Span),
        "Binary image bytes were not retained correctly.");
    var baseline = PdfWriter.ToBytes(new ComposedReport([input]));
    var replayed = PdfWriter.ToBytes(store.AsComposedReport());
    Check(baseline.SequenceEqual(replayed), "Disk-backed PDF bytes differ from in-memory PDF output.");
}

static void StreamingSinkFailure()
{
    var sink = new CountingPageSink(failAfter: 1);
    var run = new ReportExecution(Definition(), FieldHandlerRegistry.BuiltIn(), sink);
    run.PrintSection("Detail");
    run.PrintNewPage();
    run.PrintSection("Detail");
    Throws<IOException>(() => run.CompleteStreaming());
    Throws<InvalidOperationException>(() => run.PrintSection("Detail"));
    Check(sink.Count == 1, "Failed page delivery must not be reported as committed.");
}

static void SampleStreamingParity()
{
    foreach (var id in new[] { "invoice", "overview", "charts", "picture", "chart-showcase", "chart-multi-series" })
    {
        var sample = SampleCatalog.All.Single(s => s.Id == id);
        var direct = sample.Run();
        using var store = new HybridPageStore(memoryBudgetBytes: 8192);
        var streamedCount = sample.RunTo(store);
        Check(streamedCount == direct.Pages.Count,
            $"The host's sample '{id}' produced a different page count in streaming mode.");
        var replay = store.AsComposedReport();
        var expectedPdf = PdfWriter.ToBytes(direct);
        var streamedPdf = PdfWriter.ToBytes(replay);
        Check(expectedPdf.SequenceEqual(streamedPdf),
            $"Streaming/Preview mode changed sample '{id}' output relative to the old path.");
    }
}

static void HybridStorePageCountThreshold()
{
    using var store = new HybridPageStore();
    for (var i = 0; i < 200; i++)
        store.WritePage(new ComposedPage(300, 120, [new DrawText("A", 10, 20, 10)]));
    Check(store.PageCount == 200 && store.IsDiskBacked,
        "Default cache must not retain a large report solely because every page is small.");
    for (var i = 0; i < 200; i++)
        Check(store.GetPage(i).Operations.OfType<DrawText>().Single().Text == "A",
            "Disk replay failed after reaching the page-count threshold.");
    Check(store.CachedPageCount <= 32 &&
        store.RetainedPageBytes <= HybridPageStore.DefaultMemoryBudgetBytes,
        "Decoded-page LRU exceeded count or memory limits.");
}

static void HybridStoreQuota()
{
    var store = new HybridPageStore(memoryBudgetBytes: 1, maxTemporaryStorageBytes: 128);
    try
    {
        Throws<IOException>(() => store.WritePage(new ComposedPage(612, 792,
            [new DrawText(new string('A', 150), 20, 30, 10)])));
        // Once the store encounters a quota failure it may not resume a partial report.
        Throws<InvalidOperationException>(() => store.WritePage(new ComposedPage(612, 792, [])));
        // Inspecting path after failure is blocked intentionally: failed stores cannot be reused.
    }
    finally
    {
        store.Dispose();
        // Dispose closes and removes the DeleteOnClose temporary file.
    }
}

static void DiskBackedLargePdf()
{
    using var store = new HybridPageStore(memoryBudgetBytes: 1024);
    for (var i = 1; i <= 1200; i++)
        store.WritePage(new ComposedPage(612, 792,
            [new DrawText($"Statement page {i}", 30, 50, 12)]));
    Check(store.IsDiskBacked && store.PageCount == 1200,
        "Large PDF test must read an indexed disk-backed report.");
    using var output = new CountingWriteStream();
    PdfWriter.Write(store.AsComposedReport(), output);
    Check(output.BytesWritten > 1200 * 200 && !output.ReadAttempted && !output.SeekAttempted,
        "Large report PDF export must complete without seeking or buffering all output.");
    Check(store.RetainedPageBytes <= 1024, "PDF writer retained too many pages.");
}

static void StandardFourteenFaceMatrix()
{
    // Known independent Adobe Standard 14 width constants, in units per 1000 em.
    var cases = new (StandardFontFamily Family, bool Bold, bool Italic, int ExpectedA, int ExpectedI)[]
    {
        (StandardFontFamily.Helvetica, false, false, 667, 278),
        (StandardFontFamily.Helvetica, true, false, 722, 278),
        (StandardFontFamily.Helvetica, false, true, 667, 278),
        (StandardFontFamily.Helvetica, true, true, 722, 278),
        (StandardFontFamily.Times, false, false, 722, 333),
        (StandardFontFamily.Times, true, false, 722, 389),
        (StandardFontFamily.Times, false, true, 611, 333),
        (StandardFontFamily.Times, true, true, 667, 389),
        (StandardFontFamily.Courier, false, false, 600, 600),
        (StandardFontFamily.Courier, true, false, 600, 600),
        (StandardFontFamily.Courier, false, true, 600, 600),
        (StandardFontFamily.Courier, true, true, 600, 600)
    };
    foreach (var item in cases)
    {
        var one = StandardPdfFontMetrics.Width("A", 1000, item.Bold, item.Italic, item.Family);
        var second = StandardPdfFontMetrics.Width("I", 1000, item.Bold, item.Italic, item.Family);
        Check(Math.Abs(one - item.ExpectedA) < .001 && Math.Abs(second - item.ExpectedI) < .001,
            $"PDF face advance mismatch: {item.Family} bold={item.Bold} italic={item.Italic}");
        var combined = StandardPdfFontMetrics.Width("A I", 13, item.Bold, item.Italic, item.Family);
        var units = item.ExpectedA + item.ExpectedI + (item.Family == StandardFontFamily.Courier ? 600 :
            item.Family == StandardFontFamily.Helvetica ? (item.Bold ? 278 : 278) :
            item.Bold && item.Italic ? 250 : 250);
        Check(Math.Abs(combined - units * 13 / 1000.0) < .001,
            "Text advances must sum individual glyph widths at every point size.");
    }
}
static void StandardFourteenInvalidSize()
{
    foreach (var family in Enum.GetValues<StandardFontFamily>())
        foreach (var size in new[] { 0d, -1d, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Throws<ArgumentOutOfRangeException>(() => StandardPdfFontMetrics.Width("A", size, family: family));
    foreach (var size in new[] { 0d, -1d, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        Throws<ArgumentOutOfRangeException>(() => HelveticaMetrics.Width("A", size));
}

static ReportDefinition Definition(int pageHeight = 120, bool expandable = false, bool together = false)
    => new("Test", new PageSettings(300, pageHeight, 10, 10, 10, 10),
    [new SectionDefinition("Detail", 25,
        [new TextField("Name", new FieldBounds(0, 0, 150, 17), 10, "DEFAULT")],
        KeepTogether: together, Expandable: expandable),
     new SectionDefinition("Header", 20,
        [new TextField("Title", new FieldBounds(0, 0, 180, 17), 10, "HEADER")]),
     new SectionDefinition("Footer", 15,
        [new TextField("PageNumber", new FieldBounds(0, 0, 180, 12), 8, "FOOTER")])]);
static ReportExecution New(ReportDefinition? d = null) => new(d ?? Definition(), FieldHandlerRegistry.BuiltIn());
static IEnumerable<string> Text(ComposedReport r) => r.Pages.SelectMany(p => p.Operations.OfType<DrawText>()).Select(x => x.Text);
static void Check(bool v, string message) { if (!v) throw new Exception(message); }
static void Throws<T>(Action action) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}
static void SectionOrder()
{
    var r = New(); r.SetValue("Detail", "Name", "A"); r.PrintSection("Detail");
    r.PrintSection("Header"); r.SetValue("Detail", "Name", "B"); r.PrintSection("Detail");
    Check(Text(r.Finish()).SequenceEqual(new[] { "A", "HEADER", "B" }), "Order changed or extra data binding occurred.");
}
static void ClearDefaults()
{
    var r = New(); r.SetValue("Detail", "Name", "X"); r.PrintSection("Detail"); r.ClearSection("Detail"); r.PrintSection("Detail");
    Check(Text(r.Finish()).SequenceEqual(new[] { "X", "DEFAULT" }), "Default reset changed.");
}
static void ExecutionIsolation()
{
    var d = Definition(); var a = New(d); var b = New(d);
    a.SetValue("Detail", "Name", "First"); b.SetValue("Detail", "Name", "Second");
    a.PrintSection("Detail"); b.PrintSection("Detail");
    Check(Text(a.Finish()).Single() == "First" && Text(b.Finish()).Single() == "Second", "Values leaked.");
}
static void PageCallbacks()
{
    var r = New(); r.SetPageFooter("Footer"); var pageEvents = 0; var footerEvents = 0;
    r.NewPage += x => { pageEvents++; x.PrintSection("Header"); };
    r.PrintFooter += x => { footerEvents++; x.PrintSection("Footer"); };
    for (var i = 0; i < 7; i++) r.PrintSection("Detail");
    var output = r.Finish();
    Check(output.Pages.Count >= 3 && pageEvents == output.Pages.Count - 1 && footerEvents == output.Pages.Count, "Callback counts differ.");
    Check(output.Pages.All(p => p.Operations.OfType<DrawText>().Any(t => t.Text == "FOOTER")), "Missing page footer.");
}
static void ExplicitPage()
{
    var r = New(); r.PrintSection("Detail"); r.PrintNewPage(); r.PrintSection("Header");
    var output = r.Finish();
    Check(output.Pages.Count == 2 && Text(output).SequenceEqual(new[] { "DEFAULT", "HEADER" }), "Explicit page transition failed.");
}
static void KeepTogether()
{
    var r = New(Definition(pageHeight: 65, together: true));
    r.PrintSection("Detail"); r.PrintSection("Detail");
    Check(r.Finish().Pages.Count == 2, "Second section not moved to new page.");
}
static void Expandable()
{
    var r = New(Definition(pageHeight: 120, expandable: true));
    var paragraph = string.Join(' ', Enumerable.Range(1, 130).Select(i => $"word{i:000}"));
    r.SetValue("Detail", "Name", paragraph);
    r.PrintSection("Detail");
    var output = r.Finish();
    Check(output.Pages.Count > 1, "Paragraph did not overflow.");
    var lines = Text(output).ToList();
    Check(lines.SelectMany(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .SequenceEqual(paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries)),
        "Text was lost, duplicated, or reordered across page boundaries.");
}
static void Plugin()
{
    var d = new ReportDefinition("Extensions", new PageSettings(300, 120, 10, 10, 10, 10),
        [new SectionDefinition("Plug", 25, [new CustomField("A", new FieldBounds(0, 1, 25, 10))])]);
    var r = new ReportExecution(d, new FieldHandlerRegistry([new CustomHandler()]));
    r.PrintSection("Plug");
    Check(r.Finish().Pages[0].Operations.OfType<DrawRectangle>().Single().Width == 25, "Plugin did not render.");
}
static void UnknownField()
{
    var d = new ReportDefinition("Extensions", new PageSettings(),
        [new SectionDefinition("Plug", 25, [new CustomField("A", new FieldBounds(0, 1, 25, 10))])]);
    Throws<InvalidOperationException>(() => New(d));
}
static void Validation()
{
    var d = new ReportDefinition("Invalid", new PageSettings(),
        [new SectionDefinition("Duplicate", 20, []), new SectionDefinition("Duplicate", 20, [])]);
    Throws<ArgumentException>(() => New(d));
}
static void Pdf()
{
    var r = New(); for (var i = 0; i < 9; i++) r.PrintSection("Detail");
    var model = r.Finish(); var bytes = PdfWriter.ToBytes(model); var s = Encoding.ASCII.GetString(bytes);
    Check(s.StartsWith("%PDF-1.4", StringComparison.Ordinal) && s.Contains("xref\n", StringComparison.Ordinal) &&
        s.Contains($"/Count {model.Pages.Count}", StringComparison.Ordinal) &&
        s.Contains("%%EOF", StringComparison.Ordinal), "PDF output is missing mandatory structures.");
}
static void PdfEscaping()
{
    var r = New(); r.SetValue("Detail", "Name", "A (B) \\ C"); r.PrintSection("Detail");
    var pdf = Encoding.ASCII.GetString(PdfWriter.ToBytes(r.Finish()));
    Check(pdf.Contains("A \\(B\\) \\\\ C", StringComparison.Ordinal), "PDF string escaping failed.");
    Check(!pdf.Contains("/EMF", StringComparison.Ordinal), "Unexpected EMF dependency.");
}
static void FinishEnforcement()
{
    var r = New(); r.PrintSection("Detail"); _ = r.Finish();
    Throws<InvalidOperationException>(() => r.PrintSection("Detail"));
    Throws<InvalidOperationException>(() => r.SetValue("Detail", "Name", "after"));
}
static void OverflowsFail()
{
    var d = new ReportDefinition("small", new PageSettings(300, 50, 10, 10, 10, 10),
        [new SectionDefinition("Big", 40, [])]);
    var r = New(d);
    Throws<InvalidOperationException>(() => r.PrintSection("Big"));
}
static void FooterGuard()
{
    var r = New(); r.SetPageFooter("Footer");
    r.PrintFooter += x => x.PrintNewPage();
    r.PrintSection("Detail");
    Throws<InvalidOperationException>(() => r.Finish());
}
static void PageNumber()
{
    var r = New(); r.SetPageFooter("Footer");
    r.PrintFooter += x => { x.SetValue("Footer", "PageNumber", $"P{x.PageNumber}"); x.PrintSection("Footer"); };
    for (int i = 0; i < 7; i++) r.PrintSection("Detail");
    var output = r.Finish();
    for (int i = 0; i < output.Pages.Count; i++)
        Check(output.Pages[i].Operations.OfType<DrawText>().Any(t => t.Text == $"P{i + 1}"), "Wrong page number.");
}

static void JsonRoundTrip()
{
    var original = Definition(expandable: true, together: false);
    var encoded = DefinitionJson.ToJson(original);
    Check(encoded.Contains("visualreports.definition", StringComparison.Ordinal) && encoded.Contains("\"version\": 1", StringComparison.Ordinal), "Missing version envelope.");
    var restored = DefinitionJson.FromJson(encoded);
    Check(restored.Name == original.Name && restored.Sections.Count == original.Sections.Count &&
          restored.Sections[0].Expandable == original.Sections[0].Expandable, "Section properties changed.");
    Check((TextField)restored.Sections[0].Fields[0] is { DefaultValue: "DEFAULT", FontSize: 10, WordWrap: true }, "Text semantics lost.");
    var r = New(restored); r.PrintSection("Detail");
    Check(Text(r.Finish()).Single() == "DEFAULT", "Reloaded definition fails execution.");
}
static void VersionOneGoldenInvoice()
{
    var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "invoice-sample.vr.json");
    var original = File.ReadAllText(path);
    var definition = DefinitionJson.FromJson(original);
    Check(definition.Name == "Invoice / Developer-directed example", "Pinned invoice fixture identity changed.");
    Check(definition.Sections.Any(s => s.Name == "Detail") && definition.Sections.Count >= 3,
        "Pinned v1 sample sections could not be recovered.");
    var revised = DefinitionJson.FromJson(DefinitionJson.ToJson(definition));
    Check(revised.Sections.Sum(s => s.Fields.Count) == definition.Sections.Sum(s => s.Fields.Count),
        "Pinned legacy v1 fields were not preserved by round-trip.");
}

static void JsonRejectsUnknown()
{
    var text = DefinitionJson.ToJson(Definition());
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(text.Replace("\"version\": 1", "\"version\": 99", StringComparison.Ordinal)));
    Throws<System.Text.Json.JsonException>(() => DefinitionJson.FromJson(text.Replace("\"name\": \"Test\"", "\"name\": \"Test\", \"sneaky\": true", StringComparison.Ordinal)));
}
static void JsonRejectsPlugin()
{
    var custom = new ReportDefinition("Plugin", new PageSettings(),
        [new SectionDefinition("One", 30, [new CustomField("Custom", new FieldBounds(0, 0, 25, 10))])]);
    Throws<NotSupportedException>(() => DefinitionJson.ToJson(custom));
}

static ReportDefinition StyledDefinition(TextField field) => new("Styled QA", new PageSettings(612,792),
    [new SectionDefinition("Detail",100,[field])]);
static ComposedReport StyledReport(TextField f)
{
    var execution=New(StyledDefinition(f)); execution.PrintSection("Detail"); return execution.Finish();
}
static void StyledPdf()
{
    var fields=new[]
    {
        new TextField("Plain",new FieldBounds(0,0,300,20),12,"Plain"),
        new TextField("Bold",new FieldBounds(0,20,300,20),12,"Bold",Bold:true),
        new TextField("Italic",new FieldBounds(0,40,300,20),12,"Italic",Italic:true),
        new TextField("Both",new FieldBounds(0,60,300,20),12,"Both",Bold:true,Italic:true),
        new TextField("Center",new FieldBounds(0,85,300,20),12,"Centered and underlined",Underline:true,Justification:TextJustification.Center),
        new TextField("Right",new FieldBounds(0,110,300,20),12,"Right aligned",Justification:TextJustification.Right)
    };
    var d=new ReportDefinition("Styles",new PageSettings(),[new SectionDefinition("Detail",145,fields)]);
    var e=New(d); e.PrintSection("Detail"); var pdfBytes = PdfWriter.ToBytes(e.Finish());
    var outputPath = Environment.GetEnvironmentVariable("VISUALREPORTS_TEST_PDF_OUTPUT");
    if (!string.IsNullOrWhiteSpace(outputPath)) File.WriteAllBytes(outputPath, pdfBytes);
    var pdf=Encoding.ASCII.GetString(pdfBytes);
    Check(pdf.Contains("/BaseFont /Helvetica-BoldOblique") && pdf.Contains("BT /F1 ") &&
        pdf.Contains("BT /F2 ") && pdf.Contains("BT /F3 ") && pdf.Contains("BT /F4 "),"PDF font selection differs from definition.");
}
static void StyledAlignment()
{
    var content="AV"; double width=HelveticaMetrics.Width(content,12,true,false);
    var left=StyledReport(new TextField("Value",new FieldBounds(0,0,160,20),12,content,Bold:true));
    var center=StyledReport(new TextField("Value",new FieldBounds(0,0,160,20),12,content,Bold:true,
        Justification:TextJustification.Center));
    var right=StyledReport(new TextField("Value",new FieldBounds(0,0,160,20),12,content,Bold:true,
        Justification:TextJustification.Right));
    var x0=left.Pages[0].Operations.OfType<DrawText>().Single().X;
    Check(Math.Abs(center.Pages[0].Operations.OfType<DrawText>().Single().X-x0-(160-width)/2)<.001, "Center incorrect");
    Check(Math.Abs(right.Pages[0].Operations.OfType<DrawText>().Single().X-x0-(160-width))<.001, "Right incorrect");
}
static void StyledUnderline()
{
    var r=StyledReport(new TextField("Value",new FieldBounds(0,0,200,20),12,"Line",Underline:true));
    var t=r.Pages[0].Operations.OfType<DrawText>().Single(); var l=r.Pages[0].Operations.OfType<DrawLine>().Single();
    Check(l.Y1>t.BaselineY && Math.Abs(l.X2-l.X1-HelveticaMetrics.Width("Line",12))<.001,"Underline wrong.");
}
static void StyledWrap()
{
    var plain=new TextField("Value",new FieldBounds(0,0,41,20),12,"banana");
    var bold=plain with {Bold=true};
    Check(HelveticaMetrics.Width("banana",12,true)>HelveticaMetrics.Width("banana",12,false),"Bold width must differ for selected glyphs");
    Check(TextFieldHandler.Wrap(bold,"banana").Count>TextFieldHandler.Wrap(plain,"banana").Count,"Bold wrap underestimated");
}
static void PreserveTextWhitespace()
{
    var field = new TextField("Indented", new FieldBounds(4, 3, 250, 16), 12,
        "  Indented  text", WordWrap: true);
    var lines = TextFieldHandler.Wrap(field, "  Indented  text");
    Check(lines.Count == 1 && lines[0] == "  Indented  text",
        "Word-wrap dropped caller-authored leading or repeated spaces.");
    Check(TextFieldHandler.Wrap(field, "   ").Single() == "   ",
        "An all-space text field lost characters before rendering.");
    var execution = New(StyledDefinition(field));
    execution.PrintSection("Detail");
    var rendered = execution.Finish().Pages[0].Operations.OfType<DrawText>().Single();
    Check(rendered.Text == "  Indented  text",
        "The report-engine drawing operation did not preserve source indentation.");
    Check(PdfWriter.ToBytes(new ComposedReport([new ComposedPage(320, 160, [rendered])])).Length > 500,
        "The preserved-indent field failed native PDF serialization.");
}

static void OldJsonDefaults()
{
    var old=DefinitionJson.ToJson(StyledDefinition(new TextField("Value",new FieldBounds(0,0,150,20),12,"Old")));
    var root=System.Text.Json.Nodes.JsonNode.Parse(old)!;
    var field=root["sections"]![0]!["fields"]![0]!;
    foreach(var key in new[]{"bold","italic","underline","justification"}) ((System.Text.Json.Nodes.JsonObject)field).Remove(key);
    var restored=(TextField)DefinitionJson.FromJson(root.ToJsonString()).Sections[0].Fields[0];
    Check(!restored.Bold && !restored.Italic && !restored.Underline && restored.Justification==TextJustification.Left,"Old values not defaulted");
}
static void InvalidJustification()
{
    Throws<ArgumentException>(()=>StyledReport(new TextField("Value",new FieldBounds(0,0,100,20),12,"bad",
        Justification:(TextJustification)999)));
}

static void StyledExpandable()
{
    var content=string.Join(" ",Enumerable.Range(0,150).Select(i=>$"word{i:000}"));
    var field=new TextField("Value",new FieldBounds(0,0,140,18),12,"",Bold:true,Underline:true,Justification:TextJustification.Right);
    var definition=new ReportDefinition("Multiline",new PageSettings(300,110,10,10,10,10),
        [new SectionDefinition("Detail",25,[field],Expandable:true)]);
    var e=New(definition); e.SetValue("Detail","Value",content); e.PrintSection("Detail");
    var report=e.Finish();
    var texts=report.Pages.SelectMany(p=>p.Operations.OfType<DrawText>()).ToArray();
    var lines=report.Pages.SelectMany(p=>p.Operations.OfType<DrawLine>()).ToArray();
    Check(report.Pages.Count>1 && texts.Length==lines.Length,"Some multiline underlines disappeared across pages");
    Check(texts.All(t=>t.Bold),"Bold style dropped across pages");
}

static void MeasureUnits()
{
    foreach (var unit in Enum.GetValues<MeasurementUnit>())
        foreach (var pt in new[] { 0d, 0.005d, 6d, 48d, 612d, 792d })
            Check(Math.Abs(Measurements.ToPoints(Measurements.FromPoints(pt, unit), unit) - pt) < 1e-8,
                $"Round trip failed for {pt} in {unit}.");
    Check(Measurements.FromPoints(792, MeasurementUnit.Inches) == 11, "792 pt must be 11 inches.");
    Check(Measurements.ToPoints(1, MeasurementUnit.Twips) == .05, "One twip is 1/20 point.");
    Throws<ArgumentOutOfRangeException>(() => Measurements.ToPoints(double.NaN, MeasurementUnit.Inches));
}
static void PictureDefinition()
{
    var d = new ReportDefinition("Portrait", new PageSettings(), [
        new SectionDefinition("Employee", 165, [new PictureField("Photo", new(5, 5, 160, 150),
            PictureFit.Stretch, "demo-portrait")])]);
    var copy = DefinitionJson.FromJson(DefinitionJson.ToJson(d));
    var pic = (PictureField)copy.Sections.Single().Fields.Single();
    Check(pic.Fit == PictureFit.Stretch && pic.AssetKey == "demo-portrait", "Picture metadata was lost.");
    var legacy = DefinitionJson.FromJson(DefinitionJson.ToJson(copy).Replace("\"fit\": 1,", ""));
    Check(((PictureField)legacy.Sections.Single().Fields.Single()).Fit == PictureFit.Contain,
        "Absent fit must fall back to contain.");
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(d with { Sections = [
        d.Sections.Single() with { Fields = [pic with { AssetKey = "../../secret" }] }] }));
}
static void PictureCompose()
{
    var item = SampleCatalog.All.Single(s => s.Id == "picture");
    var report = item.Run();
    var pictures = report.Pages.SelectMany(p => p.Operations).OfType<DrawPicture>().ToArray();
    Check(pictures.Length == NorthwindRepository.Current.Data.Employees.Count,
        "Each sample employee must have an illustrated picture image.");
    var image = pictures.First();
    Check(image.Width > 0 && image.Height > 0 && image.Width <= 105 && image.Height <= 135,
        "Picture was not contained within bounds.");
    Check(pictures.All(p => p.Data.MediaType == "image/png"),
        "Synthetic sample illustrations must render as PNG.");
    Check(Text(report).Any(t => t.Contains("Nancy Davolio")), "Developer-supplied text missing.");
}
static void PictureGuard()
{
    var field = new PictureField("P", new(0, 0, 100, 80));
    var h = new PictureFieldHandler();
    Throws<ArgumentException>(() => h.Measure(field, new byte[] { 1, 2 }));
    Throws<NotSupportedException>(() => new PictureData(new byte[] {1, 2}, "image/gif"));
    var bogus = new PictureData(new byte[] {1, 2}, "image/png");
    Throws<NotSupportedException>(() => h.Draw(field, bogus, new FailCanvas()));
}
static void PictureAspect()
{
    var sample = SampleCatalog.GetSampleImage("demo-portrait")
        ?? throw new Exception("Embedded test picture missing.");
    var (w, h) = PictureDimensions.Read(sample);
    Check(w == 180 && h == 160, "Image pixel dimensions changed.");
    var field = new PictureField("P", new(0, 0, 100, 100));
    var commands = new ImageCanvas();
    new PictureFieldHandler().Draw(field, sample, commands);
    Check(commands.Image is not null && Math.Abs(commands.Image.Value.Width - 100) < .001 &&
          Math.Abs(commands.Image.Value.Height - 160 * (100d / 180)) < .001 && commands.Image.Value.Y > 0,
          "Contain should center portrait/landscape content without stretch.");
}
static void PictureAutoSizeGeometryAndJson()
{
    var sample = SampleCatalog.GetSampleImage("demo-portrait") ?? throw new Exception("Missing fixture.");
    var pic = new PictureField("P", new(8, 12, 60, 24), PictureFit.Contain, AutoSizeImage: true);
    var canvas = new ImageCanvas();
    var handler = new PictureFieldHandler();
    handler.Draw(pic, sample, canvas);
    var image = canvas.Image ?? throw new Exception("Missing image operation.");
    // Original VB PictureBox.AutoSize used screen-pixel size in twips;
    // 180 × 160 screen pixels at 96 DPI become 135 × 120 PDF points.
    Check(Math.Abs(image.X - 8) < .0001 && Math.Abs(image.Y - 12) < .0001 &&
        Math.Abs(image.Width - 135) < .0001 && Math.Abs(image.Height - 120) < .0001,
        "AutoSize must use the original image's natural position/size rather than the field's fit rectangle.");
    Check(Math.Abs(handler.Measure(pic, sample).RequiredBottom - 132) < .0001,
        "AutoSize image height did not contribute to section measurement.");
    var def = new ReportDefinition("Natural image", new PageSettings(),
        [new SectionDefinition("Detail", 160, [pic], Expandable: true)]);
    var json = DefinitionJson.ToJson(def);
    var loaded = (PictureField)DefinitionJson.FromJson(json).Sections.Single().Fields.Single();
    Check(loaded.AutoSizeImage && loaded.AssetKey is null && loaded.Fit == PictureFit.Contain,
        "AutoSize was lost on serialization.");
    var earlier = (PictureField)DefinitionJson.FromJson(System.Text.RegularExpressions.Regex.Replace(json, @",\s*""autoSizeImage"": true", "")).Sections.Single().Fields.Single();
    Check(!earlier.AutoSizeImage, "Existing v1 files without AutoSizeImage must use the old fixed-field behavior.");
    Throws<System.Text.Json.JsonException>(() => DefinitionJson.FromJson(json.Replace("\"autoSizeImage\": true", "\"unexpectedProperty\": true")));
}
static void PictureAutoSizeSectionFlow()
{
    var sample = SampleCatalog.GetSampleImage("demo-portrait") ?? throw new Exception("Missing fixture.");
    var definition = new ReportDefinition("Natural image section flow", new PageSettings(400, 400, 10, 10, 10, 10), [
        new SectionDefinition("Photo", 45,
            [new PictureField("P", new(15, 8, 65, 25), PictureFit.Stretch, AutoSizeImage: true)],
            Expandable: true),
        new SectionDefinition("Next", 20, [new TextField("Label", new(0, 0, 100, 15), 11, "AFTER")])]);
    var report = New(definition);
    report.SetValue("Photo", "P", sample);
    report.PrintSection("Photo");
    report.PrintSection("Next");
    var result = report.Finish();
    Check(result.Pages.Count == 1, "Ordinary image expansion should not create unnecessary pages.");
    var pic = result.Pages[0].Operations.OfType<DrawPicture>().Single();
    var next = result.Pages[0].Operations.OfType<DrawText>().Single(t => t.Text == "AFTER");
    Check(Math.Abs(pic.Width - 135) < .0001 && Math.Abs(pic.Height - 120) < .0001 &&
        Math.Abs(pic.Y - 18) < .0001 && next.BaselineY > pic.Y + pic.Height,
        "AutoSize should push subsequent sections below the natural picture height.");
    // No runtime image: fall back to the defined placeholder height, not a phantom expansion.
    var missing = New(definition);
    missing.PrintSection("Photo"); missing.PrintSection("Next");
    var missingPage = missing.Finish().Pages.Single();
    Check(!missingPage.Operations.OfType<DrawPicture>().Any() &&
        missingPage.Operations.OfType<DrawText>().Single().BaselineY < next.BaselineY,
        "Unassigned picture must not invent image data or an AutoSize measurement.");
}
static void PictureAutoSizePageFragments()
{
    var sample = SampleCatalog.GetSampleImage("demo-portrait") ?? throw new Exception("Missing fixture.");
    var def = new ReportDefinition("Auto image pagination", new PageSettings(280, 110, 10, 10, 10, 10),
        [new SectionDefinition("Photo", 35,
            [new PictureField("P", new(5, 7, 40, 15), AutoSizeImage: true)], Expandable: true)]);
    var run = New(def);
    run.SetValue("Photo", "P", sample);
    run.PrintSection("Photo");
    var pages = run.Finish();
    var parts = pages.Pages.SelectMany(pg => pg.Operations.OfType<DrawPicture>()).ToArray();
    Check(pages.Pages.Count == 2 && parts.Length == 2 &&
        parts.All(p => Math.Abs(p.Width - 135) < .001 && Math.Abs(p.Height - 120) < .001 && p.ClipHeight is > 0),
        "AutoSize image fragments must retain full intrinsic size across pages.");
    Check(Math.Abs(parts.Sum(p => p.ClipHeight!.Value) - 120) < .001,
        "AutoSize page fragments must collectively cover the original image without cropping content.");
    var pdf = PdfWriter.ToBytes(pages);
    Check(pdf.Length > 1500, "Direct PDF should render the original image without EMF intermediates.");
}
static void PictureAutoSizeGuard()
{
    var sample = SampleCatalog.GetSampleImage("demo-portrait") ?? throw new Exception("Missing fixture.");
    var handler = new PictureFieldHandler();
    var fixedSection = new ReportDefinition("No implicit overflow", new PageSettings(),
        [new SectionDefinition("Photo", 40,
            [new PictureField("P", new(0, 5, 50, 25), AutoSizeImage: true)])]);
    var run = New(fixedSection);
    run.SetValue("Photo", "P", sample);
    Throws<InvalidOperationException>(() => run.PrintSection("Photo"));
    var broken = new PictureData(new byte[] { 1, 2, 3 }, "image/png");
    Throws<NotSupportedException>(() => handler.Measure(new PictureField("P", new(0, 0, 20, 20), AutoSizeImage: true), broken));
    Throws<ArgumentException>(() => handler.Measure(new PictureField("P", new(0, 0, 20, 20), AutoSizeImage: true), "file.png"));
}

static void GalleryRuns()
{
    var sampleIds = SampleCatalog.All.Select(s => s.Id).ToArray();
    Check(sampleIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() == sampleIds.Length && sampleIds.Length >= 6,
        "Missing or duplicate sample IDs.");
    foreach (var item in SampleCatalog.All)
    {
        var parsed = DefinitionJson.FromJson(DefinitionJson.ToJson(item.Definition));
        var report = item.Run(parsed);
        Check(report.Pages.Count > 0 && report.Pages.All(p => p.Operations.Count > 0),
            $"Sample {item.Id} has missing page content.");
        Check(PdfWriter.ToBytes(report).Length > 600, $"Sample {item.Id} did not export PDF.");
    }
    Check(SampleCatalog.All.Single(s => s.Id == "invoice").Run().Pages.Count > 1,
        "Multi-page sample did not exercise pagination.");
}
static void ChartShowcaseGallery()
{
    var single = SampleCatalog.All.Single(s => s.Id == "chart-showcase");
    var multi = SampleCatalog.All.Single(s => s.Id == "chart-multi-series");
    var allKinds = Enum.GetValues<ChartKind>();
    var multiKinds = new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
        ChartKind.Area, ChartKind.StepLine, ChartKind.Radar };
    Check(single.Definition.Sections.SelectMany(sec => sec.Fields).OfType<ChartField>()
        .Select(chart => chart.Kind).SequenceEqual(allKinds),
        "Single-series sample gallery is missing a supported chart kind.");
    Check(multi.Definition.Sections.SelectMany(sec => sec.Fields).OfType<ChartField>()
        .Select(chart => chart.Kind).SequenceEqual(multiKinds),
        "Multi-series sample gallery is missing a supported chart kind.");
    foreach (var sample in new[] { single, multi })
    {
        var loaded = DefinitionJson.FromJson(DefinitionJson.ToJson(sample.Definition));
        var direct = sample.Run(loaded);
        Check(direct.Pages.Count == (sample == single ? 3 : 2),
            $"Chart showcase {sample.Id} did not produce three charts per page.");
        var pagesWithCharts = direct.Pages.Select(page => page.Operations.Any(op =>
            op is DrawFilledRectangle or DrawFilledPolygon or DrawLine)).ToArray();
        Check(pagesWithCharts.All(v => v), $"Chart showcase {sample.Id} has a blank chart page.");
        var headingCount = Text(direct).Count(t => t.Contains(" chart", StringComparison.Ordinal));
        Check(headingCount >= (sample == single ? 9 : 6),
            $"Chart showcase {sample.Id} has missing chart headings.");
        using var store = new HybridPageStore(memoryBudgetBytes: 16384);
        Check(sample.RunTo(store, loaded) == direct.Pages.Count,
            $"Chart showcase {sample.Id} differed in streaming page count.");
        Check(PdfWriter.ToBytes(store.AsComposedReport()).SequenceEqual(PdfWriter.ToBytes(direct)),
            $"Chart showcase {sample.Id} differed between normal and streaming Preview paths.");
    }
}

static void NorthwindOverview()
{
    var sample = SampleCatalog.All.Single(s => s.Id == "overview");
    var report = sample.Run();
    Check(report.Pages.Count == 1, "Combined Northwind overview must fit one page for bundled data.");
    var operations = report.Pages[0].Operations;
    Check(operations.OfType<DrawFilledPolygon>().Any() || operations.OfType<DrawFilledRectangle>().Any(),
        "Combined overview must include both KPI cards and vector charts.");
    var tableValues = NorthwindRepository.Current.CategorySales().Select(v => v.Revenue).Sum();
    Check(Text(report).Any(t => t.Contains($"TOTAL: ${tableValues:N2}", StringComparison.Ordinal)),
        "Category breakdown and grand total must reconcile with actual order data.");
    Check(Text(report).Any(t => t.Contains("NET REVENUE", StringComparison.Ordinal)),
        "Overview summary tiles must contain explanatory labels.");
}
static void NorthwindColumnRules()
{
    foreach (var sampleId in new[] { "customers", "northwind-invoice", "products", "overview", "sales" })
    {
        var sample = SampleCatalog.All.Single(s => s.Id == sampleId);
        Check(sample.Definition.Sections.SelectMany(x => x.Fields)
                .OfType<LineField>().Any(f => f.Name == "ColumnRule"),
            $"{sampleId} must provide an explicit column header separator.");
        Check(sample.Run().Pages.SelectMany(p => p.Operations)
                .OfType<DrawLine>().Any(l => l.StrokeWidth >= 1.1),
            $"{sampleId} column separator must be rendered to the output.");
    }
}
static void NorthwindDataValidation()
{
    var repository = NorthwindRepository.Current;
    var data = repository.Data;
    Check(data.Customers.Count >= 12 && data.Orders.Count >= 4 && data.Products.Count >= 14,
        "Bundled Northwind sample records missing.");
    Check(repository.InvoiceOrders().Any(o => o.OrderID == 10248),
        "Actual Northwind order 10248 missing.");
    var first = data.OrderDetails.Where(d => d.OrderID == 10248).ToArray();
    Check(first.Length == 3 && first.Sum(x => x.NetAmount) == 440m,
        "Northwind order 10248 subtotal must be 440.00 before freight.");
    var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(data);
    using var stream = new MemoryStream(bytes);
    Check(NorthwindRepository.Parse(stream).InvoiceOrders().Count == repository.InvoiceOrders().Count,
        "Canonical Northwind JSON serialization cannot be read back.");
    var invalid = System.Text.Json.JsonSerializer.Deserialize<NorthwindDatabase>(bytes)
        ?? throw new Exception("Missing data");
    invalid.OrderDetails[0].ProductID = -999;
    var rejected = false;
    try { NorthwindRepository.Validate(invalid); } catch (InvalidDataException) { rejected = true; }
    Check(rejected, "Corrupt order/product relations should fail closed.");
}
static void NorthwindInvoiceParameters()
{
    var invoice = SampleCatalog.All.Single(s => s.Id == "northwind-invoice");
    var first = invoice.Run(parameters: new SampleRunParameters(10248));
    var second = invoice.Run(parameters: new SampleRunParameters(10249));
    var texts1 = first.Pages.SelectMany(p => p.Operations).OfType<DrawText>().Select(o => o.Text).ToArray();
    var texts2 = second.Pages.SelectMany(p => p.Operations).OfType<DrawText>().Select(o => o.Text).ToArray();
    Check(texts1.Any(t => t.Contains("Vins et alcools Chevalier")) &&
        texts1.Any(t => t.Contains("440.00")) &&
        texts1.Any(t => t.Contains("472.38")), "Order 10248 should show customer, subtotal and freight-inclusive total.");
    Check(texts2.Any(t => t.Contains("Toms Spezialitaten")) &&
        texts2.Any(t => t.Contains("10249")), "Selected order should change runtime invoice contents.");
    Check(!texts1.SequenceEqual(texts2), "Different orders should not produce identical invoices.");
    var rejected = false;
    try { invoice.Run(parameters: new SampleRunParameters(-1)); }
    catch (ArgumentOutOfRangeException) { rejected = true; }
    Check(rejected, "Unknown OrderID must be rejected rather than silently using a different order.");
}
static void NorthwindPortraitIntegrity()
{
    // RELEASE-SAFE SAMPLE FORK: preserve the same 9 image resource keys and
    // dimensions, but use first-party synthetic illustrations rather than the
    // historical Northwind photographs whose redistribution rights are unknown.
    // Keep hash pins so an old, unreviewed binary cannot accidentally return.
    string[] knownGoodSha256 =
    [
        "8e75969a5765c2f9a735cf064d3ee86d0567b23ed10edb69d09f16069b39ae2d",
        "d0e463eadda215331919d0ac84479587173ab2c6ab75f22a1e4c2cd2c9fa2acb",
        "7ffcd266c4e9667d9f80489e2507626b94c7e24902e88c2d03d612cf1ec26b8f",
        "a8f2510d3332e20337057eb4eddcb441fd1926c241fcd340599a68bfc0e1e620",
        "fd3f0927d58542c3d031d3f3836dac6ea0a6980828c9a22c417fd03fbe6811c0",
        "d2b397f66daba15585aa2f575c5461578402f1f24d575f1f40040f3a3e571f4c",
        "3a5c97c1566c348f1359a4b2cb477fb0d1afaa14e98ee05918cd2d0f8cc6fa46",
        "a868d1489b619985a74c0c28377fca3fd34915f8a52a36b110558e0fc9765989",
        "3bafd81beeb19e1cba189f0f0865793a8c8c85d21bf8441f74be9133ffa62ae0"
    ];
    for (var employee = 1; employee <= knownGoodSha256.Length; employee++)
    {
        var image = SampleCatalog.GetSampleImage($"northwind-employee-{employee}")
            ?? throw new Exception($"Missing Northwind image {employee}.");
        Check(image.MediaType == "image/png", "Portrait must use native PNG bytes.");
        var png = image.Content.Span;
        Check(png.Length > 24 && png[..8].SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),
            "Portrait has invalid PNG signature.");
        var width = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.Slice(16, 4));
        var height = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.Slice(20, 4));
        Check(width == 384 && height is 446 or 448, "Synthetic picture dimensions changed.");
        var digest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png)).ToLowerInvariant();
        Check(digest == knownGoodSha256[employee - 1],
            $"Northwind employee-{employee:00} illustration bytes differ from the source-reviewed release asset.");
    }
}

static void GalleryPicturePdf()
{
    var bytes = PdfWriter.ToBytes(SampleCatalog.All.Single(s => s.Id == "picture").Run());
    var latin = Encoding.Latin1.GetString(bytes);
    Check(latin.Contains("/Subtype /Image") && latin.Contains("/FlateDecode") &&
          latin.Contains("/Im1") && !latin.Contains(".emf", StringComparison.OrdinalIgnoreCase),
          "Image PDF missing native image XObject or unexpectedly references EMF.");
}
static ReportDefinition ChartsDefinition(ChartKind kind) => new("Chart test", new PageSettings(),
    [new SectionDefinition("Chart", 220, [new ChartField("Sales", new(8, 6, 490, 200), kind)])]);
static ChartData Revenue() => new([new("Software", 30), new("Services", 10), new("Support", 60)]);
static void ChartJson()
{
    foreach (var kind in Enum.GetValues<ChartKind>())
    {
        var d = ChartsDefinition(kind);
        var json = DefinitionJson.ToJson(d);
        Check(json.Contains("\"typeId\": \"chart\"", StringComparison.Ordinal) &&
            !json.Contains("Software", StringComparison.Ordinal), "Chart data must never persist in definition.");
        var reloaded = DefinitionJson.FromJson(json);
        Check(((ChartField)reloaded.Sections[0].Fields[0]).Kind == kind, "Chart kind lost in JSON.");
        Throws<NotSupportedException>(() => DefinitionJson.FromJson(json.Replace("\"typeId\": \"chart\"", "\"typeId\": \"plugin-chart\"", StringComparison.Ordinal)));
        Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(d with { Sections = [
            d.Sections[0] with { Fields = [((ChartField)d.Sections[0].Fields[0]) with { Kind = (ChartKind)999 }] }] }));
    }
}
static void LegacyChartPresentation()
{
    var baseChart = (ChartField)ChartsDefinition(ChartKind.Column).Sections[0].Fields[0];
    var oldPlan = ChartLayout.Plan(baseChart, Revenue()).ToArray();
    var decorated = baseChart with { Title = "Revenue", XAxisLabel = "Services",
        YAxisLabel = "USD", GridLines = true };
    var definition = ChartsDefinition(ChartKind.Column) with { Sections = [
        new SectionDefinition("Chart", 220, [decorated]) ] };
    var json = DefinitionJson.ToJson(definition);
    Check(!json.Contains("Software", StringComparison.Ordinal), "Caller chart data leaked into JSON.");
    var parsed = (ChartField)DefinitionJson.FromJson(json).Sections[0].Fields[0];
    Check(parsed.Title == "Revenue" && parsed.XAxisLabel == "Services" &&
          parsed.YAxisLabel == "USD" && parsed.GridLines, "Chart annotations lost in JSON.");
    var plain = (ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(ChartsDefinition(ChartKind.Column)))
        .Sections[0].Fields[0];
    Check(plain.Title is null && plain.XAxisLabel is null && plain.YAxisLabel is null && !plain.GridLines,
        "Historical JSON default must remain plain.");
    Check(ChartLayout.Plan(plain, Revenue()).SequenceEqual(oldPlan), "Plain chart geometry must not change.");
    var shapes = ChartLayout.Plan(parsed, Revenue());
    Check(shapes.OfType<ChartCaption>().Any(c => c.Text == "Revenue") &&
          shapes.OfType<ChartCaption>().Any(c => c.Text == "Services") &&
          shapes.OfType<ChartCaption>().Any(c => c.Text == "USD"), "Missing historical chart captions.");
    Check(shapes.OfType<ChartStroke>().Count(s => s.Color == new RgbColor(218, 225, 234)) == 3,
        "Three grid lines should render behind the chart data.");
    Check(shapes.OfType<ChartBar>().Count() == oldPlan.OfType<ChartBar>().Count(),
        "Chart data series unexpectedly changed.");
    var run = New(definition); run.SetValue("Chart", "Sales", Revenue()); run.PrintSection("Chart");
    var report = run.Finish();
    var pdf = PdfWriter.ToBytes(report);
    Check(pdf.Length > 700 && Text(report).Any(t => t == "Revenue"),
        "Chart title did not compose into portable PDF output.");
    var multi = new ChartSeriesData(["A", "B", "C"],
        [new ChartSeries("North", [1, 3, 4]), new ChartSeries("South", [2, 1, 5])]);
    var multiShapes = ChartLayout.Plan(parsed, multi);
    Check(multiShapes.OfType<ChartStroke>().Count(s => s.Color == new RgbColor(218, 225, 234)) == 3,
        "Multi-series grid lines are missing.");
    var pie = baseChart with { Kind = ChartKind.Pie, Title = "Mix" };
    Check(ChartLayout.Plan(pie, Revenue()).OfType<ChartCaption>().Any(c => c.Text == "Mix"),
        "Pie title should remain supported without claiming axes or 3D equivalence.");
}
static void LegacyChartDepthAppearance()
{
    foreach (var kind in new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line, ChartKind.Pie })
    {
        var source = ChartsDefinition(kind);
        var chart = (ChartField)source.Sections[0].Fields[0];
        var configured = chart with { Appearance3D = true, DepthRatio = .16, Title = "View" };
        var d = source with { Sections = [source.Sections[0] with { Fields = [configured] }] };
        var json = DefinitionJson.ToJson(d);
        var loaded = (ChartField)DefinitionJson.FromJson(json).Sections[0].Fields[0];
        Check(loaded.Appearance3D && Math.Abs(loaded.DepthRatio - .16) < 1e-8,
            $"{kind} depth lost in strict JSON serialization.");
        var flat = ChartLayout.Plan(chart, Revenue());
        var threeD = ChartLayout.Plan(loaded, Revenue());
        Check(threeD.Count > flat.Count && threeD.OfType<ChartCaption>().Any(c => c.Text == "View"),
            $"{kind} did not add visible vector depth and title.");
        var a = New(d); a.SetValue("Chart", "Sales", Revenue()); a.PrintSection("Chart");
        Check(PdfWriter.ToBytes(a.Finish()).Length > 900,
            $"{kind} 3-D chart did not export to native vector PDF.");
    }
    var baseChart = (ChartField)ChartsDefinition(ChartKind.Line).Sections[0].Fields[0];
    foreach (var invalid in new[] { double.NaN, double.PositiveInfinity, -.1, 0, .31 })
    {
        var def = ChartsDefinition(ChartKind.Line);
        Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(def with {
            Sections = [def.Sections[0] with { Fields = [baseChart with { DepthRatio = invalid }] }] }));
    }
    var scatter = ChartsDefinition(ChartKind.Scatter);
    var sc = (ChartField)scatter.Sections[0].Fields[0];
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(scatter with {
        Sections = [scatter.Sections[0] with { Fields = [sc with { Appearance3D = true }] }] }));
    // This fails closed because the original XYLineChart source does not implement its 3-D path.
    var multi = new ChartSeriesData(["A", "B", "C"],
        [new ChartSeries("North", [1, 2, 3]), new ChartSeries("South", [2, 3, 4])]);
    var multiChart = baseChart with { Appearance3D = true };
    Check(ChartLayout.Plan(multiChart, multi).Count > ChartLayout.Plan(baseChart, multi).Count,
        "Multi-series Line 3-D layers were not emitted.");
}

static void LegacyChartAxisLimits()
{
    var revenue = new ChartData([new("A", 30), new("B", 60)]);
    foreach (var kind in new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
        ChartKind.Area, ChartKind.StepLine, ChartKind.Scatter })
    {
        var points = kind == ChartKind.Scatter
            ? new ChartData([new("A", 30, 1), new("B", 60, 2)]) : revenue;
        var chart = new ChartField("Sales", new FieldBounds(5, 8, 360, 180), kind,
            ShowLegend: false, GridLines: true, AxisMinimum: 20, AxisMaximum: 80, AxisInterval: 15);
        var plan = ChartLayout.Plan(chart, points);
        Check(plan.OfType<ChartStroke>().Count(stroke => stroke.Color == new RgbColor(218, 225, 234)) == 3,
            $"{kind} should place exact 35, 50, 65 interior grid ticks, not automatic quarters.");
        if (kind == ChartKind.Column)
        {
            var bars = plan.OfType<ChartBar>().ToArray();
            var height = 180 - 9 - 7;
            Check(bars.Length == 2 && Math.Abs(bars[0].Height - height / 6.0) < .01 &&
                Math.Abs(bars[1].Height - height * 2 / 3.0) < .01,
                "Column scale must be based on (value-min)/(max-min), not on data maximum.");
        }
        if (kind is ChartKind.Column or ChartKind.Line or ChartKind.Scatter)
            Check(plan.OfType<ChartCaption>().Any(c => c.Text == "80") &&
                plan.OfType<ChartCaption>().Any(c => c.Text == "20"),
                "Configured value-axis endpoints must be shown.");
        var baseline = chart with { AxisMinimum = null, AxisMaximum = null, AxisInterval = null, GridLines = false };
        Check(ChartLayout.Plan(baseline, points).Count > 0, "Automatic axis fallback broke old charts.");
    }
    var groupData = new ChartSeriesData(["A", "B"], [
        new ChartSeries("North", [30, 60]), new ChartSeries("South", [40, 70])]);
    foreach (var kind in new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line, ChartKind.Area, ChartKind.StepLine })
    {
        var chart = new ChartField("Sales", new FieldBounds(0, 0, 480, 175), kind,
            ShowLegend: false, GridLines: true, AxisMinimum: 20, AxisMaximum: 80, AxisInterval: 15);
        var plan = ChartLayout.Plan(chart, groupData);
        Check(plan.OfType<ChartStroke>().Count(stroke => stroke.Color == new RgbColor(218, 225, 234)) == 3,
            $"{kind} multi-series tick alignment was lost.");
    }
    var def = ChartsDefinition(ChartKind.Line);
    var old = (ChartField)def.Sections[0].Fields[0];
    var changed = def with { Sections = [def.Sections[0] with { Fields = [old with {
        AxisMinimum = 0, AxisMaximum = 100, AxisInterval = 10 }] }] };
    var json = DefinitionJson.ToJson(changed);
    var parsed = (ChartField)DefinitionJson.FromJson(json).Sections[0].Fields[0];
    Check(parsed.AxisMinimum == 0 && parsed.AxisMaximum == 100 && parsed.AxisInterval == 10,
        "Explicit axis limits lost in JSON roundtrip.");
    var legacy = (ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(def)).Sections[0].Fields[0];
    Check(legacy.AxisMinimum is null && legacy.AxisMaximum is null && legacy.AxisInterval is null,
        "Old reports must retain automatic scaling.");
    var report = New(changed);
    report.SetValue("Chart", "Sales", Revenue());
    report.PrintSection("Chart");
    Check(PdfWriter.ToBytes(report.Finish()).Length > 900,
        "Configured explicit scale did not flow to native PDF.");
}

static void HistoricalChartAlignment()
{
    var points = new ChartData([new("North", 20), new("South", 65)]);
    var baseChart = new ChartField("C", new(0, 0, 480, 180), ChartKind.Bar,
        ShowLegend: false, GridLines: true, Appearance3D: true,
        AxisMinimum: 0, AxisMaximum: 100, AxisInterval: 20);
    var groups = new ChartSeriesData(["North", "South"], [
        new ChartSeries("A", [20, 65], new RgbColor(40, 90, 130), "North group"),
        new ChartSeries("B", [35, 75], new RgbColor(200, 90, 30), "South group")]);
    static string Shapes(IEnumerable<ChartPrimitive> shapes) => string.Join("|", shapes.Select(s => s switch
    {
        ChartBar b => $"B:{b.X:0.###},{b.Y:0.###},{b.Width:0.###},{b.Height:0.###}:{b.Color.ToHex()}",
        ChartStroke l => $"L:{l.X1:0.###},{l.Y1:0.###},{l.X2:0.###},{l.Y2:0.###}:{l.Color.ToHex()}",
        ChartCaption c => $"C:{c.Text}:{c.X:0.###}:{c.BaselineY:0.###}",
        ChartSector sc => $"S:{sc.Vertices.Count}:{sc.Color.ToHex()}",
        _ => s.GetType().Name
    }));
    var vertical = baseChart with { Alignment = ChartAlignment.Vertical };
    var column = baseChart with { Kind = ChartKind.Column };
    var horizontal = column with { Alignment = ChartAlignment.Horizontal };
    Check(Shapes(ChartLayout.Plan(vertical, points)) == Shapes(ChartLayout.Plan(column, points)),
        "Legacy vertical alignment must delegate to the existing Column plot (including grid, axis and 3D).");
    Check(Shapes(ChartLayout.Plan(horizontal, points)) == Shapes(ChartLayout.Plan(baseChart, points)),
        "Legacy horizontal alignment must delegate to the existing Bar plot.");
    Check(Shapes(ChartLayout.Plan(vertical, groups)) == Shapes(ChartLayout.Plan(column, groups)) &&
          Shapes(ChartLayout.Plan(horizontal, groups)) == Shapes(ChartLayout.Plan(baseChart, groups)),
        "Named series must retain colors, captions and orientation.");
    var def = ChartsDefinition(ChartKind.Bar);
    var original = (ChartField)def.Sections[0].Fields[0];
    var changed = def with { Sections = [def.Sections[0] with { Fields = [original with {
        Alignment = ChartAlignment.Vertical }] }] };
    var roundtrip = (ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(changed)).Sections[0].Fields[0];
    Check(roundtrip.Alignment == ChartAlignment.Vertical, "JSON lost chart alignment.");
    Check(((ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(def)).Sections[0].Fields[0]).Alignment is null,
        "Old definitions must preserve type-based orientation.");
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(changed with {
        Sections = [changed.Sections[0] with { Fields = [original with {
            Kind = ChartKind.Line, Alignment = ChartAlignment.Horizontal }] }] }));
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(changed with {
        Sections = [changed.Sections[0] with { Fields = [original with {
            Alignment = (ChartAlignment)7 }] }] }));
    Throws<ArgumentException>(() => ChartLayout.Plan(original with { Kind = ChartKind.Pie,
        Alignment = ChartAlignment.Horizontal }, points));
    Throws<ArgumentException>(() => ChartLayout.Plan(original with { Alignment = (ChartAlignment)7 }, groups));
}

static void HistoricalSignedQuadrants()
{
    var chart = new ChartField("C", new(0, 0, 440, 220), ChartKind.Column,
        GridLines: true, Quadrant: ChartQuadrant.Automatic);
    var data = new ChartData([new("Debit", -40), new("Credit", 60)], allowSigned: true);
    var shapes = ChartLayout.Plan(chart, data);
    var axisLines = shapes.OfType<ChartStroke>().Where(l => l.Color == new RgbColor(95,108,125)).ToArray();
    Check(axisLines.Length >= 2 && axisLines.Any(l => l.Y1 == l.Y2 && l.Y1 > 20 && l.Y1 < 180),
        "Signed column baseline must cross inside the plot, not at the bottom.");
    Check(shapes.OfType<ChartBar>().Any(b => b.Y < axisLines.First(l => l.Y1 == l.Y2).Y1) &&
          shapes.OfType<ChartBar>().Any(b => b.Y > axisLines.First(l => l.Y1 == l.Y2).Y1 - 1),
        "Positive and negative columns must extend on opposite sides of the zero line.");
    var original = chart with { Quadrant = null, GridLines = false };
    var standard = new ChartData([new("Debit", 40), new("Credit", 60)]);
    var before = ChartLayout.Plan(original, standard);
    Check(before.SequenceEqual(ChartLayout.Plan(original with { Quadrant = null }, standard)),
        "Original positive-only geometry must remain untouched.");
    var signedBar = ChartLayout.Plan(chart with { Kind = ChartKind.Bar }, data);
    Check(signedBar.OfType<ChartBar>().Count() == 2, "Negative bars must not disappear.");
    var groups = new ChartSeriesData(["Jan", "Feb"], [
        new ChartSeries("net", [-12, 36], new RgbColor(30, 90, 160), "Net"),
        new ChartSeries("gross", [25, -8], new RgbColor(140, 70, 30), "Gross")], allowSigned: true);
    var multi = ChartLayout.Plan(chart with { Kind = ChartKind.Line }, groups);
    Check(multi.OfType<ChartStroke>().Any(x => x.Color == new RgbColor(30, 90, 160)) &&
          multi.OfType<ChartStroke>().Any(x => x.Color == new RgbColor(140, 70, 30)),
          "Signed named groups must preserve both series colors.");
    var scatter = ChartLayout.Plan(chart with { Kind = ChartKind.Scatter },
        new ChartData([new("Q4", -12, -15), new("Q1", 18, 24)], allowSigned: true));
    var strokes = scatter.OfType<ChartStroke>().Where(x => x.Color == new RgbColor(95, 108, 125)).ToArray();
    Check(strokes.Any(l => l.X1 == l.X2 && l.X1 > 30 && l.X1 < 420) &&
          strokes.Any(l => l.Y1 == l.Y2 && l.Y1 > 15 && l.Y1 < 190),
          "Fourth quadrant must place both axes inside the plot at zero.");
    var definition = ChartsDefinition(ChartKind.Column);
    var field = (ChartField)definition.Sections[0].Fields[0];
    var updated = definition with { Sections = [definition.Sections[0] with { Fields = [field with {
        Quadrant = ChartQuadrant.Third, AxisMinimum = -100, AxisMaximum = 100, AxisInterval = 25 }] }] };
    var parsed = (ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(updated)).Sections[0].Fields[0];
    Check(parsed.Quadrant == ChartQuadrant.Third && parsed.AxisMinimum == -100, "Signed quadrant JSON roundtrip failed.");
    Check(((ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(definition)).Sections[0].Fields[0]).Quadrant is null,
        "Old definitions must preserve an unset quadrant.");
    var exec = New(updated);
    exec.SetValue("Chart", "Sales", data); exec.PrintSection("Chart");
    Check(PdfWriter.ToBytes(exec.Finish()).Length > 850, "Signed chart cannot be emitted through PDF pipeline.");
}

static void SignedQuadrantGuards()
{
    Throws<ArgumentException>(() => new ChartData([new("A", -4)]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("G", [-2])]));
    var signed = new ChartData([new("A", -5), new("B", 10)], allowSigned: true);
    var baseChart = new ChartField("C", new(0, 0, 400, 200), ChartKind.Column);
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with { Kind = ChartKind.Pie }, signed));
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with { Quadrant = ChartQuadrant.First }, signed));
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with { Quadrant = ChartQuadrant.Second }, signed));
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with { Quadrant = (ChartQuadrant)42 }, signed));
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with { Appearance3D = true }, signed));
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with {
        Quadrant = ChartQuadrant.Third, AxisMinimum = -2, AxisMaximum = 20, AxisInterval = 2 }, signed));
    var def = ChartsDefinition(ChartKind.Column);
    var field = (ChartField)def.Sections[0].Fields[0];
    void Invalid(ChartField c) => Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(def with {
        Sections = [def.Sections[0] with { Fields = [c] }] }));
    Invalid(field with { Quadrant = (ChartQuadrant)12 });
    Invalid(field with { Kind = ChartKind.Pie, Quadrant = ChartQuadrant.Third });
    var textDef = new ReportDefinition("T", new PageSettings(), [
        new SectionDefinition("S", 80, [new TextField("T", new(0, 0, 100, 20), 10, "X")])]);
    var textJson = DefinitionJson.ToJson(textDef);
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(textJson.Replace(
        "\"chartQuadrant\": null", "\"chartQuadrant\": 3", StringComparison.Ordinal)));
}

static void LegacyChartAxisLimitsGuards()
{
    var def = ChartsDefinition(ChartKind.Line);
    var original = (ChartField)def.Sections[0].Fields[0];
    void Invalid(ChartField chart) => Throws<ArgumentException>(() =>
        ReportDefinitionValidator.Validate(def with { Sections = [def.Sections[0] with { Fields = [chart] }] }));
    Invalid(original with { AxisMinimum = 0 }); // no partial triplets
    Invalid(original with { AxisMinimum = 10, AxisMaximum = 10, AxisInterval = 1 });
    Invalid(original with { AxisMinimum = -1, AxisMaximum = 10, AxisInterval = 1 });
    Invalid(original with { AxisMinimum = 0, AxisMaximum = double.PositiveInfinity, AxisInterval = 1 });
    Invalid(original with { AxisMinimum = 0, AxisMaximum = 100, AxisInterval = 0 });
    Invalid(original with { AxisMinimum = 0, AxisMaximum = 100, AxisInterval = 1 }); // >32 ticks
    Invalid(original with { AxisMinimum = 0, AxisMaximum = 100, AxisInterval = double.NaN });
    Invalid(original with { Kind = ChartKind.Pie, AxisMinimum = 0, AxisMaximum = 100, AxisInterval = 10 });
    var chart = original with { AxisMinimum = 30, AxisMaximum = 70, AxisInterval = 10 };
    Throws<ArgumentException>(() => ChartLayout.Plan(chart,
        new ChartData([new("low", 20), new("middle", 45)])));
    Throws<ArgumentException>(() => ChartLayout.Plan(chart,
        new ChartSeriesData(["A", "B"], [new ChartSeries("First", [35, 40]),
            new ChartSeries("Second", [45, 90])])));
    var normal = DefinitionJson.ToJson(def);
    // Strict versioned schema rejects field metadata from a different type.
    var textDef = new ReportDefinition("T", new PageSettings(),
        [new SectionDefinition("S", 80, [new TextField("T", new(0, 0, 100, 20), 10, "Text")])]);
    var textJson = DefinitionJson.ToJson(textDef);
    var injected = textJson.Replace("\"chartAxisMinimum\": null", "\"chartAxisMinimum\": 0", StringComparison.Ordinal);
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(injected));
}

static void LegacyChartGroupPresentation()
{
    var fill = new RgbColor(13, 90, 140);
    var other = new RgbColor(193, 88, 42);
    var original = new List<double> { 25, 30, 40 };
    var groups = new ChartSeriesData(["Jan", "Feb", "Mar"], [
        new ChartSeries("north", original, fill, "Northern region"),
        new ChartSeries("south", [35, 45, 55], other, "Southern region")]);
    original[0] = 900; // copies must protect previously composed reports
    Check(groups.Series[0].Values[0] == 25 && groups.Series[0].FillColor == fill &&
        groups.Series[0].Caption == "Northern region", "Group snapshot lost color, caption, or data isolation.");
    foreach (var kind in new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
        ChartKind.Area, ChartKind.StepLine, ChartKind.Radar })
    {
        var chart = new ChartField("Sales", new(0, 0, 480, 180), kind, ShowLegend: true,
            Appearance3D: kind is ChartKind.Bar or ChartKind.Column or ChartKind.Line);
        var shapes = ChartLayout.Plan(chart, groups);
        Check(shapes.OfType<ChartCaption>().Any(c => c.Text == "Northern region") &&
            shapes.OfType<ChartCaption>().Any(c => c.Text == "Southern region"),
            $"{kind} chart legend must display per-group captions.");
        Check(shapes.Any(p => (p is ChartBar b && b.Color == fill) ||
            (p is ChartStroke l && l.Color == fill) || (p is ChartSector poly && poly.Color == fill)),
            $"{kind} must respect group fill color in output-neutral vector geometry.");
        Check(shapes.Any(p => (p is ChartBar b && b.Color == other) ||
            (p is ChartStroke l && l.Color == other) || (p is ChartSector poly && poly.Color == other)),
            $"{kind} must respect second group's fill color.");
    }
    var single = new ChartSeriesData(["Jan", "Feb", "Mar"], [
        new ChartSeries("north", [10, 20, 30], fill, "Northern region")]);
    var singlePlot = ChartLayout.Plan(new ChartField("Sales", new(0, 0, 480, 180), ChartKind.Column), single);
    Check(singlePlot.OfType<ChartBar>().Any(b => b.Color == fill) &&
        singlePlot.OfType<ChartCaption>().Any(c => c.Text == "Northern region"),
        "Explicit single-group style/caption should not disappear in the fallback path.");
    Throws<ArgumentException>(() => ChartLayout.Plan(new ChartField("Sales", new(0, 0, 480, 180), ChartKind.Pie), single));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"],
        [new ChartSeries("Bad", [1], fill, "Bad\nCaption")]));
}

static void LegacyChartPresentationGuards()
{
    var def = ChartsDefinition(ChartKind.Line);
    var chart = (ChartField)def.Sections[0].Fields[0];
    void Validate(ChartField changed) => ReportDefinitionValidator.Validate(def with {
        Sections = [def.Sections[0] with { Fields = [changed] }] });
    Throws<ArgumentException>(() => Validate(chart with { Title = new string('A', 81) }));
    Throws<ArgumentException>(() => Validate(chart with { XAxisLabel = "Bad\nline" }));
    Throws<ArgumentException>(() => Validate(chart with { YAxisLabel = "☃" }));
    Throws<ArgumentException>(() => Validate(chart with { Kind = ChartKind.Pie, GridLines = true }));
    Throws<ArgumentException>(() => Validate(chart with { Kind = ChartKind.Pie, XAxisLabel = "Not axis" }));
    var small = chart with { Bounds = new FieldBounds(8, 6, 120, 85), Title = "Small" };
    Throws<ArgumentException>(() => ChartLayout.Plan(small, Revenue()));
    var baseline = DefinitionJson.ToJson(def);
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(
        baseline.Replace("\"typeId\": \"chart\"", "\"typeId\": \"line\"", StringComparison.Ordinal)));
}

static void ChartGuards()
{
    var source = new List<ChartPoint> { new("A", 3), new("B", 9) };
    var snapshot = new ChartData(source); source.Clear();
    Check(snapshot.Points.Count == 2 && snapshot.Points[1].Value == 9, "Caller collection mutated chart snapshot.");
    Throws<ArgumentException>(() => new ChartData([]));
    Throws<ArgumentException>(() => new ChartData([new("A", 0)]));
    Throws<ArgumentException>(() => new ChartData([new("A", double.NaN)]));
    Throws<ArgumentException>(() => new ChartData([new("A", double.PositiveInfinity)]));
    Throws<ArgumentException>(() => new ChartData([new("A", -3)]));
    Throws<ArgumentException>(() => new ChartData([new("Bad Unicode ❤", 1)]));
    Throws<ArgumentException>(() => new ChartData(Enumerable.Range(0, 17).Select(i => new ChartPoint("A" + i, 3))));
}
static void ChartBars()
{
    var execution = New(ChartsDefinition(ChartKind.Bar));
    execution.SetValue("Chart", "Sales", Revenue()); execution.PrintSection("Chart");
    var report = execution.Finish();
    var bars = report.Pages.SelectMany(p => p.Operations).OfType<DrawFilledRectangle>().ToArray();
    Check(bars.Length == 3 && bars.All(b => b.Width > 0 && b.Width < 490 && b.X >= 10), "Wrong bar chart shapes.");
    Check(Text(report).Any(s => s == "Software") && Text(report).Any(s => s == "60"), "Missing chart labels.");
}
static void ChartPies()
{
    var execution = New(ChartsDefinition(ChartKind.Pie));
    execution.SetValue("Chart", "Sales", Revenue()); execution.PrintSection("Chart");
    var report = execution.Finish();
    var sectors = report.Pages.SelectMany(p => p.Operations).OfType<DrawFilledPolygon>().ToArray();
    Check(sectors.Length == 3 && sectors.All(p => p.Vertices.Count >= 3), "Missing pie sectors.");
    Check(Text(report).Any(s => s.Contains("%", StringComparison.Ordinal)), "Missing percentage legend.");
}
static void ChartPdf()
{
    var report = SampleCatalog.All.Single(s => s.Id == "charts").Run();
    var pdf = Encoding.Latin1.GetString(PdfWriter.ToBytes(report));
    Check(report.Pages.Sum(p => p.Operations.OfType<DrawFilledPolygon>().Count()) >= 4,
        "Gallery sample omitted pie slices.");
    Check(pdf.Contains(" rg ") && pdf.Contains(" re f Q") && pdf.Contains("h f Q") &&
        !pdf.Contains("/Subtype /Image") && !pdf.Contains(".emf", StringComparison.OrdinalIgnoreCase),
        "Charts must render as native PDF vector paths, not raster images/EMF.");
}
static void ChartUnassigned()
{
    var execution = New(ChartsDefinition(ChartKind.Bar));
    execution.PrintSection("Chart");
    Check(execution.Finish().Pages[0].Operations.Count == 0, "Unassigned chart invented data.");
}
static void ChartInvalid()
{
    var execution = New(ChartsDefinition(ChartKind.Bar));
    execution.SetValue("Chart", "Sales", "not a chart");
    Throws<ArgumentException>(() => execution.PrintSection("Chart"));
    var d = ChartsDefinition(ChartKind.Pie);
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(d with { Sections = [
        d.Sections[0] with { Fields = [new ChartField("C", new(0, 0, 119, 100))] }] }));
}


static void BackgroundPageBreak()
{
    var field = new TextField("Memo", new(5, 0, 230, 76), 12,
        "First second third fourth fifth sixth seventh", BackColor: new RgbColor(200, 220, 250));
    var definition = new ReportDefinition("Page clipped background", new PageSettings(300, 160, 10, 10, 10, 10), [
        new SectionDefinition("Before", 95, [new TextField("Header", new(0,0,210,22), 10,"Ahead")]),
        new SectionDefinition("Memo", 76, [field], Expandable: true)
    ]);
    var execution = New(definition);
    execution.PrintSection("Before"); execution.PrintSection("Memo");
    var report = execution.Finish();
    Check(report.Pages.Count == 2, "Expected background to continue onto second page.");
    var first = report.Pages[0].Operations.OfType<DrawFilledRectangle>().Single();
    var second = report.Pages[1].Operations.OfType<DrawFilledRectangle>().Single();
    Check(first.Height > 0 && second.Height > 0 && Math.Abs(first.Height + second.Height - 76) < .001,
        "Colored section background was lost, duplicated, or changed in page composition.");
    Check(first.Y + first.Height <= 150.001 && second.Y >= 9.999,
        "Page clipping painted outside printable margins.");
    var pdf = PdfWriter.ToBytes(report);
    Check(pdf.Length > 1000 && Encoding.Latin1.GetString(pdf).Contains(" rg "),
        "Clipped background must remain a PDF vector fill.");
}
static void BackgroundTextExpansion()
{
    var field = new TextField("Memo", new(4, 3, 170, 12), 10,
        "one\ntwo\nthree\nfour", BackColor: RgbColor.ParseHex("#E2E8F0"));
    var definition = new ReportDefinition("Multi-line color", new PageSettings(), [
        new SectionDefinition("Memo", 15, [field], Expandable: true)
    ]);
    var execution = New(definition); execution.PrintSection("Memo");
    var report = execution.Finish();
    var fill = report.Pages[0].Operations.OfType<DrawFilledRectangle>().Single();
    Check(Math.Abs(fill.Height - 50) < .001, "BackColor did not cover all four lines.");
    var last = report.Pages[0].Operations.OfType<DrawText>().Last();
    Check(fill.Y + fill.Height > last.BaselineY, "The fill stops before the final text baseline.");
}
static void VectorBoundaryClipping()
{
    var fill = new DrawFilledRectangle(3, 50, 30, 100, new RgbColor(2, 4, 8));
    var a = PageSliceClipper.Fill(fill, 80, 120)!;
    Check(a.Y == 80 && a.Height == 40 && a.Color == fill.Color, "Rectangle clip differs from strip intersection.");
    var line = PageSliceClipper.Line(new DrawLine(1, 20, 101, 120), 40, 60)!;
    Check(Math.Abs(line.X1 - 21) < .001 && Math.Abs(line.Y1 - 40) < .001 &&
        Math.Abs(line.X2 - 41) < .001 && Math.Abs(line.Y2 - 60) < .001,
        "Diagonal edge clipping is incorrect.");
    var polygon = PageSliceClipper.Polygon(new DrawFilledPolygon([
        new VectorPoint(0, 0), new VectorPoint(100, 0), new VectorPoint(100, 100), new VectorPoint(0, 100)
    ], new RgbColor(1, 2, 3)), 40, 60)!;
    Check(polygon.Vertices.Count >= 4 && polygon.Vertices.All(p => p.Y >= 39.999 && p.Y <= 60.001),
        "Polygon clip escaped page fragment.");
}
static void ExpandedChartTypes()
{
    foreach (var kind in Enum.GetValues<ChartKind>())
    {
        var values = kind == ChartKind.Scatter
            ? new ChartData([new("A", 4, -2), new("B", 8, .5), new("C", 2, 3)])
            : Revenue();
        var execution = New(ChartsDefinition(kind));
        execution.SetValue("Chart", "Sales", values);
        execution.PrintSection("Chart");
        var result = execution.Finish();
        var operations = result.Pages.SelectMany(p => p.Operations).ToArray();
        Check(operations.Length >= 3, $"{kind} emitted no chart geometry.");
        Check(operations.Any(o => o is DrawFilledRectangle or DrawFilledPolygon or DrawLine),
            $"{kind} emitted no vector chart geometry.");
        Check(!operations.SelectMany(o => o is DrawFilledPolygon polygon
            ? polygon.Vertices.Select(v => v.Y) : Array.Empty<double>()).Any(y => !double.IsFinite(y)),
            $"{kind} emitted invalid polygon geometry.");
        Check(PdfWriter.ToBytes(result).Length > 1000, $"{kind} failed PDF export.");
    }
}
static void ScatterGuard()
{
    var execution = New(ChartsDefinition(ChartKind.Scatter));
    execution.SetValue("Chart", "Sales", Revenue());
    Throws<ArgumentException>(() => execution.PrintSection("Chart"));
    Throws<ArgumentException>(() => new ChartData([new("A", 10, double.NaN)]));
    Throws<ArgumentException>(() => new ChartData([new("A", 10, double.PositiveInfinity)]));
}

static void AtomicFileWrites()
{
    var directory = Path.Combine(Path.GetTempPath(), "vr-atomic-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var filename = Path.Combine(directory, "report.vr.json");
        File.WriteAllText(filename, new string('x', 1000));
        LocalAtomicFile.WriteBytesAsync(filename, Encoding.ASCII.GetBytes("short"))
            .GetAwaiter().GetResult();
        Check(File.ReadAllText(filename) == "short", "Atomic file replacement left trailing original bytes.");
        try
        {
            LocalAtomicFile.WriteAsync(filename, async stream =>
            {
                await stream.WriteAsync(Encoding.ASCII.GetBytes("partial"));
                throw new IOException("Simulated failed serialization");
            }).GetAwaiter().GetResult();
            throw new Exception("Expected simulated failure.");
        }
        catch (IOException) { }
        Check(File.ReadAllText(filename) == "short", "Failed write corrupted original file.");
        Check(Directory.GetFiles(directory).Length == 1, "Temporary file left after failed write.");
    }
    finally { Directory.Delete(directory, recursive: true); }
}

static void ExternalReportEditConflict()
{
    var folder = Path.Combine(Path.GetTempPath(), "vr-external-edit-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        var path = Path.Combine(folder, "report.vr.json");
        var original = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("ORIGINAL")).ToArray();
        File.WriteAllBytes(path, original);
        var fingerprint = LocalAtomicFile.ReadSha256Async(path).GetAwaiter().GetResult();
        Check(fingerprint.SequenceEqual(System.Security.Cryptography.SHA256.HashData(original)),
            "The fingerprint must represent exact disk bytes, including BOM.");

        var saved = Encoding.UTF8.GetBytes("SAVED");
        LocalAtomicFile.WriteBytesIfUnchangedAsync(path, saved, fingerprint).GetAwaiter().GetResult();
        Check(File.ReadAllBytes(path).SequenceEqual(saved), "Unchanged destination was not updated.");

        File.WriteAllText(path, "EXTERNAL EDIT");
        Throws<IOException>(() => LocalAtomicFile.WriteBytesIfUnchangedAsync(path,
            Encoding.UTF8.GetBytes("WOULD OVERWRITE"), System.Security.Cryptography.SHA256.HashData(saved))
            .GetAwaiter().GetResult());
        Check(File.ReadAllText(path) == "EXTERNAL EDIT", "External edit was lost during conflicting save.");
        Check(Directory.GetFiles(folder).Length == 1, "Conflicted save leaked a sibling temporary file.");

        File.Delete(path);
        Throws<IOException>(() => LocalAtomicFile.WriteBytesIfUnchangedAsync(path,
            Encoding.UTF8.GetBytes("WOULD RECREATE"), System.Security.Cryptography.SHA256.HashData(saved))
            .GetAwaiter().GetResult());
        Check(Directory.GetFiles(folder).Length == 0, "Deleted destination was silently recreated or a temporary file remained.");
        Throws<ArgumentException>(() => LocalAtomicFile.WriteBytesIfUnchangedAsync(path,
            Encoding.UTF8.GetBytes("invalid fingerprint"), new byte[3]).GetAwaiter().GetResult());
    }
    finally { Directory.Delete(folder, recursive: true); }
}

static void AtomicCancellation()
{
    var directory = Path.Combine(Path.GetTempPath(), "vr-cancel-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var path = Path.Combine(directory, "saved.vr.json");
        File.WriteAllText(path, "ORIGINAL");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var invoked = false;
        Throws<OperationCanceledException>(() => LocalAtomicFile.WriteAsync(path, _ =>
        {
            invoked = true;
            return Task.CompletedTask;
        }, canceled.Token).GetAwaiter().GetResult());
        Check(!invoked && File.ReadAllText(path) == "ORIGINAL", "Pre-canceled write started or changed file.");
        using var during = new CancellationTokenSource();
        Throws<OperationCanceledException>(() => LocalAtomicFile.WriteAsync(path, async stream =>
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("INCOMPLETE"));
            during.Cancel();
        }, during.Token).GetAwaiter().GetResult());
        Check(File.ReadAllText(path) == "ORIGINAL", "Canceled write replaced original file.");
        Check(Directory.GetFiles(directory).Length == 1, "Canceled write left temporary files.");
        Throws<IOException>(() => LocalAtomicFile.WriteAsync(Path.Combine(directory, "new.vr.json"), async stream =>
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("INCOMPLETE"));
            throw new IOException("Injected write failure before create");
        }).GetAwaiter().GetResult());
        Check(!File.Exists(Path.Combine(directory, "new.vr.json")) && Directory.GetFiles(directory).Length == 1,
            "Failed new-document write created partial output.");
    }
    finally { Directory.Delete(directory, recursive: true); }
}

static void AtomicInvalidDestination()
{
    var directory = Path.Combine(Path.GetTempPath(), "vr-invalid-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var protectedPath = Path.Combine(directory, "existing.vr.json");
        File.WriteAllText(protectedPath, "SAVED");
        Throws<DirectoryNotFoundException>(() => LocalAtomicFile.WriteBytesAsync(
            Path.Combine(directory, "missing", "report.json"), Encoding.ASCII.GetBytes("WRONG"))
            .GetAwaiter().GetResult());
        Check(File.ReadAllText(protectedPath) == "SAVED", "Unrelated file damaged by missing parent.");
        var targetDirectory = Path.Combine(directory, "target.json");
        Directory.CreateDirectory(targetDirectory);
        var rejectedDirectoryTarget = false;
        try { LocalAtomicFile.WriteBytesAsync(targetDirectory, Encoding.ASCII.GetBytes("WRONG"))
                .GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { rejectedDirectoryTarget = true; }
        Check(rejectedDirectoryTarget, "Destination directory was treated as a regular file.");
        Check(Directory.GetFiles(directory).Length == 1 && Directory.GetDirectories(directory).Length == 1,
            "Failed rename polluted source folder or mutated target directory.");
    }
    finally { Directory.Delete(directory, recursive: true); }
}

static void SeriesLegendToggle()
{
    var data = MultipleRevenue();
    foreach (var kind in new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
        ChartKind.Area, ChartKind.StepLine, ChartKind.Radar })
    {
        var baseChart = new ChartField("Series", new FieldBounds(0, 0, 485, 175), kind);
        var on = ChartLayout.Plan(baseChart with { ShowLegend = true }, data);
        var off = ChartLayout.Plan(baseChart with { ShowLegend = false }, data);
        Check(on.OfType<ChartCaption>().Any(x => x.Text == "Services"), $"{kind} legend-on lost series labels.");
        Check(!off.OfType<ChartCaption>().Any(x => x.Text == "Services" || x.Text == "Software" || x.Text == "Support"),
            $"{kind} leaked series legend when disabled.");
        Check(off.OfType<ChartCaption>().Any(x => x.Text == "Q1"),
            $"{kind} lost category captions when legend was hidden.");
        if (kind != ChartKind.Radar)
        {
            var onRight = on.OfType<ChartStroke>().Where(l => l.Color == new RgbColor(95, 108, 125))
                .Max(l => Math.Max(l.X1, l.X2));
            var offRight = off.OfType<ChartStroke>().Where(l => l.Color == new RgbColor(95, 108, 125))
                .Max(l => Math.Max(l.X1, l.X2));
            Check(offRight > onRight + 90, $"{kind} did not reuse legend space when hidden.");
        }
    }
}

static void FontFamilyJson()
{
    var d = Definition();
    var updated = d with { Sections = d.Sections.Select((section, index) => index == 0
        ? section with { Fields = section.Fields.Select(f => f is TextField t
            ? (IReportField)(t with { FontFamily = StandardFontFamily.Times, Bold = true,
                Italic = true, Justification = TextJustification.Right }) : f).ToArray() } : section).ToArray() };
    var json = DefinitionJson.ToJson(updated);
    Check(json.Contains("\"fontFamily\": 1", StringComparison.Ordinal), "Font family is missing in serialized definition.");
    var decoded = DefinitionJson.FromJson(json);
    var text = (TextField)decoded.Sections[0].Fields[0];
    Check(text.FontFamily == StandardFontFamily.Times && text.Bold && text.Italic &&
        text.Justification == TextJustification.Right, "Text font style lost in round-trip.");
    // Historical files without a font-family member retain Helvetica semantics.
    var oldJson = System.Text.RegularExpressions.Regex.Replace(DefinitionJson.ToJson(Definition()),
        @",\s*""fontFamily"": 0", string.Empty);
    Check(!oldJson.Contains("\"fontFamily\": 0", StringComparison.Ordinal),
        "Compatibility fixture failed to remove the font family member.");
    var old = DefinitionJson.FromJson(oldJson);
    Check(((TextField)old.Sections[0].Fields[0]).FontFamily == StandardFontFamily.Helvetica,
        "Historical definition failed to default to Helvetica.");
}
static void FontFamilyMetrics()
{
    var h = StandardPdfFontMetrics.Width("banana", 12, family: StandardFontFamily.Helvetica);
    var t = StandardPdfFontMetrics.Width("banana", 12, family: StandardFontFamily.Times);
    var c = StandardPdfFontMetrics.Width("banana", 12, family: StandardFontFamily.Courier);
    Check(Math.Abs(h - t) > 0.01 && Math.Abs(t - c) > 0.01, "Typeface metrics not differentiated.");
    Check(Math.Abs(c - 43.2) < 0.001, "Courier should be fixed-width 600/1000 em per glyph.");
    var field = new TextField("Value", new FieldBounds(0, 0, 200, 20), 12, "WWW",
        FontFamily: StandardFontFamily.Times);
    var r = StyledReport(field);
    Check(r.Pages[0].Operations.OfType<DrawText>().Single().FontFamily == StandardFontFamily.Times,
        "Typeface not preserved through report composition.");
}
static void FontFamilyPdf()
{
    var fields = new IReportField[]
    {
        new TextField("Title", new FieldBounds(0, 0, 190, 18), 12, "Times!", FontFamily: StandardFontFamily.Times),
        new TextField("Bold", new FieldBounds(0, 25, 190, 18), 12, "Times Bold", Bold: true, FontFamily: StandardFontFamily.Times),
        new TextField("Mono", new FieldBounds(0, 50, 190, 18), 12, "COURIER", FontFamily: StandardFontFamily.Courier),
        new TextField("MonoItalic", new FieldBounds(0, 75, 190, 18), 12, "Courier Italic", Italic: true,
            FontFamily: StandardFontFamily.Courier)
    };
    var d = new ReportDefinition("Fonts", new PageSettings(), [new SectionDefinition("Detail", 120, fields)]);
    var r = New(d); r.PrintSection("Detail");
    var pdf = Encoding.ASCII.GetString(PdfWriter.ToBytes(r.Finish()));
    Check(pdf.Contains("/BaseFont /Times-Roman") && pdf.Contains("/BaseFont /Times-Bold") &&
        pdf.Contains("/BaseFont /Courier") && pdf.Contains("BT /F5 ") && pdf.Contains("BT /F6 ") &&
        pdf.Contains("BT /F9 ") && pdf.Contains("BT /F11 "), "Standard PDF font resource selection failed.");
}
static void FontFamilyValidation()
{
    var d = Definition();
    var bad = d with { Sections = [d.Sections[0] with { Fields = [new TextField("Name", new(0,0,150,17),
        10, "Bad", FontFamily: (StandardFontFamily)99)] }] };
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(bad));
    var good = DefinitionJson.ToJson(d);
    // No schema-contract widening: non-text fields cannot smuggle typography properties.
    var line = new ReportDefinition("Lines", new PageSettings(),
        [new SectionDefinition("Detail", 30, [new LineField("Line", new(0,0,50,0))])]);
    var lineJson = DefinitionJson.ToJson(line);
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(lineJson.Replace("\"fontFamily\": null", "\"fontFamily\": 2", StringComparison.Ordinal)));
}


static void InstalledFontJson()
{
    var d = Definition();
    var original = (TextField)d.Sections[0].Fields[0];
    var definition = d with { Sections = [d.Sections[0] with {
        Fields = [original with { FontName = "Segoe UI", FontFamily = StandardFontFamily.Helvetica }] }] };
    var json = DefinitionJson.ToJson(definition);
    Check(json.Contains("\"fontName\": \"Segoe UI\"", StringComparison.Ordinal), "Installed family name was not persisted.");
    var decoded = DefinitionJson.FromJson(json);
    Check(((TextField)decoded.Sections[0].Fields[0]).FontName == "Segoe UI", "Installed font name did not round-trip.");
    Check(((TextField)DefinitionJson.FromJson(DefinitionJson.ToJson(d)).Sections[0].Fields[0]).FontName is null,
        "Legacy text font name must default to null.");
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(definition with {
        Sections = [definition.Sections[0] with { Fields = [original with { FontName = "  " }] }] }));
    var line = new ReportDefinition("Lines", new PageSettings(),
        [new SectionDefinition("Detail", 25, [new LineField("Rule", new(0, 0, 80, 0))])]);
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(DefinitionJson.ToJson(line)
        .Replace("\"fontName\": null", "\"fontName\": \"Segoe UI\"", StringComparison.Ordinal)));
}

static void InstalledFontBackendGuard()
{
    var text = new TextField("Title", new FieldBounds(0, 0, 220, 24), 14, "Installed face",
        FontName: "Segoe UI");
    var d = new ReportDefinition("Font guard", new PageSettings(),
        [new SectionDefinition("Header", 30, [text])]);
    var execution = new ReportExecution(d, FieldHandlerRegistry.BuiltIn());
    Throws<NotSupportedException>(() => execution.PrintSection("Header"));
    using var output = new MemoryStream();
    Throws<NotSupportedException>(() => PdfWriter.Write(new ComposedReport([
        new ComposedPage(612, 792, [new DrawText("Installed face", 10, 20, 12, FontName: "Segoe UI")])
    ]), output));
    Check(output.Length == 0, "Direct PDF backend emitted a substituted installed font.");
}

static void ForegroundHex()
{
    var c = RgbColor.ParseHex("#1d4ED8");
    Check(c == new RgbColor(29, 78, 216) && c.ToHex() == "#1D4ED8", "Incorrect RGB parse/format.");
    foreach (var invalid in new string?[] { null, "#ABC", "#FF00GG", "FF1122", "#0000000", "" })
    {
        Check(!RgbColor.TryParseHex(invalid, out _), "Invalid hex accepted.");
        Throws<FormatException>(() => RgbColor.ParseHex(invalid));
    }
}
static void ForegroundJson()
{
    var field = new TextField("Color", new(0, 0, 150, 19), 12, "Hello", ForeColor: new RgbColor(12, 34, 56));
    var json = DefinitionJson.ToJson(StyledDefinition(field));
    Check(json.Contains("\"foreColor\"", StringComparison.Ordinal), "Foreground metadata missing.");
    var restored = (TextField)DefinitionJson.FromJson(json).Sections[0].Fields[0];
    Check(restored.ForeColor == field.ForeColor, "Foreground round-trip changed color.");
    // Use a structural edit to represent previous JSON versions without a ForeColor member.
    var root = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
    var text = root["sections"]![0]!["fields"]![0]!.AsObject();
    text.Remove("foreColor");
    var legacy = (TextField)DefinitionJson.FromJson(root.ToJsonString()).Sections[0].Fields[0];
    Check(legacy.ForeColor == RgbColor.Black, "Old definitions must default to black.");
}
static void ForegroundPdf()
{
    var c = new RgbColor(29, 78, 216);
    var t = new TextField("Color", new(0, 0, 150, 20), 12, "Blue", Underline: true, ForeColor: c);
    var report = StyledReport(t);
    var text = report.Pages[0].Operations.OfType<DrawText>().Single();
    var underline = report.Pages[0].Operations.OfType<DrawLine>().Single();
    Check(text.ForeColor == c && underline.Color == c, "Text and underline color mismatch.");
    var pdf = Encoding.ASCII.GetString(PdfWriter.ToBytes(report));
    Check(pdf.Contains("0.1137 0.3059 0.8471 rg BT", StringComparison.Ordinal), "Direct PDF colored text op missing.");
    Check(pdf.Contains("0.1137 0.3059 0.8471 RG", StringComparison.Ordinal), "Direct PDF colored underline op missing.");
    var plain = StyledReport(t with { ForeColor = RgbColor.Black });
    Check(plain.Pages[0].Operations.OfType<DrawText>().Single().ForeColor == RgbColor.Black,
        "Black must remain default.");
}
static void ForegroundNonText()
{
    var line = new ReportDefinition("Lines", new PageSettings(),
        [new SectionDefinition("Detail", 30, [new LineField("Rule", new(0, 0, 60, 0))])]);
    var root = System.Text.Json.Nodes.JsonNode.Parse(DefinitionJson.ToJson(line))!.AsObject();
    root["sections"]![0]!["fields"]![0]!["foreColor"] = new System.Text.Json.Nodes.JsonObject
    {
        ["r"] = 10, ["g"] = 20, ["b"] = 30
    };
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(root.ToJsonString()));
}


static ReportDefinition FieldColorsDefinition() => new("Color appearance", new PageSettings(612, 792),
    [new SectionDefinition("Detail", 58,
    [new TextField("Title", new FieldBounds(8, 4, 170, 22), 12, "Text background",
        BackColor: new RgbColor(255, 245, 180)),
     new RectangleField("Banner", new FieldBounds(200, 5, 95, 27), new RgbColor(70, 140, 220)),
     new LineField("Divider", new FieldBounds(8, 43, 285, 0), new RgbColor(130, 36, 115))])]);
static void FieldColorsJson()
{
    var original = FieldColorsDefinition();
    var json = DefinitionJson.ToJson(original);
    var recovered = DefinitionJson.FromJson(json).Sections[0].Fields;
    Check(((TextField)recovered[0]).BackColor == new RgbColor(255,245,180), "Text fill lost.");
    Check(((RectangleField)recovered[1]).BackColor == new RgbColor(70,140,220), "Rectangle fill lost.");
    Check(((LineField)recovered[2]).StrokeColor == new RgbColor(130,36,115), "Line stroke lost.");
    var remove = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
    foreach (var field in remove["sections"]![0]!["fields"]!.AsArray())
    {
        var obj = field!.AsObject(); obj.Remove("backColor"); obj.Remove("strokeColor");
    }
    var oldFields = DefinitionJson.FromJson(remove.ToJsonString()).Sections[0].Fields;
    Check(((TextField)oldFields[0]).BackColor is null && ((RectangleField)oldFields[1]).BackColor is null &&
        ((LineField)oldFields[2]).StrokeColor == RgbColor.Black, "Older definitions must retain transparent/black appearance.");
}
static void FieldColorsDefaults()
{
    var d = FieldColorsDefinition();
    var root = System.Text.Json.Nodes.JsonNode.Parse(DefinitionJson.ToJson(d))!.AsObject();
    var fields = root["sections"]![0]!["fields"]!.AsArray();
    fields[2]!["backColor"] = new System.Text.Json.Nodes.JsonObject { ["r"] = 5, ["g"] = 6, ["b"] = 7 };
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(root.ToJsonString()));
    fields[2]!.AsObject().Remove("backColor");
    fields[0]!["strokeColor"] = new System.Text.Json.Nodes.JsonObject { ["r"] = 5, ["g"] = 6, ["b"] = 7 };
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(root.ToJsonString()));
}
static void FieldColorsPdf()
{
    var d = FieldColorsDefinition();
    var execution = New(d); execution.PrintSection("Detail");
    var report = execution.Finish();
    var ops = report.Pages[0].Operations.ToArray();
    Check(ops[0] is DrawFilledRectangle { Color: { R: 255, G: 245, B: 180 } } &&
        ops[1] is DrawText, "Text background must be painted before text.");
    Check(ops[2] is DrawFilledRectangle { Color: { R: 70, G: 140, B: 220 } } &&
        ops[3] is DrawRectangle, "Rectangle fill must be painted before outline.");
    Check(ops[4] is DrawLine { Color: { R: 130, G: 36, B: 115 } }, "Colored stroke did not compose.");
    var pdfBytes = PdfWriter.ToBytes(report);
    var pdfPath = Environment.GetEnvironmentVariable("VR_FIELD_COLOR_PDF_OUTPUT");
    if (!string.IsNullOrWhiteSpace(pdfPath)) File.WriteAllBytes(pdfPath, pdfBytes);
    var pdf = Encoding.ASCII.GetString(pdfBytes);
    Check(pdf.Contains("1 0.9608 0.7059 rg", StringComparison.Ordinal) &&
        pdf.Contains("0.2745 0.549 0.8627 rg", StringComparison.Ordinal) &&
        pdf.Contains("0.5098 0.1412 0.451 RG", StringComparison.Ordinal), "Direct PDF color commands missing.");
    var original = new TextField("Plain", new FieldBounds(0,0,100,20), 11, "plain");
    Check(!StyledReport(original).Pages[0].Operations.OfType<DrawFilledRectangle>().Any(), "Transparent default painted a fill.");
}

static void PicturePageBreak()
{
    var image = SampleCatalog.GetSampleImage("demo-portrait") ?? throw new Exception("Missing embedded fixture.");
    var section = new SectionDefinition("Detail", 135,
        [new PictureField("Photo", new FieldBounds(0, 68, 120, 60), PictureFit.Stretch)],
        Expandable: true);
    var definition = new ReportDefinition("Image clipping", new PageSettings(300, 110, 10, 10, 10, 10), [section]);
    var report = New(definition);
    report.SetValue("Detail", "Photo", image);
    report.PrintSection("Detail");
    var result = report.Finish();
    var pictures = result.Pages.SelectMany(page => page.Operations.OfType<DrawPicture>()).ToArray();
    Check(result.Pages.Count == 2 && pictures.Length == 2, "Image split did not create exactly two page fragments.");
    Check(pictures.All(p => p.Width == 120 && p.Height == 60 && p.ClipHeight is > 0 && p.ClipY.HasValue),
        "Clipped image must keep its original full-size destination dimensions.");
    Check(Math.Abs(pictures.Sum(p => p.ClipHeight!.Value) - 60) < .001,
        "Page fragments did not cover all picture pixels.");
    Check(pictures[1].Y < pictures[1].ClipY, "Second fragment should translate original image behind its clipping viewport.");
    var pdf = PdfWriter.ToBytes(result);
    Check(Encoding.Latin1.GetString(pdf).Split(" re W n ", StringSplitOptions.None).Length == 3,
        "PDF did not install one bounded clipping path for each picture fragment.");
}

static void RepeatedPicturePdfReuse()
{
    var pictureReport = SampleCatalog.All.Single(s => s.Id == "picture").Run();
    var original = pictureReport.Pages.SelectMany(p => p.Operations).OfType<DrawPicture>().First();
    var first = new ComposedPage(612, 792, Enumerable.Range(0, 25)
        .Select(i => (DrawOperation)(original with { X = 10 + (i % 5) * 100, Y = 10 + (i / 5) * 130 })).ToArray());
    var second = new ComposedPage(612, 792, Enumerable.Range(0, 25)
        .Select(i => (DrawOperation)(original with { X = 10 + (i % 5) * 100, Y = 10 + (i / 5) * 130 })).ToArray());
    var report = new ComposedReport([first, second]);
    var pdf = Encoding.Latin1.GetString(PdfWriter.ToBytes(report));
    Check(pdf.Split("/Subtype /Image", StringSplitOptions.None).Length - 1 == 1,
        "Repeated image payload was encoded into more than one PDF XObject.");
    Check(pdf.Split(" Do Q", StringSplitOptions.None).Length - 1 == 50,
        "Image placements or page clips were lost during resource reuse.");
    Check(pdf.Contains("/Count 2", StringComparison.Ordinal), "Lost one report page.");
}

static void PdfGeometryGolden()
{
    var red = new RgbColor(198, 38, 51);
    var blue = new RgbColor(29, 78, 216);
    var green = new RgbColor(5, 150, 105);
    var page = new ComposedPage(300, 220,
    [
        new DrawFilledRectangle(10, 10, 70, 40, red),
        new DrawFilledRectangle(95, 10, 70, 40, blue),
        new DrawRectangle(10, 75, 80, 50),
        new DrawLine(100, 100, 180, 100, green),
        new DrawText("AVATAR", 15, 175, 20, FontFamily: StandardFontFamily.Times),
    ]);
    var pdf = PdfWriter.ToBytes(new ComposedReport([page]));
    var source = Encoding.Latin1.GetString(pdf);
    Check(source.Contains("10 170 70 40 re f", StringComparison.Ordinal) &&
          source.Contains("95 170 70 40 re f", StringComparison.Ordinal) &&
          source.Contains("10 95 80 50 re S", StringComparison.Ordinal) &&
          source.Contains("100 120 m 180 120 l S", StringComparison.Ordinal) &&
          source.Contains("15 45 Tm (AVATAR) Tj", StringComparison.Ordinal),
          "Vector shape placement or text baseline differ from report model coordinates.");
    var evidencePath = Environment.GetEnvironmentVariable("VR_PDF_GEOMETRY_EVIDENCE");
    if (!string.IsNullOrWhiteSpace(evidencePath)) File.WriteAllBytes(evidencePath, pdf);
}

static ChartSeriesData MultipleRevenue() => new(
    ["Q1", "Q2", "Q3", "Q4"],
    [new ChartSeries("Services", [42, 31, 57, 68]),
     new ChartSeries("Software", [33, 51, 45, 71]),
     new ChartSeries("Support", [20, 26, 29, 33])]);

static void MultipleSeriesVectors()
{
    foreach (var kind in new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
        ChartKind.Area, ChartKind.StepLine, ChartKind.Radar })
    {
        var r = New(new ReportDefinition("Series", new PageSettings(),
            [new SectionDefinition("Chart", 205,
            [new ChartField("Revenue", new FieldBounds(0, 0, 485, 175), kind)])]));
        r.SetValue("Chart", "Revenue", MultipleRevenue());
        r.PrintSection("Chart");
        var ops = r.Finish().Pages.Single().Operations;
        var colors = ops.OfType<DrawFilledRectangle>().Select(b => b.Color)
            .Concat(ops.OfType<DrawLine>().Select(l => l.Color))
            .Distinct().ToArray();
        Check(colors.Length >= 3, $"{kind} lost distinct series colors.");
        Check(ops.OfType<DrawText>().Any(t => t.Text == "Services") &&
            ops.OfType<DrawText>().Any(t => t.Text == "Support"),
            $"{kind} did not label each series.");
        Check(ops.All(op => op switch
        {
            DrawLine l => double.IsFinite(l.X1) && double.IsFinite(l.Y1) &&
                double.IsFinite(l.X2) && double.IsFinite(l.Y2),
            DrawFilledRectangle b => double.IsFinite(b.Width) && b.Width >= 0 &&
                double.IsFinite(b.Height) && b.Height >= 0,
            DrawFilledPolygon p => p.Vertices.All(v => double.IsFinite(v.X) && double.IsFinite(v.Y)),
            _ => true
        }), $"{kind} emitted invalid geometry.");
    }
}

static void MultipleSeriesGuards()
{
    var source = new double[] { 10, 20, 30 };
    var categories = new List<string> { "A", "B", "C" };
    var data = new ChartSeriesData(categories, [new ChartSeries("Old", source),
        new ChartSeries("New", [20, 10, 40])]);
    source[0] = 999; categories[0] = "mutated";
    Check(data.Series[0].Values[0] == 10 && data.Categories[0] == "A", "Series data retained mutable source arrays.");
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("A", [0])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A", "B"], [new ChartSeries("A", [1])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("A", [1]), new ChartSeries("a", [2])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("A", [double.NaN])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("A", [-1])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("A", [double.PositiveInfinity])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"], [new ChartSeries("A", [1e13])]));
    Throws<ArgumentException>(() => new ChartSeriesData(["A"],
        Enumerable.Range(0, 9).Select(i => new ChartSeries("Series" + i, [i + 1.0]))));
    Throws<ArgumentException>(() => ChartLayout.Plan(new ChartField("C",
        new FieldBounds(0, 0, 485, 175), ChartKind.Pie), data));
    Throws<ArgumentException>(() => ChartLayout.Plan(new ChartField("C",
        new FieldBounds(0, 0, 485, 175), ChartKind.Scatter), data));
}

static void MultipleSeriesPdf()
{
    var definition = new ReportDefinition("Series proof", new PageSettings(),
        [new SectionDefinition("Chart", 190,
            [new ChartField("Sales", new FieldBounds(0, 0, 490, 165), ChartKind.Column)])]);
    var json = DefinitionJson.ToJson(definition);
    Check(!json.Contains("Services", StringComparison.Ordinal), "Runtime chart data leaked into definition.");
    var r = New(DefinitionJson.FromJson(json));
    r.SetValue("Chart", "Sales", MultipleRevenue());
    r.PrintSection("Chart");
    var bytes = PdfWriter.ToBytes(r.Finish());
    var pdf = Encoding.ASCII.GetString(bytes);
    Check(bytes.Length > 1500 && pdf.Contains("/Type /Page", StringComparison.Ordinal) &&
        !pdf.Contains("/Subtype /Image", StringComparison.Ordinal),
        "Multi-series chart was not rendered as native vector PDF.");
}



// VR-010: rejected content on the last page must not damage a pre-existing file
// or write a partial PDF to the caller's non-seekable stream.
static void PdfPreflightLateFailure()
{
    var pages = Enumerable.Range(0, 80).Select(i => new ComposedPage(612, 792,
        [new DrawText($"Valid content page {i}", 20, 40, 11)])).ToList();
    pages.Add(new ComposedPage(612, 792,
        [new DrawText("Unrepresentable font", 20, 40, 11, FontName: "not Standard-14")]));
    using var sink = new CountingWriteStream();
    Throws<NotSupportedException>(() => PdfWriter.Write(new ComposedReport(pages), sink));
    Check(sink.BytesWritten == 0, "Late-page preflight failure wrote to caller's stream.");
}

static void AtomicPdfPostWriteFailure()
{
    // Unlike preflight errors, this fails AFTER the PDF writer has filled the
    // sibling file, so it verifies that the commit boundary is truly the end
    // of the complete callback, not the return of PdfWriter.Write alone.
    var folder = Path.Combine(Path.GetTempPath(), "vr-atomic-postwrite-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        var path = Path.Combine(folder, "report.pdf");
        var original = Encoding.ASCII.GetBytes("PRESERVE THIS EXISTING PDF");
        File.WriteAllBytes(path, original);
        var report = new ComposedReport([new ComposedPage(612, 792,
            [new DrawText("completed but not committed", 30, 60, 12)])]);
        Throws<IOException>(() => LocalAtomicFile.WriteAsync(path, stream =>
        {
            PdfWriter.Write(report, stream);
            throw new IOException("Injected post-PDF validation failure");
        }).GetAwaiter().GetResult());
        Check(File.ReadAllBytes(path).SequenceEqual(original),
            "Post-write callback error replaced existing destination.");
        Check(Directory.GetFiles(folder).Length == 1,
            "Post-write callback failure did not remove the temporary sibling.");
        using var canceled = new CancellationTokenSource();
        Throws<OperationCanceledException>(() => LocalAtomicFile.WriteAsync(path, stream =>
        {
            PdfWriter.Write(report, stream);
            canceled.Cancel();
            return Task.CompletedTask;
        }, canceled.Token).GetAwaiter().GetResult());
        Check(File.ReadAllBytes(path).SequenceEqual(original),
            "Cancellation after PDF serialization replaced existing destination.");
        Check(Directory.GetFiles(folder).Length == 1,
            "Cancellation after PDF serialization left a temporary sibling.");
    }
    finally { Directory.Delete(folder, recursive: true); }
}

static void PdfLargeReport()
{
    var report = MakeLargePdfReport(pageCount: 96, textLinesPerPage: 180);
    using var sink = new CountingWriteStream();
    PdfWriter.Write(report, sink);
    Check(sink.BytesWritten > 1_000_000, "Large PDF unexpectedly small.");
    Check(!sink.ReadAttempted && !sink.SeekAttempted, "PDF writer read or sought the destination.");
    using var buffer = new MemoryStream();
    PdfWriter.Write(report, buffer);
    var pdf = Encoding.ASCII.GetString(buffer.ToArray());
    Check(pdf.Contains("/Count 96", StringComparison.Ordinal), "Large PDF page count not serialized.");
    var start = pdf.LastIndexOf("startxref\n", StringComparison.Ordinal);
    Check(start > 0, "Large PDF missing xref trailer.");
    var offsetStart = start + "startxref\n".Length;
    var offsetEnd = pdf.IndexOf('\n', offsetStart);
    var xref = int.Parse(pdf.AsSpan(offsetStart, offsetEnd - offsetStart),
        System.Globalization.CultureInfo.InvariantCulture);
    Check(pdf.AsSpan(xref).StartsWith("xref\n", StringComparison.Ordinal),
        "Large PDF xref offset is invalid.");
    Check(buffer.Length == sink.BytesWritten, "File and non-seekable export lengths differ.");
}

static ComposedReport MakeLargePdfReport(int pageCount, int textLinesPerPage)
{
    var pages = new ComposedPage[pageCount];
    for (var i = 0; i < pageCount; i++)
    {
        var operations = new DrawOperation[textLinesPerPage];
        for (var j = 0; j < operations.Length; j++)
            operations[j] = new DrawText($"Long report line {i:D4}:{j:D4} | " +
                "Sample PDF streaming, pagination, resource checks, and preflight.",
                16 + j % 3, 26 + (j % 65) * 10, 9);
        pages[i] = new ComposedPage(612, 792, operations);
    }
    return new ComposedReport(pages);
}

static void PdfResourceDiagnostic()
{
    // Advisory Linux/Windows measurement, not an acceptance threshold. Records
    // the managed live heap at first byte output, when preflight is complete;
    // separate from peak native/GPU consumption. Pass VR_PDF_RESOURCE_DIAGNOSTIC=1.
    var report = MakeLargePdfReport(pageCount: 240, textLinesPerPage: 900);
    var baseline = GC.GetTotalMemory(forceFullCollection: true);
    var clock = System.Diagnostics.Stopwatch.StartNew();
    using var sink = new CountingWriteStream(() => GC.GetTotalMemory(forceFullCollection: true));
    PdfWriter.Write(report, sink);
    clock.Stop();
    var firstWrite = sink.FirstWriteManagedHeapBytes ?? -1;
    Console.WriteLine($"VR_PDF_RESOURCE_DIAGNOSTIC,Pages=240,Operations=216000,Bytes={sink.BytesWritten}," +
        $"ManagedBaseline={baseline},ManagedAtFirstWrite={firstWrite}," +
        $"PreflightRetentionDelta={firstWrite - baseline},ElapsedMs={clock.ElapsedMilliseconds}," +
        $"ProcessPeakWorkingSet={System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64}");
}

static void PdfStreamingNonSeekable()
{
    // A PDF stream should not require seeking and should be byte-identical to
    // the existing convenient ToBytes API. The xref references must remain
    // absolute offsets from the PDF header, even on non-seekable output.
    var execution = New();
    execution.SetValue("Detail", "Name", "stream (PDF) proof");
    execution.PrintSection("Detail");
    var report = execution.Finish();
    var expected = PdfWriter.ToBytes(report);
    using var sink = new WriteOnlyNonSeekableStream();
    PdfWriter.Write(report, sink);
    var actual = sink.Content;
    Check(expected.SequenceEqual(actual), "Non-seekable PDF output differs from buffered output.");
    var ascii = Encoding.ASCII.GetString(actual);
    var trailer = ascii.LastIndexOf("startxref\n", StringComparison.Ordinal);
    Check(trailer > 0, "PDF lacks a startxref trailer.");
    var newline = ascii.IndexOf('\n', trailer + "startxref\n".Length);
    Check(newline > trailer, "PDF xref offset is malformed.");
    var offset = int.Parse(ascii.AsSpan(trailer + "startxref\n".Length,
        newline - trailer - "startxref\n".Length), System.Globalization.CultureInfo.InvariantCulture);
    Check(ascii.AsSpan(offset).StartsWith("xref\n", StringComparison.Ordinal),
        "PDF xref offset does not point at the cross-reference table.");
}

static void PdfWorkerCancellation()
{
    var folder = Path.Combine(Path.GetTempPath(), "vr-pdf-worker-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        var path = Path.Combine(folder, "existing.pdf");
        File.WriteAllText(path, "ORIGINAL CONTENT");
        // Cancelling from the output stream proves PDF serialization observes the
        // token after beginning to emit objects, not only before starting export.
        var report = new ComposedReport(Enumerable.Range(0, 64).Select(index =>
            new ComposedPage(612, 792, [new DrawText($"Page {index}", 20, 40, 12)])).ToList());
        using var cancellation = new CancellationTokenSource();
        Throws<OperationCanceledException>(() => LocalAtomicFile.WriteAsync(path, stream =>
        {
            using var interrupted = new CancellingWriteStream(stream, cancellation, cancelAfterWrites: 3);
            PdfWriter.Write(report, interrupted, cancellation.Token);
            return Task.CompletedTask;
        }, cancellation.Token).GetAwaiter().GetResult());
        Check(File.ReadAllText(path) == "ORIGINAL CONTENT", "Canceled PDF replaced the destination.");
        Check(Directory.GetFiles(folder).Length == 1, "Canceled PDF left a temporary sibling.");
        using var precanceled = new CancellationTokenSource();
        precanceled.Cancel();
        using var output = new MemoryStream();
        Throws<OperationCanceledException>(() => PdfWriter.Write(report, output, precanceled.Token));
        Check(output.Length == 0, "Pre-canceled PDF emitted partial bytes.");
    }
    finally { Directory.Delete(folder, recursive: true); }
}

static void AtomicPdfExport()
{
    var directory = Path.Combine(Path.GetTempPath(), "vr-pdf-export-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        var path = Path.Combine(directory, "report.pdf");
        var old = Encoding.ASCII.GetBytes("EXISTING VALID USER PDF");
        File.WriteAllBytes(path, old);
        var bad = new ComposedReport([new ComposedPage(612, 792, [
            new DrawText("unsupported backend", 35, 55, 12, FontName: "InstalledFont")])]);
        Throws<NotSupportedException>(() => LocalAtomicFile.WriteAsync(path, stream =>
        {
            PdfWriter.Write(bad, stream);
            return Task.CompletedTask;
        }).GetAwaiter().GetResult());
        Check(File.ReadAllBytes(path).SequenceEqual(old), "Failed PDF export overwrote a valid document.");
        Check(Directory.GetFiles(directory).Length == 1, "Failed PDF export left a temporary sibling.");

        var good = new ComposedReport([
            new ComposedPage(612, 792, [new DrawText("New report page one", 35, 55, 12)]),
            new ComposedPage(612, 792, [new DrawText("Page two", 35, 55, 12)])
        ]);
        LocalAtomicFile.WriteAsync(path, stream =>
        {
            PdfWriter.Write(good, stream);
            return Task.CompletedTask;
        }).GetAwaiter().GetResult();
        var result = File.ReadAllBytes(path);
        Check(result.SequenceEqual(PdfWriter.ToBytes(good)), "Atomic stream PDF differs from direct writer.");
        Check(Directory.GetFiles(directory).Length == 1, "Successful PDF export left a temporary sibling.");
    }
    finally { Directory.Delete(directory, recursive: true); }
}

static ReportDefinition StrokeSample() => new("Stroke QA", new PageSettings(),
    [new SectionDefinition("Detail", 200, [
        new LineField("Dotted", new FieldBounds(10, 6, 250, 0), new RgbColor(20, 80, 160), 2.5, StrokeStyle.Dotted),
        new LineField("Dashed", new FieldBounds(10, 28, 250, 0), RgbColor.Black, 3, StrokeStyle.Dashed),
        new LineField("Double", new FieldBounds(10, 50, 250, 0), RgbColor.Black, 2, StrokeStyle.Double),
        new LineField("Split", new FieldBounds(10, 72, 250, 0), RgbColor.Black, 2, StrokeStyle.Split),
        new RectangleField("Borderless", new FieldBounds(10, 95, 85, 50), new RgbColor(200, 220, 250), false),
        new RectangleField("DottedRect", new FieldBounds(110, 95, 85, 50), null, true,
            new RgbColor(200, 20, 20), 2, StrokeStyle.Dotted),
        new RectangleField("DoubleRect", new FieldBounds(210, 95, 85, 50), null, true,
            RgbColor.Black, 2, StrokeStyle.Double)
    ])]);

static void StrokeDefinitionRoundTrip()
{
    var input = StrokeSample();
    var json = DefinitionJson.ToJson(input);
    var result = DefinitionJson.FromJson(json);
    var a = input.Sections[0].Fields;
    var b = result.Sections[0].Fields;
    Check(a.Count == b.Count && a.SequenceEqual(b), "Stroke style definition did not round-trip.");
    // Older v1 definitions omitted all new fields: absence MUST retain solid 1pt black border.
    var older = json.Replace("\"strokeWidth\": 2.5,", "")
        .Replace("\"strokeStyle\": 2,", "");
    var oldLine = (LineField)DefinitionJson.FromJson(older).Sections[0].Fields[0];
    Check(oldLine.StrokeWidth == 1 && oldLine.Style == StrokeStyle.Solid,
        "Legacy omitted line settings do not use default style.");
    var oldRectJson = DefinitionJson.ToJson(new ReportDefinition("Old", new PageSettings(),
        [new SectionDefinition("Detail", 70, [new RectangleField("Box", new FieldBounds(10, 10, 40, 40))])]))
        .Replace("\"borderVisible\": true,", "")
        .Replace("\"borderWidth\": 1,", "")
        .Replace("\"borderStyle\": 0,", "")
        .Replace("\"borderColor\": {\n              \"r\": 0,\n              \"g\": 0,\n              \"b\": 0\n            },", "");
    // A definition missing border metadata still receives a visible 1pt black border.
    var legacy = (RectangleField)DefinitionJson.FromJson(oldRectJson).Sections[0].Fields[0];
    Check(legacy.BorderVisible && legacy.BorderWidth == 1 && legacy.BorderStyle == StrokeStyle.Solid,
        "Legacy rectangle lost visible black border.");
}

static void StrokePatternPdf()
{
    var input = StrokeSample();
    var exec = new ReportExecution(input, FieldHandlerRegistry.BuiltIn());
    exec.PrintSection("Detail");
    var report = exec.Finish();
    var strokes = report.Pages[0].Operations.OfType<DrawLine>().ToArray();
    Check(strokes.Length == 5 && strokes[0].Style == StrokeStyle.Dotted && strokes[0].StrokeWidth == 2.5 &&
        strokes.Count(l => l.Style == StrokeStyle.Solid && l.StrokeWidth == 2) >= 2,
        "Line metadata lost during composition or split was not expanded.");
    var boxes = report.Pages[0].Operations.OfType<DrawRectangle>().ToArray();
    Check(boxes.Length == 2 && boxes[0].Style == StrokeStyle.Dotted && boxes[1].Style == StrokeStyle.Double,
        "Borderless rectangle still produced an outline or styled borders were lost.");
    var bytes = PdfWriter.ToBytes(report);
    var pdf = Encoding.ASCII.GetString(bytes);
    Check(pdf.Contains("1 J [0.01 7.5] 0 d", StringComparison.Ordinal), "Round dotted cap/dash missing.");
    Check(pdf.Contains("[18 9] 0 d", StringComparison.Ordinal), "Dashed line pattern missing.");
    Check(StrokeGeometry.Line(0, 0, 100, 0, 2, StrokeStyle.Double).Count == 2,
        "Double line must be two parallel strokes.");
    Check(StrokeGeometry.Line(0, 0, 100, 0, 2, StrokeStyle.Split) is { Count: 2 } split &&
        split[0].X2 == 40 && split[1].X1 == 60, "Split line must expose the centered gap.");
    Check(StrokeGeometry.Rectangle(0, 0, 50, 30, 2, StrokeStyle.Double).Count == 2,
        "Double rectangle must have two separate contours.");
}

static void StrokeBorderlessPageBreak()
{
    var paged = new ReportDefinition("Fragments", new PageSettings(240, 180, 12, 12, 12, 12),
        [new SectionDefinition("Detail", 220, [
            new RectangleField("Fill", new FieldBounds(10, 10, 90, 150), new RgbColor(30, 90, 150), false),
            new RectangleField("Border", new FieldBounds(110, 10, 90, 150), null, true,
                new RgbColor(50, 100, 150), 3, StrokeStyle.Dotted)
        ], Expandable: true)]);
    var exec = new ReportExecution(paged, FieldHandlerRegistry.BuiltIn());
    exec.PrintSection("Detail");
    var report = exec.Finish();
    Check(report.Pages.Count >= 2 && report.Pages.SelectMany(p => p.Operations).OfType<DrawFilledRectangle>().Any(),
        "Borderless fill did not survive pagination.");
    Check(report.Pages.SelectMany(p => p.Operations).OfType<DrawLine>().Any(l => l.Style == StrokeStyle.Dotted &&
        l.StrokeWidth == 3 && l.Color == new RgbColor(50,100,150)),
        "A clipped rectangle edge lost its stroke properties.");
    Check(PdfWriter.ToBytes(report).Length > 300, "Styled multi-page PDF export failed.");
}

static void StrokeValidation()
{
    var template = StrokeSample();
    foreach (var weight in new[] {double.NaN, double.PositiveInfinity, 0, .1, 99})
    {
        var bad = template with { Sections = [template.Sections[0] with
            { Fields = [new LineField("Bad", new FieldBounds(10, 10, 90, 0), StrokeWidth: weight)] }] };
        Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(bad));
    }
    var invalidEnum = template with { Sections = [template.Sections[0] with
        { Fields = [new RectangleField("Bad", new FieldBounds(10, 10, 90, 20), BorderStyle: (StrokeStyle)99)] }] };
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(invalidEnum));
    var lineJson = DefinitionJson.ToJson(new ReportDefinition("L", new PageSettings(),
        [new SectionDefinition("D", 70, [new LineField("Line", new FieldBounds(10, 10, 90, 0))])]))
        .Replace("\"borderVisible\": null", "\"borderVisible\": false");
    Check(lineJson.Contains("\"borderVisible\": false", StringComparison.Ordinal),
        "Test fixture did not inject foreign line metadata.");
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(lineJson));
    using var stream = new MemoryStream();
    Throws<ArgumentException>(() => PdfWriter.Write(new ComposedReport([
        new ComposedPage(100, 100, [new DrawLine(2, 2, 80, 80, StrokeWidth: -1)])]), stream));
    Check(stream.Length == 0, "Invalid stroke wrote partial PDF data.");
}


static ReportDefinition TextParityReport(TextField field, bool expandable = false) =>
    new("Text Legacy Parity", new PageSettings(300, 200, 10, 10, 10, 10),
        [new SectionDefinition("Detail", 80, [field], Expandable: expandable)]);

static void TextLimitSize()
{
    var text = "MMMMMMMMMMMMMMMMMMMM";
    var field = new TextField("T", new FieldBounds(5, 5, 46, 18), 11,
        WordWrap: false, LimitSize: false);
    Check(TextFieldHandler.Wrap(field, text).Single() == text, "Original disabled Limit Size must not throw or trim.");
    var execution = New(TextParityReport(field));
    execution.SetValue("Detail", "T", text);
    execution.PrintSection("Detail");
    Check(execution.Finish().Pages[0].Operations.OfType<DrawText>().Single().Text == text,
        "Non-wrapped original full text was lost.");
    var limited = field with { LimitSize = true };
    var run = TextFieldHandler.Wrap(limited, text).Single();
    Check(run.Length > 0 && run.Length < text.Length, "LimitSize must actually truncate oversized text.");
    Check(StandardPdfFontMetrics.Width(run, 11) <= limited.Bounds.Width + .001,
        "LimitSize exceeded the available field width.");
    var wrapped = limited with { WordWrap = true, Bounds = new FieldBounds(5, 5, 48, 20) };
    Check(TextFieldHandler.Wrap(wrapped, "abc def ghi").SequenceEqual(
        TextFieldHandler.Wrap(wrapped with { LimitSize = false }, "abc def ghi")),
        "WordWrap should take precedence over LimitSize.");
    foreach (var justification in Enum.GetValues<TextJustification>())
    {
        var centered = limited with { Justification = justification };
        var x = New(TextParityReport(centered));
        x.SetValue("Detail", "T", text);
        x.PrintSection("Detail");
        Check(x.Finish().Pages[0].Operations.OfType<DrawText>().Single().Text == run,
            "Measured truncation changes with alignment.");
    }
}

static void OriginalTextBorder()
{
    var baseline = new TextField("T", new FieldBounds(5, 8, 100, 25), 11, "Label",
        BorderVisible: true, BorderWidth: 2, ForeColor: new RgbColor(60, 70, 80));
    var expected = new[] { StrokeStyle.Solid, StrokeStyle.Dashed, StrokeStyle.Dotted,
        StrokeStyle.DashDot, StrokeStyle.DashDotDot, StrokeStyle.Solid };
    var drawn = 0;
    foreach (var legacy in Enum.GetValues<TextBorderStyle>())
    {
        Check((int)legacy == Array.IndexOf(Enum.GetValues<TextBorderStyle>(), legacy),
            "Historical VB6 border numeric values changed.");
        var f = baseline with { BorderStyle = legacy };
        var run = New(TextParityReport(f)); run.PrintSection("Detail");
        var ops = run.Finish().Pages[0].Operations;
        var rects = ops.OfType<DrawRectangle>().ToArray();
        if (legacy == TextBorderStyle.Transparent)
            Check(rects.Length == 0, "Transparent historical border drew a visible pen.");
        else
        {
            Check(rects.Length == 1 && rects[0].Style == expected[drawn++] &&
                rects[0].BorderColor == baseline.ForeColor && rects[0].StrokeWidth == 2,
                "Historical border stroke style/color/width mismatch.");
            if (legacy == TextBorderStyle.InsideSolid)
                Check(rects[0].X > baseline.Bounds.X + 10 && rects[0].Width < baseline.Bounds.Width,
                    "Inside solid must remain within text field geometry.");
        }
        var label = ops.OfType<DrawText>().Single();
        Check(label.X >= baseline.Bounds.X + 10,
            "BorderVisible must reserve a text inset, including with a transparent pen.");
    }
    var invisible = baseline with { BorderVisible = false };
    var irun = New(TextParityReport(invisible)); irun.PrintSection("Detail");
    Check(!irun.Finish().Pages[0].Operations.Any(op => op is DrawRectangle),
        "BorderVisible false must suppress the outline.");
}

static void OriginalTextBorderJson()
{
    var f = new TextField("T", new FieldBounds(5, 5, 110, 30), 12, "Label",
        LimitSize: true, BorderVisible: true, BorderWidth: 3,
        BorderStyle: TextBorderStyle.DashDotDot, BorderColor: new RgbColor(9, 12, 30));
    var json = DefinitionJson.ToJson(TextParityReport(f));
    var decoded = (TextField)DefinitionJson.FromJson(json).Sections[0].Fields[0];
    Check(decoded == f, "Legacy text properties were not preserved by versioned JSON.");
    var doc = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
    var field = doc["sections"]![0]!["fields"]![0]!.AsObject();
    foreach (var key in new[] { "limitSize", "borderVisible", "borderWidth", "textBorderStyle", "borderColor" })
        field.Remove(key);
    var old = (TextField)DefinitionJson.FromJson(doc.ToJsonString()).Sections[0].Fields[0];
    Check(!old.LimitSize && !old.BorderVisible && old.BorderWidth == 1 &&
        old.BorderStyle == TextBorderStyle.Solid && old.BorderColor is null,
        "Older version-1 text definitions must use original defaults.");
    var line = new ReportDefinition("Not text", new PageSettings(),
        [new SectionDefinition("Detail", 20, [new LineField("L", new FieldBounds(0, 0, 40, 0))])]);
    var lineDoc = System.Text.Json.Nodes.JsonNode.Parse(DefinitionJson.ToJson(line))!.AsObject();
    lineDoc["sections"]![0]!["fields"]![0]!["limitSize"] = true;
    Throws<NotSupportedException>(() => DefinitionJson.FromJson(lineDoc.ToJsonString()));
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(TextParityReport(f with { BorderWidth = -3 })));
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(TextParityReport(f with { BorderStyle = (TextBorderStyle)99 })));
}

static void OriginalTextBorderPdf()
{
    var f = new TextField("T", new FieldBounds(8, 8, 120, 20), 12, "Text",
        BorderVisible: true, BorderWidth: 1, BorderStyle: TextBorderStyle.DashDot);
    var run = New(TextParityReport(f)); run.PrintSection("Detail");
    var pdf = Encoding.ASCII.GetString(PdfWriter.ToBytes(run.Finish()));
    Check(pdf.Contains("0.01", StringComparison.Ordinal) && pdf.Contains(" d ", StringComparison.Ordinal),
        "Text dash-dot border was not preserved in direct PDF commands.");
    Check(!pdf.Contains("EMF", StringComparison.Ordinal), "Legacy text border introduced EMF dependency.");
}


static void HistoricalXAxisRotation()
{
    var baseChart = new ChartField("Sales", new(8, 8, 490, 225), ChartKind.Column, ShowLegend: true);
    var data = new ChartData([new("Revenue", 40), new("Margins", 50), new("Subscriptions", 30)]);
    var plain = ChartLayout.Plan(baseChart, data);
    Check(plain.OfType<ChartCaption>().All(c => c.RotationDegrees == 0), "Legacy zero-degree geometry changed.");
    var turned = baseChart with { XAxisAlignment = 45 };
    var rotated = ChartLayout.Plan(turned, data);
    Check(rotated.OfType<ChartCaption>().Count(c => c.RotationDegrees == 45) >= 3,
        "Configured X-axis labels did not rotate.");
    Check(rotated.OfType<ChartCaption>().Where(c => c.RotationDegrees != 0).All(c =>
        c.BaselineY < turned.Bounds.Y + turned.Bounds.Height), "Rotated labels escaped chart bounds.");
    var definition = ChartsDefinition(ChartKind.Column) with { Sections =
        [new SectionDefinition("Chart", 250, [turned])] };
    var parsed = (ChartField)DefinitionJson.FromJson(DefinitionJson.ToJson(definition)).Sections[0].Fields[0];
    Check(parsed.XAxisAlignment == 45, "Degree-based rotation lost through JSON.");
    var run = New(definition); run.SetValue("Chart", "Sales", data); run.PrintSection("Chart");
    var report = run.Finish();
    Check(report.Pages.SelectMany(p => p.Operations).OfType<DrawText>().Count(t => t.RotationDegrees == 45) >= 3,
        "Chart captions did not remain rotated through output-neutral composition.");
    Check(PdfWriter.ToBytes(report).Length > 1000, "Rotated chart failed portable PDF writing.");
    var rightAngle = turned with { XAxisAlignment = 90 };
    var rightPlan = ChartLayout.Plan(rightAngle, data);
    Check(rightPlan.OfType<ChartCaption>().Count(c => c.RotationDegrees == 90) >= 3,
        "90 degree tick rotation did not emit the requested angle.");
    var negative = new ChartData([new("Debit", -35), new("Credit", 55)], allowSigned: true);
    var signed = rightAngle with { Quadrant = ChartQuadrant.Automatic };
    Check(ChartLayout.Plan(signed, negative).OfType<ChartCaption>().Any(c => c.RotationDegrees == 90),
        "Signed quadrant lost X-axis rotation.");
    var series = new ChartSeriesData(["North", "South", "West"],
        [new ChartSeries("Retail", [10, 30, 40]), new ChartSeries("Wholesale", [20, 40, 50])]);
    Check(ChartLayout.Plan(turned, series).OfType<ChartCaption>().Count(c => c.RotationDegrees == 45) >= 3,
        "Multi-series charts lost X-axis tick rotation.");
    var rotatedBar = ChartLayout.Plan(turned with { Kind = ChartKind.Bar }, data);
    Check(rotatedBar.OfType<ChartCaption>().Count(c => c.RotationDegrees == 45) >= 2,
        "Horizontal Bar lost explicit numeric X-axis ticks.");
    Check(ChartLayout.Plan(turned with { Kind = ChartKind.Bar }, series)
        .OfType<ChartCaption>().Count(c => c.RotationDegrees == 45) >= 2,
        "Multi-series Bar lost explicit numeric X-axis ticks.");
    var scatter = new ChartData([new("First", 20, 1), new("Second", 35, 2)]);
    Check(ChartLayout.Plan(turned with { Kind = ChartKind.Scatter }, scatter)
        .OfType<ChartCaption>().Count(c => c.RotationDegrees == 45) >= 2,
        "Scatter X-axis numeric ticks did not rotate.");
    var rightDefinition = definition with { Sections = [new SectionDefinition("Chart", 250, [rightAngle])] };
    var rightRun = New(rightDefinition); rightRun.SetValue("Chart", "Sales", data);
    rightRun.PrintSection("Chart");
    var pdfText = Encoding.ASCII.GetString(PdfWriter.ToBytes(rightRun.Finish()));
    Check(pdfText.Contains("0 -1 1 0", StringComparison.Ordinal),
        "PDF text matrix did not encode 90-degree clockwise rotation.");
    Throws<ArgumentException>(() => ReportDefinitionValidator.Validate(definition with { Sections =
        [new SectionDefinition("Chart", 250, [turned with { XAxisAlignment = 360 }])] }));
    Throws<ArgumentException>(() => ChartLayout.Plan(baseChart with { Kind = ChartKind.Pie, XAxisAlignment = 45 }, data));
}


static void HistoricalChartGroupAuthoring()
{
    var groups = new ChartSeriesDataBuilder();
    var north = groups.Add("North");
    north.Caption = "Northern territory";
    north.FillColor = new RgbColor(10, 100, 160);
    north.Add("Jan", 15);
    north.Add("Feb", 27);
    var south = groups.Add("South");
    south.Add("Jan", 18);
    south.Add("Feb", 36);
    Check(groups.Count == 2 && groups.Item(1) == north && groups.Item("south") == south,
        "Historical group count and lookups should be reliable.");
    Check(north.Count == 2 && north.Item(2).Key == "Feb" && north.Item("jan").Value == 15,
        "Historical item lookups must be one-based or by key.");
    var snapshot = groups.Build();
    Check(snapshot.Series.Count == 2 && snapshot.Categories.Count == 2 &&
        snapshot.Series[0].Caption == "Northern territory" && snapshot.Series[0].FillColor == new RgbColor(10, 100, 160),
        "Group display configuration must survive conversion.");
    north.SetValue("Jan", 999);
    south.Remove(2);
    groups.Remove("south");
    Check(snapshot.Series[0].Values[0] == 15 && snapshot.Series[1].Values[1] == 36,
        "Report-execution snapshots must not change after edits to authoring collections.");
    Throws<ArgumentException>(() => groups.Add("NORTH"));
    Throws<ArgumentOutOfRangeException>(() => groups.Item(0));
    Throws<KeyNotFoundException>(() => north.Item("missing"));
    Throws<ArgumentException>(() => north.Add("JAN", 12));
    var east = groups.Add("East");
    east.Add("Feb", 11);
    east.Add("Jan", 12);
    Throws<ArgumentException>(() => groups.Build()); // Do not plot under wrong category captions.
    east.RemoveAll();
    east.Add("Jan", 14);
    east.Add("Feb", 22);
    var aligned = groups.Build();
    Check(aligned.Series.Count == 2, "Aligned groups must build successfully.");
    groups.RemoveAll();
    Check(groups.Count == 0 && aligned.Series.Count == 2, "RemoveAll must not change built snapshots.");
    Throws<InvalidOperationException>(() => groups.Build());
}


static void ExpandedChartCollections()
{
    var categories = Enumerable.Range(1, 16).Select(i => $"Q{i}").ToArray();
    var points = new ChartData(categories.Select((name, i) => new ChartPoint(name, i + 1)));
    var palette = ChartLayout.Plan(new ChartField("Extended", new FieldBounds(0, 0, 980, 310), ChartKind.Column), points);
    Check(palette.OfType<ChartBar>().Count() == 16,
        "All sixteen categories must produce a plotted bar; no silent truncation.");
    Throws<ArgumentException>(() => ChartLayout.Plan(new ChartField("Cramped", new FieldBounds(0, 0, 300, 150), ChartKind.Column), points));
    var groups = new ChartSeriesData(categories, Enumerable.Range(1, 8).Select(s =>
        new ChartSeries($"Series{s}", Enumerable.Range(1, 16).Select(i => (double)(s + i)).ToArray())).ToArray());
    var chart = new ChartField("ExtendedGroups", new FieldBounds(0, 0, 950, 340), ChartKind.Column);
    var geometry = ChartLayout.Plan(chart, groups);
    Check(geometry.OfType<ChartBar>().Count() >= 128,
        "All eight named series and sixteen categories must remain plotted.");
    Check(geometry.OfType<ChartCaption>().Count(x => x.Text.StartsWith("Series", StringComparison.Ordinal)) == 8,
        "The legend must contain all eight series entries.");
    Throws<ArgumentException>(() => ChartLayout.Plan(chart with { Bounds = new FieldBounds(0, 0, 300, 140) }, groups));
    var horizontal = ChartLayout.Plan(chart with { Kind = ChartKind.Bar, Bounds = new FieldBounds(0, 0, 850, 680) }, groups);
    Check(horizontal.OfType<ChartBar>().Count() >= 128,
        "Every group/category bar must remain visible on an enlarged horizontal chart.");
}

sealed class WriteOnlyNonSeekableStream : Stream
{
    private readonly MemoryStream _buffer = new();
    public byte[] Content => _buffer.ToArray();
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => _buffer.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => _buffer.Write(buffer, offset, count);
    public override void Write(ReadOnlySpan<byte> buffer) => _buffer.Write(buffer);
    protected override void Dispose(bool disposing)
    {
        if (disposing) _buffer.Dispose();
        base.Dispose(disposing);
    }
}

sealed class FailCanvas : IFieldCanvas
{
    public void Text(string t, double x, double y, double size, bool bold = false, bool italic = false, StandardFontFamily family = StandardFontFamily.Helvetica, RgbColor foreColor = default, string? fontName = null) => throw new Exception();
    public void Line(double x1, double y1, double x2, double y2, RgbColor color = default) => throw new Exception();
    public void Rectangle(double x, double y, double w, double h) => throw new Exception();
    public void Picture(PictureData data, double x, double y, double w, double h) => throw new Exception();
}
sealed class ImageCanvas : IFieldCanvas
{
    public (double X, double Y, double Width, double Height)? Image { get; private set; }
    public void Picture(PictureData data, double x, double y, double w, double h) => Image = (x, y, w, h);
    public void Text(string t, double x, double y, double size, bool bold = false, bool italic = false, StandardFontFamily family = StandardFontFamily.Helvetica, RgbColor foreColor = default, string? fontName = null) { }
    public void Line(double x1, double y1, double x2, double y2, RgbColor color = default) { }
    public void Rectangle(double x, double y, double w, double h) { }
}


internal sealed record CustomField(string Name, FieldBounds Bounds) : IReportField
{
    public string TypeId => "custom-test";
}
internal sealed class CustomHandler : IFieldHandler
{
    public string TypeId => "custom-test";
    public FieldMeasurement Measure(IReportField f, object? value) => new(f.Bounds.Y + f.Bounds.Height);
    public void Draw(IReportField f, object? value, IFieldCanvas canvas)
    {
        var b = f.Bounds; canvas.Rectangle(b.X, b.Y, b.Width, b.Height);
    }
}


sealed class CountingWriteStream(Func<long>? memoryAtFirstWrite = null) : Stream
{
    private long _written;
    public long BytesWritten => _written;
    public bool ReadAttempted { get; private set; }
    public bool SeekAttempted { get; private set; }
    public long? FirstWriteManagedHeapBytes { get; private set; }
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count)
    {
        ReadAttempted = true;
        throw new NotSupportedException();
    }
    public override long Seek(long offset, SeekOrigin origin)
    {
        SeekAttempted = true;
        throw new NotSupportedException();
    }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (_written == 0 && memoryAtFirstWrite is not null)
            FirstWriteManagedHeapBytes = memoryAtFirstWrite();
        _written += buffer.Length;
    }
}






sealed class CountingPageSink(int failAfter = int.MaxValue) : IComposedPageSink
{
    public int Count { get; private set; }
    public string? LastText { get; private set; }
    public void WritePage(ComposedPage page)
    {
        if (Count >= failAfter) throw new IOException("Synthetic sink failure.");
        LastText = page.Operations.OfType<DrawText>().FirstOrDefault()?.Text;
        Count++;
    }
}


// Deliberately does not own inner; LocalAtomicFile owns and flushes it.
sealed class CancellingWriteStream(Stream inner, CancellationTokenSource cancellation, int cancelAfterWrites)
    : Stream
{
    private int _remaining = cancelAfterWrites;
    public override bool CanRead => false;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => inner.Position = value; }
    public override void Flush() => inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count)
    {
        inner.Write(buffer, offset, count);
        if (Interlocked.Decrement(ref _remaining) == 0) cancellation.Cancel();
    }
    public override void Write(ReadOnlySpan<byte> buffer)
    {
        inner.Write(buffer);
        if (Interlocked.Decrement(ref _remaining) == 0) cancellation.Cancel();
    }
}

