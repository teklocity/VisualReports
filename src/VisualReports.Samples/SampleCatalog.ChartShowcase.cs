using VisualReports.Core;
using VisualReports.Engine;

namespace VisualReports.Samples;

public static partial class SampleCatalog
{
    /// <summary>
    /// Synthetic values used by the runtime multi-series chart showcase and by the
    /// Designer layout preview. The caller, not the report definition, owns the data.
    /// </summary>
    public static ChartSeriesData GetSampleChartSeries() => new(
        ["Q1", "Q2", "Q3", "Q4"],
        [new ChartSeries("Software", [22, 29, 35, 45]),
         new ChartSeries("Services", [28, 34, 42, 50]),
         new ChartSeries("Support", [14, 18, 21, 26])]);

    private static void AddChartShowcaseSamples(List<SampleCase> samples)
    {
        // The same editable ReportDefinition is surfaced in BOTH the Designer
        // gallery and the Sample Dashboard. Nothing runs from the definition:
        // each SampleCase explicitly sets caller-owned chart data and prints sections.
        var singleKinds = Enum.GetValues<ChartKind>();
        var chartData = GetSampleChart();
        samples.Add(BuildChartShowcase(
            "chart-showcase", "Chart showcase - nine styles",
            "All nine vector chart styles, with labeled synthetic values; three charts per page",
            "SINGLE-SERIES CHART SHOWCASE", singleKinds,
            (execution, section) => execution.SetValue(section, "Plot", chartData)));

        var multiKinds = new[] { ChartKind.Bar, ChartKind.Column, ChartKind.Line,
            ChartKind.Area, ChartKind.StepLine, ChartKind.Radar };
        var multiData = GetSampleChartSeries();
        samples.Add(BuildChartShowcase(
            "chart-multi-series", "Chart showcase - multiple series",
            "Six grouped and trend chart styles with three named series and quarterly synthetic values",
            "MULTI-SERIES CHART SHOWCASE", multiKinds,
            (execution, section) => execution.SetValue(section, "Plot", multiData)));
    }

    private static SampleCase BuildChartShowcase(string id, string title, string description,
        string heading, IReadOnlyList<ChartKind> kinds, Action<ReportExecution, string> supplyData)
    {
        const int perPage = 3;
        var sections = new List<SectionDefinition>
        {
            new("Header", 62, [
                T("Title", 0, 0, 500, heading, 17, true),
                T("Subtitle", 0, 31, 505,
                    "Synthetic sample data - chart data supplied by the host application", 9),
                new LineField("Rule", new(0, 54, 508, 0), new RgbColor(53, 85, 124), 1.5)
            ])
        };
        foreach (var kind in kinds)
        {
            var sectionName = "Chart" + kind;
            sections.Add(new SectionDefinition(sectionName, 200, [
                T("Heading", 7, 1, 495, kind.ToString() + " chart", 12, true),
                new ChartField("Plot", new(5, 27, 505, 165), kind)
            ], KeepTogether: true));
        }
        var definition = new ReportDefinition(title, new PageSettings(612, 792, 46, 46, 46, 46), sections);
        return new SampleCase(id, title, description, definition, execution =>
        {
            for (var index = 0; index < kinds.Count; index++)
            {
                if (index > 0 && index % perPage == 0)
                    execution.PrintNewPage();
                if (index % perPage == 0)
                    execution.PrintSection("Header");
                var sectionName = "Chart" + kinds[index];
                supplyData(execution, sectionName);
                execution.PrintSection(sectionName);
            }
        });
    }
}
