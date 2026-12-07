using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Samples;

/// <summary>
/// Dashboard-only qualification fixtures. They do not appear in Designer's editable
/// gallery and are deliberately not part of the product's business sample catalog.
/// Every page is composed through the host-directed ReportExecution contract.
/// </summary>
internal static class LargePreviewQualificationSamples
{
    private static readonly ReportDefinition Definition = CreateDefinition();

    internal static IReadOnlyList<SampleCase> All { get; } =
    [
        new SampleCase("qa-preview-1000", "Large Preview qualification — 1,000 pages",
            "Test indexed disk spill, navigation and cleanup without printing.", Definition,
            run => Compose(run, 1_000)),
        new SampleCase("qa-preview-5000", "Large Preview qualification — 5,000 pages",
            "Disk-backed Preview and Save PDF soak; do not raster-print all 5,000 pages to a PDF printer.", Definition,
            run => Compose(run, 5_000))
    ];

    private static ReportDefinition CreateDefinition()
    {
        var fields = new List<IReportField>
        {
            new TextField("Heading", new(0, 0, 510, 28), FontSize: 17, Bold: true,
                DefaultValue: "LARGE REPORT / PREVIEW QUALIFICATION"),
            new TextField("Page", new(0, 39, 510, 25), FontSize: 13, Bold: true),
            new TextField("Audit", new(0, 71, 510, 24), FontSize: 11),
            new LineField("Rule", new(0, 102, 510, 0),
                new RgbColor(45, 84, 133), 1.4)
        };
        for (var row = 0; row < 18; row++)
            fields.Add(new TextField($"Record{row:00}", new(0, 121 + row * 23, 505, 20),
                FontSize: 10));
        fields.Add(new TextField("Footer", new(0, 556, 510, 22), FontSize: 10,
            DefaultValue: "Synthetic qualification data - no live customer records"));
        return new ReportDefinition("Large Preview qualification", new PageSettings(),
            [new SectionDefinition("Body", 590, fields)]);
    }

    private static void Compose(ReportExecution execution, int count)
    {
        for (var page = 1; page <= count; page++)
        {
            if (page > 1) execution.PrintNewPage();
            execution.SetValue("Body", "Page", $"Page {page:N0} of {count:N0}");
            execution.SetValue("Body", "Audit", $"PAGE-ID: LP-{count}-{page:00000}  /  Verify page identity on random jumps");
            for (var row = 0; row < 18; row++)
                execution.SetValue("Body", $"Record{row:00}",
                    $"Page {page:00000}  |  Line {row + 1:00}  |  Test record {(page * 101 + row):0000000}");
            execution.PrintSection("Body");
        }
    }
}
