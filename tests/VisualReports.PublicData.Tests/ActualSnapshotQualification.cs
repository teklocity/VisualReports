using System.Globalization;
using System.Text.Json;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
using static VisualReports.Samples.PublicDataRepository;

// Expected raw values are independently derived by verify_snapshot.py, not by the sample adapter.
internal static class ActualSnapshotQualification
{
    internal static void Run(string expectedPath)
    {
        using var expected = JsonDocument.Parse(File.ReadAllBytes(expectedPath));
        var exp = expected.RootElement;
        var repo = PublicDataRepository.Default();
        var cases = 0;
        void Assert(bool ok, string detail) { if (!ok) throw new InvalidOperationException(detail); }
        void Pass(string detail) { cases++; Console.WriteLine("PASS " + detail); }
        static decimal D(JsonElement e) => decimal.Parse(e.GetString()!, CultureInfo.InvariantCulture);
        static decimal[] Values(JsonElement array) => array.EnumerateArray().Select(e => D(e.GetProperty("value"))).ToArray();
        using var sec = repo.Load("SEC-MS", "sec-microsoft-companyfacts.json", SecUrl);
        using var wb = repo.Load("WB-GDP", "worldbank-us-gdp.json", GdpUrl);
        using var tr = repo.Load("TREASURY", "treasury-average-interest-rates.json", TreasuryUrl);
        var ms = PublicDataRepository.Microsoft(sec);
        Assert(ms.Count == 5, "Unexpected fiscal year count");
        foreach (var record in exp.GetProperty("secRecords").EnumerateArray())
        {
            var y = record.GetProperty("year").GetInt32();
            var fact = ms.Single(f => f.End.Year == y).Facts[record.GetProperty("label").GetString()!];
            Assert(fact != null && fact.Value == record.GetProperty("val").GetDecimal() && fact.Accession == record.GetProperty("accn").GetString() &&
                fact.Tag == record.GetProperty("tag").GetString() && fact.Filed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) == record.GetProperty("filed").GetString(), "SEC fact/provenance mismatch");
        }
        Pass("35 actual annual SEC values, tags, accession and filed dates");
        void CheckSeries(IReadOnlyList<Observation> actual, JsonElement e)
        {
            var rows = e.EnumerateArray().ToArray();
            Assert(actual.Count == rows.Length, "Unexpected observation count");
            for (int i = 0; i < rows.Length; i++) Assert(actual[i].Period == rows[i].GetProperty("period").GetString() && actual[i].Value == D(rows[i].GetProperty("value")), "Observation mismatch");
        }
        CheckSeries(Gdp(wb), exp.GetProperty("gdp"));
        Pass("10 actual World Bank GDP observations and calendar periods");
        var rates = Rates(tr); Assert(rates.Count == 3, "Unexpected rate groups");
        foreach (var group in rates) CheckSeries(group.Observations, exp.GetProperty("rates").GetProperty(group.Description));
        Pass("21 actual Treasury observations, groups and periods");
        void CheckBars(ComposedPage page, params decimal[][] expectedSeries)
        {
            // Actual chart columns are non-masthead filled rectangles narrower than the 528pt table/KPI backgrounds.
            var bars = page.Operations.OfType<DrawFilledRectangle>().Where(b => b.Width < 200 && b.Width > 10 && b.Height > 0).ToArray();
            Assert(bars.Length == expectedSeries.Sum(v => v.Length), $"Unexpected chart bar count {bars.Length}");
            int offset = 0;
            foreach (var series in expectedSeries)
            {
                var heights = bars.Skip(offset).Take(series.Length).Select(b => b.Height).ToArray();
                for (int i = 0; i < series.Length; i++) Assert(Math.Abs(heights[i] / heights.Max() - (double)(series[i] / series.Max())) < 0.00001, "Chart height/value mismatch");
                offset += series.Length;
            }
        }
        var corporate = PublicDataShowcase.All.Single(s => s.Id == "public-microsoft");
        var economy = PublicDataShowcase.All.Single(s => s.Id == "public-economy");
        foreach (var sample in new[] { corporate, economy })
        {
            var definition = DefinitionJson.FromJson(DefinitionJson.ToJson(sample.Definition));
            var report = sample.Run(definition);
            var pageCount = sample.Id == corporate.Id ? 6 : 4;
            Assert(report.Pages.Count == pageCount, "Unexpected report page count");
            Assert(report.Pages.All(p => p.Operations.OfType<DrawText>().Any(t => t.Text.Contains("REAL PUBLIC DATA"))), "Missing actual-data label");
            if (sample.Id == corporate.Id)
            {
                var years = exp.GetProperty("microsoft").EnumerateObject().ToArray();
                CheckBars(report.Pages[0], years.Select(y => D(y.Value.GetProperty("Revenue"))).ToArray(), years.Select(y => D(y.Value.GetProperty("Net income"))).ToArray());
            }
            else
            {
                CheckBars(report.Pages[0], Values(exp.GetProperty("gdp")));
                var groups = exp.GetProperty("rates").EnumerateObject().ToArray();
                for (int i = 0; i < groups.Length; i++) CheckBars(report.Pages[i+1], Values(groups[i].Value));
            }
            using var store = new HybridPageStore(memoryBudgetBytes: 1);
            Assert(sample.RunTo(store, definition) == pageCount && store.IsDiskBacked, "Streaming replay failed");
            Assert(PdfWriter.ToBytes(report).SequenceEqual(PdfWriter.ToBytes(store.AsComposedReport())), "Streamed and direct PDF differ");
            var path = store.TemporaryFilePath;
            store.Dispose(); Assert(path != null && !File.Exists(path), "Spill cleanup failed");
            Pass($"{sample.Id}: actual chart geometry against source values, serialized definition, {pageCount} pages, disk-backed byte-identical PDF and spill cleanup");
        }
        Console.WriteLine($"RESULT {cases}/{cases} ACTUAL SNAPSHOT PASS");
    }
}
