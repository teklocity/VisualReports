using System.Globalization;
using VisualReports.Core;
using VisualReports.Engine;
using static VisualReports.Samples.PublicDataRepository;

namespace VisualReports.Samples;

/// <summary>Offline public-data samples, separate from the historic sample catalog.</summary>
/// <remarks>All acquisition, filtering, arithmetic and section sequencing are host responsibilities.
/// Missing or invalid snapshots fail closed without altering existing sample data.</remarks>
public static class PublicDataShowcase
{
    private static readonly RgbColor Navy = new(23, 48, 75), Teal = new(0, 104, 110), Slate = new(65, 83, 100), Pale = new(230, 241, 244), Rule = new(213, 225, 232);
    /// <summary>Stable sample IDs; loading a report requires a hash-verified local source snapshot.</summary>
    public static IReadOnlyList<SampleCase> All { get; } = Array.AsReadOnly(new[] {
        new SampleCase("public-microsoft", "Microsoft | annual financial review", "Public-data showcase - SEC annual company facts; offline snapshot required. Fiscal year / statement / metric hierarchy.", Layout("Microsoft annual financial review"), r => Corporate(r, Default())),
        new SampleCase("public-economy", "U.S. economy | GDP and Treasury rates", "Public-data showcase - World Bank GDP and Treasury average interest rates; offline snapshots required. Separate units and periods.", Layout("U.S. economic executive dashboard"), r => Economy(r, Default()))
    });
    private static TextField Text(string name, double x, double y, double w, double h, double size = 10, bool bold = false, string value = "", RgbColor? color = null, TextJustification align = TextJustification.Left) =>
        new(name, new(x,y,w,h), size, value, true, bold, Justification: align, ForeColor: color ?? Navy);
    private static ReportDefinition Layout(string title) => new(title, new(612,792,42,42,42,42), [
        new("Masthead", 78, [Text("Eyebrow",0,0,528,16,9,true,color:Teal), Text("Title",0,20,528,31,22,true), Text("Subtitle",0,52,528,20,10,color:Slate), new LineField("Rule",new(0,76,528,0),Teal,2)]),
        new("Kpi", 69, [new RectangleField("Fill",new(0,8,528,52),Pale,BorderVisible:false), Text("Caption",12,15,245,17,9,true,color:Teal), Text("Number",12,33,255,24,18,true), Text("Context",282,17,232,36,10,color:Slate)]),
        new("Plot", 215, [Text("Caption",0,0,528,19,11,true), new ChartField("Chart",new(0,24,528,185),ChartKind.Column,ShowLegend:true,GridLines:true)]),
        new("Group", 31, [new RectangleField("Fill",new(0,5,528,22),Pale,BorderVisible:false),Text("Title",9,8,510,17,11,true,color:Teal)]),
        new("TableHeader", 22, [Text("Left",5,3,260,16,9,true,color:Slate),Text("Right",270,3,250,16,9,true,color:Slate,align:TextJustification.Right),new LineField("Rule",new(0,21,528,0),Teal,1)]),
        new("Row", 21, [Text("Label",5,3,264,18,10),Text("Value",270,3,250,18,10,true,align:TextJustification.Right),new LineField("Rule",new(0,20,528,0),Rule,.6)]),
        new("FactRow", 49, [Text("Label",5,3,264,18,10,true),Text("Value",270,3,250,18,11,true,align:TextJustification.Right),Text("Tag",5,21,515,12,8,color:Slate),Text("Filing",5,34,515,12,8,color:Slate),new LineField("Rule",new(0,48,528,0),Rule,.6)]),
        new("Note", 43, [Text("Text",0,5,528,34,9,color:Slate)]),
        new("Warning", 38, [new RectangleField("Fill",new(0,3,528,31),new RgbColor(250,242,220),BorderVisible:false),Text("Text",8,8,512,24,9,true,color:Navy)]),
        new("Footer", 24, [new LineField("Rule",new(0,0,528,0),Rule,1),Text("Source",0,6,460,15,8,color:Slate),Text("Page",465,6,63,15,8,color:Slate,align:TextJustification.Right)])
    ]);
    private static string F(decimal? value, decimal divisor = 1, string format = "N2") => value.HasValue ? (value.Value/divisor).ToString(format,CultureInfo.InvariantCulture) : "Not available";
    private static string DateText(DateOnly d) => d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    private static void Emit(ReportExecution r, string section, params (string Field, object? Value)[] values)
    {
        foreach (var (field, value) in values) r.SetValue(section,field,value);
        r.PrintSection(section);
    }
    private static void Footer(ReportExecution r, string label)
    {
        r.SetPageFooter("Footer");
        r.PrintFooter += page => Emit(page,"Footer",("Source",label),("Page",$"Page {page.PageNumber}"));
    }
    private static void Heading(ReportExecution r,string title,string subtitle,string label) => Emit(r,"Masthead",("Eyebrow",label),("Title",title),("Subtitle",subtitle));
    private static void Note(ReportExecution r,string value) => Emit(r,"Note",("Text",value));
    private static void Warning(ReportExecution r,string value) => Emit(r,"Warning",("Text",value));
    private static void Group(ReportExecution r,string title) => Emit(r,"Group",("Title",title));
    private static void Row(ReportExecution r,string label,string value) => Emit(r,"Row",("Label",label),("Value",value));
    private static void Table(ReportExecution r,string label,string value) => Emit(r,"TableHeader",("Left",label),("Right",value));
    private static void Plot(ReportExecution r,string title,IEnumerable<Observation> observations,decimal divisor=1)
    {
        var pts=observations.Where(o=>o.Value.HasValue).Select(o=>new ChartPoint(o.Period,(double)(o.Value!.Value/divisor))).ToArray();
        if (pts.Length==0 || pts.All(p=>p.Value==0)) { Warning(r,"Chart omitted: no nonzero reported values; see table."); return; }
        Emit(r,"Plot",("Caption",title),("Chart",new ChartData(pts,allowSigned:true)));
    }
    private static string Stamp(string source, Snapshot s) => $"{source} | retrieved {s.Retrieved:yyyy-MM-dd} UTC | SHA256 {s.Hash[..12]}";
    // Test-only callers can explicitly request a TEST ONLY stamp; runtime catalog never does.
    internal static void Corporate(ReportExecution r,PublicDataRepository repository,string label="REAL PUBLIC DATA")
    {
        using var source=repository.Load("SEC-MS","sec-microsoft-companyfacts.json",SecUrl);
        var years=PublicDataRepository.Microsoft(source);
        Footer(r,$"{label} | SEC EDGAR | Microsoft CIK 789019");
        var newest=years[^1]; var previous=years[^2];
        Heading(r,"Microsoft | financial review",$"Annual periods ended June 30, {years[0].End.Year}-{newest.End.Year} | USD billions",label);
        var rev=newest.Facts["Revenue"]?.Value; var prior=previous.Facts["Revenue"]?.Value;
        var change=rev.HasValue && prior is >0 && previous.End.Year+1==newest.End.Year ? $"Year-on-year nominal change: {F((rev-prior)/prior*100)}%" : "Year-on-year comparison not available";
        Emit(r,"Kpi",("Caption",$"FY {newest.End.Year} REVENUE (USD bn)"),("Number",F(rev,1_000_000_000m)),("Context",change));
        Plot(r,"Annual revenue | USD billions",years.Select(y=>new Observation(y.End.Year.ToString(CultureInfo.InvariantCulture),y.Facts["Revenue"]?.Value)),1_000_000_000m);
        Plot(r,"Annual net income | USD billions",years.Select(y=>new Observation(y.End.Year.ToString(CultureInfo.InvariantCulture),y.Facts["Net income"]?.Value)),1_000_000_000m);
        Note(r,Stamp("SEC companyfacts",source)+". Annual 10-K USD facts; latest eligible filing per tag/period, no quarterly rollups.");
        foreach(var year in years.Reverse())
        {
            r.PrintNewPage();
            Heading(r,$"FY {year.End.Year} | statement detail",$"Fiscal year ended {DateText(year.End)} | amounts in USD billions",label);
            foreach(var group in Metrics.GroupBy(m=>m.Group))
            {
                Group(r,group.Key); // year > statement > repeated metric detail
                foreach(var metric in group)
                {
                    var fact=year.Facts[metric.Label];
                    Emit(r,"FactRow",("Label",metric.Label),("Value",F(fact?.Value,1_000_000_000m)),
                        ("Tag",fact is null ? "No unambiguous eligible USD fact" : $"us-gaap:{fact.Tag} | USD"),
                        ("Filing",fact is null ? "Not inferred or substituted" : $"{fact.Form} filed {DateText(fact.Filed)} | accession {fact.Accession} | period {(fact.Start is {} start ? DateText(start)+" to " : "")}{DateText(fact.End)}"));
                }
            }
            if(year.Facts.Values.Any(f=>f is null)) Warning(r,"Missing or conflicting facts are shown as Not available; no estimated values.");
            Note(r,Stamp("SEC EDGAR",source)+". Values are rounded for display only; raw facts preserve fy, fp and accession.");
        }
    }
    internal static void Economy(ReportExecution r,PublicDataRepository repository,string label="REAL PUBLIC DATA")
    {
        using var gdpSource=repository.Load("WB-GDP","worldbank-us-gdp.json",GdpUrl);
        using var rateSource=repository.Load("TREASURY","treasury-average-interest-rates.json",TreasuryUrl);
        var gdp=Gdp(gdpSource); var rates=Rates(rateSource);
        Footer(r,$"{label} | World Bank / U.S. Treasury Fiscal Data");
        Heading(r,"U.S. economy | nominal GDP",$"World Bank WDI | NY.GDP.MKTP.CD | annual {gdp[0].Period}-{gdp[^1].Period}",label);
        var last=gdp[^1];var prior=gdp[^2];
        var change=last.Value.HasValue && prior.Value is >0 ? $"Annual nominal change: {F((last.Value-prior.Value)/prior.Value*100)}%" : "Annual change not available";
        Emit(r,"Kpi",("Caption",$"{last.Period} GDP (current USD tn)"),("Number",F(last.Value,1_000_000_000_000m)),("Context",change));
        Plot(r,"Nominal GDP | current USD trillions",gdp,1_000_000_000_000m);
        Table(r,"Calendar year","Current USD trillions");
        foreach(var observation in gdp) Row(r,observation.Period,F(observation.Value,1_000_000_000_000m));
        if(gdp.Any(o=>o.Value is null)) Warning(r,"Missing years are listed as Not available and omitted from the chart.");
        Note(r,Stamp("World Bank WDI",gdpSource)+". Nominal current USD, not real GDP; no estimates for missing years.");
        foreach(var type in rates.GroupBy(g=>g.Type))
            foreach(var series in type)
            {
                r.PrintNewPage();
                Heading(r,$"U.S. Treasury | {series.Description}","Monthly average interest rates | percent, not spot market yields",label);
                Group(r,type.Key+" / "+series.Description);
                var newest=series.Observations[^1];var previous=series.Observations.Count>=2 ? series.Observations[^2] : null;
                var delta=previous?.Value is not null && newest.Value is not null && Date( previous.Period+"-01").AddMonths(1)==Date(newest.Period+"-01") ? $"Monthly change: {F(newest.Value-previous.Value)} percentage points" : "Monthly change not available";
                Emit(r,"Kpi",("Caption",$"{newest.Period} AVERAGE RATE (%)"),("Number",F(newest.Value)),("Context",delta));
                Plot(r,"Reported average interest rate | percent",series.Observations);
                Table(r,"Observation month","Average rate (%)");
                foreach(var item in series.Observations) Row(r,item.Period,F(item.Value));
                if(series.Observations.Any(o=>o.Value is null)) Warning(r,"Missing rate observations are not imputed.");
                Note(r,Stamp("Treasury Fiscal Data",rateSource)+". First 100 records, up to 8 months per security. Partial oldest month and absent categories are not extrapolated.");
            }
    }
}
