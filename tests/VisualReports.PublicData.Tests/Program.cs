using System.Security.Cryptography;
using System.Text.Json;
using VisualReports.Core;
using VisualReports.Engine;
using VisualReports.Pdf;
using VisualReports.Samples;
using static VisualReports.Samples.PublicDataRepository;

// TEST-ONLY sentinel values. Never checked into raw data or used by the Dashboard.
// These default tests do not qualify source authenticity. The explicit --actual mode uses frozen observations.
if (args.Length == 2 && args[0] == "--actual") { ActualSnapshotQualification.Run(args[1]); return; }
var dir=Path.Combine(Path.GetTempPath(),"vr-public-data-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(dir,"raw"));
var metadata=new List<object>();
var repo=new PublicDataRepository(dir);
var cases=0;
void Assert(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
void Pass(string message){cases++;Console.WriteLine("PASS "+message);}
void Reject(Action action,string message){try{action();}catch(InvalidDataException){Pass(message);return;}throw new InvalidOperationException("Unexpected acceptance: "+message);}
void Save(string id,string name,string url,object payload)
{
    var file="raw/"+name;var bytes=JsonSerializer.SerializeToUtf8Bytes(payload);File.WriteAllBytes(Path.Combine(dir,file),bytes);
    metadata.Add(new{id,url,finalUrl=url,file,status="DOWNLOADED",httpStatus=200,retrievedUtc="2005-01-01T00:00:00+00:00",sha256=Convert.ToHexStringLower(SHA256.HashData(bytes))});
}
object FactRow(int year,decimal value,string? start=null,string? end=null,string? filed=null,string form="10-K",string accn="TEST-ONLY") => new {start=start??$"{year-1}-07-01",end=end??$"{year}-06-30",val=value,form,accn,filed=filed??$"{year}-08-01",fy=year,fp="FY"};
object Concept(params object[] values)=>new{units=new Dictionary<string,object>{{"USD",values},{"EUR",new[]{FactRow(2003,999_000_000_000)}}}};
object GdpRow(string year,decimal? value)=>new{indicator=new{id="NY.GDP.MKTP.CD"},countryiso3code="USA",date=year,value};
object Rate(string date,string desc,string? value)=>new{record_date=date,security_type_desc="Marketable",security_desc=desc,avg_interest_rate_amt=value};
Snapshot InMemory(object obj)=>new(JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(obj)),new DateTimeOffset(2005,1,1,0,0,0,TimeSpan.Zero),new string('0',64));
try
{
    Reject(()=>repo.Load("SEC-MS","sec-microsoft-companyfacts.json",SecUrl),"Missing snapshot fails closed");
    var gaap=new Dictionary<string,object>{
        [Metrics[0].Tag]=Concept(FactRow(2001,1_000_000_000),FactRow(2002,2_000_000_000),FactRow(2003,3_000_000_000),FactRow(2003,4_000_000_000,filed:"2004-08-01"),FactRow(2003,99_000_000_000,filed:"2006-08-01"),FactRow(2003,999_000_000_000,start:"2003-04-01"),FactRow(2003,999_000_000_000,form:"10-Q")),
        [Metrics[1].Tag]=Concept(FactRow(2001,500_000_000),FactRow(2002,600_000_000),FactRow(2003,700_000_000),FactRow(2003,800_000_000,accn:"TEST-CONFLICT")),
        [Metrics[2].Tag]=Concept(new {end="2003-06-30",val=10_000_000_000L,form="10-K",filed="2003-08-01",accn="TEST-INSTANT",fy=2003,fp="FY"}),
        [Metrics[5].Tag]=Concept(FactRow(2003,-100_000_000))};
    Save("SEC-MS","sec-microsoft-companyfacts.json",SecUrl,new{cik=789019,facts=new Dictionary<string,object>{{"us-gaap",gaap}}});
    var gdpRows=Enumerable.Range(1994,10).Reverse().Select(y=>GdpRow(y.ToString(),y==1998?null:(decimal)(y-1990)*1_000_000_000_000m)).ToArray();
    Save("WB-GDP","worldbank-us-gdp.json",GdpUrl,new object[]{new{page=1,pages=1,total=10},gdpRows});
    var rateRows=new[]{Rate("2003-12-31","Treasury Bills","1.23"),Rate("2003-12-31","Treasury Bonds","2.00"),Rate("2003-11-30","Treasury Bills","1.00"),Rate("2003-11-30","Treasury Bonds",null),Rate("2003-10-31","Treasury Bonds","1.50"),Rate("2003-10-31","Unselected","999")};
    Save("TREASURY","treasury-average-interest-rates.json",TreasuryUrl,new{meta=new{count=rateRows.Length},data=rateRows});
    File.WriteAllText(Path.Combine(dir,"provenance.json"),JsonSerializer.Serialize(new{version=1,sources=metadata}));
    using(var sec=repo.Load("SEC-MS","sec-microsoft-companyfacts.json",SecUrl)){
        var years=PublicDataRepository.Microsoft(sec);Assert(years.Count==3&&years[^1].Facts["Revenue"]?.Value==4_000_000_000,"Annual selection failed");
        Assert(years[^1].Facts["Revenue"]?.Filed==new DateOnly(2004,8,1),"Comparative filing selection failed");Pass("SEC exact annual dates, USD, 10-K, latest eligible filed date and as-of exclusion");
        Assert(years[^1].Facts["Net income"] is null&&years[^1].Facts["Total liabilities"] is null,"Ambiguous fact not rejected");
        Assert(years[^1].Facts["Total assets"]?.Start is null&&years[^1].Facts["Total assets"]?.Value==10_000_000_000&&years[^1].Facts["Investing cash flow"]?.Value==-100_000_000,"Instant/signed selection failed");Pass("SEC missing/conflicting facts, instant and signed facts");
    }
    using(var wb=repo.Load("WB-GDP","worldbank-us-gdp.json",GdpUrl)){var rows=Gdp(wb);Assert(rows.Count==10&&rows[4].Value is null&&rows[^1].Value==13_000_000_000_000m,"GDP null or order failed");Pass("GDP annual order, current USD values and explicit null");}
    using(var wb=InMemory(new object[]{new{page=1,pages=2,total=10},gdpRows}))Reject(()=>Gdp(wb),"GDP truncated page rejected");
    using(var wb=InMemory(new object[]{new{page=1,pages=1,total=2},new[]{GdpRow("2003",1),GdpRow("2003",2)}}))Reject(()=>Gdp(wb),"GDP duplicate year rejected");
    using(var treasury=repo.Load("TREASURY","treasury-average-interest-rates.json",TreasuryUrl)){var groups=Rates(treasury);Assert(groups.Count==2&&groups[0].Description=="Treasury Bills"&&groups[0].Observations[^1].Value==1.23m&&groups[1].Observations[1].Value is null,"Treasury grouping failed");Pass("Treasury selected security types, monthly order, numeric strings, missing values and bounded subset");}
    using(var bad=InMemory(new{meta=new{count=2},data=new[]{Rate("2003-12-31","Treasury Bills","1"),Rate("2003-12-31","Treasury Bills","2")}}))Reject(()=>Rates(bad),"Treasury conflicting monthly records rejected");
    using(var wb=InMemory(new object[]{new{page=1,pages=1,total=1},new[]{new{indicator=new{id="OTHER"},countryiso3code="USA",date="2003",value=1}}}))Reject(()=>Gdp(wb),"Wrong GDP indicator rejected");
    using(var treasury=InMemory(new{meta=new{count=101},data=Enumerable.Range(0,101).Select(_=>Rate("2003-12-31","Treasury Bills","1")).ToArray()}))Reject(()=>Rates(treasury),"Treasury page beyond 100 rows rejected");
    using(var treasury=InMemory(new{meta=new{count=10},data=Enumerable.Range(0,10).Select(i=>Rate(new DateOnly(2003,12,1).AddMonths(-i).AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd"),"Treasury Bills","1")).ToArray()})){
        var series=Rates(treasury).Single();Assert(series.Observations.Count==8&&series.Observations[0].Period=="2003-05"&&series.Observations[^1].Period=="2003-12","Eight month selection failed");Pass("Treasury latest eight months bounded, chronological");}
    using(var sec=InMemory(new{cik=789019,facts=new Dictionary<string,object>{{"us-gaap",new Dictionary<string,object>{{Metrics[0].Tag,Concept(Enumerable.Range(1998,6).Select(y=>FactRow(y,1_000_000_000)).ToArray())}}}}})){
        var years=PublicDataRepository.Microsoft(sec);Assert(years.Count==5&&years[0].End.Year==1999&&years[^1].End.Year==2003,"Five year selection failed");Pass("SEC five-year bounded annual selection");}
    var reports=new[]{PublicDataShowcase.All[0] with {Execute=r=>CorporateTest(r)},PublicDataShowcase.All[1] with {Execute=r=>EconomyTest(r)}};
    void CorporateTest(ReportExecution r)=>PublicDataShowcase.Corporate(r,repo,"TEST ONLY - NOT PUBLIC DATA");
    void EconomyTest(ReportExecution r)=>PublicDataShowcase.Economy(r,repo,"TEST ONLY - NOT PUBLIC DATA");
    foreach(var sample in reports)
    {
        var recovered=DefinitionJson.FromJson(DefinitionJson.ToJson(sample.Definition));
        var report=sample.Run(recovered);var expected=sample.Id=="public-microsoft"?4:3;
        Assert(report.Pages.Count==expected,$"{sample.Id}: unexpected pagination {report.Pages.Count}");
        var texts=report.Pages.Select(p=>p.Operations.OfType<DrawText>().Select(t=>t.Text).ToArray()).ToArray();
        Assert(texts.All(page=>page.Any(t=>t.Contains("TEST ONLY")))&&texts.SelectMany(p=>p).Any(t=>t.Contains("Not available")),"Missing test stamp or missing data note");
        if(sample.Id=="public-microsoft")Assert(texts[1].Any(t=>t.Contains("FY 2003"))&&texts[1].Any(t=>t.Contains("Income statement"))&&texts[1].Any(t=>t.Contains("Balance sheet"))&&texts[1].Any(t=>t.Contains("Cash flows"))&&texts[1].Any(t=>t.Contains("4.00"))&&texts[1].Any(t=>t.Contains("2004-08-01")),"Corporate detail provenance/sections");
        else Assert(texts[0].Any(t=>t.Contains("13.00"))&&texts[1].Any(t=>t.Contains("1.23"))&&texts[2].Any(t=>t.Contains("not spot market yields")),"Economy units and values");
        var bytes=PdfWriter.ToBytes(report);
        using(var store=new HybridPageStore()){Assert(sample.RunTo(store,recovered)==expected,"streamed count");Assert(bytes.SequenceEqual(PdfWriter.ToBytes(store.AsComposedReport())),"PDF replay bytes differ");}
        if(args.Length==1){Directory.CreateDirectory(args[0]);File.WriteAllBytes(Path.Combine(args[0],sample.Id+"-TEST-ONLY.pdf"),bytes);File.WriteAllText(Path.Combine(args[0],sample.Id+".vr.json"),DefinitionJson.ToJson(sample.Definition));}
        Pass(sample.Id+": definition roundtrip, hierarchical order, chart/table data, conditional section, page count, streaming and direct PDF byte equivalence (test-only values)");
    }
    var raw=Path.Combine(dir,"raw","worldbank-us-gdp.json");File.AppendAllText(raw," ");Reject(()=>repo.Load("WB-GDP","worldbank-us-gdp.json",GdpUrl),"Modified raw snapshot rejected by hash");
    Assert(SampleCatalog.All.Any(s=>s.Id=="northwind-invoice")&&SampleCatalog.All.All(s=>!s.Id.StartsWith("public-")),"Old catalog mutated");Pass("Original Northwind and Designer gallery catalog unaffected");
    Console.WriteLine($"{cases}/{cases} PASS - TEST ONLY; actual snapshots qualified separately");
}
finally{Directory.Delete(dir,true);}
