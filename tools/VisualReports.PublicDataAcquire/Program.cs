using System.IO.Compression;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

// Explicit developer utility only; no dependencies on the engine, runtime samples or preview.
// Never persists the SEC contact address. No network on sample launch.
var manifestPath = Path.Combine(AppContext.BaseDirectory, "data-source-manifest.json");
var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllBytes(manifestPath), JsonOptions.Value)
    ?? throw new InvalidDataException("Missing acquisition manifest.");
var sources = manifest.Sources.Where(x => x.Required).ToArray();
if (sources.Length != 3 || sources.Select(s=>s.Id).Distinct().Count()!=3 || !sources.Select(s=>s.Id).ToHashSet().SetEquals(["SEC-MS","WB-GDP","TREASURY"]))
    throw new InvalidDataException("Expected the three required sources.");
foreach (var source in sources) Acquisition.ValidateSource(source);
if (args.SequenceEqual(["--self-test"])) { await Acquisition.SelfTest(sources); return 0; }
if (args.Length != 0) { Console.Error.WriteLine("Run without arguments for actual acquisition, or --self-test for transport tests."); return 2; }
Console.Write("SEC fair-access contact email (your real contact; not saved): ");
var contact=Console.ReadLine()?.Trim();
if (!MailAddress.TryCreate(contact, out var email) || email.Address != contact || contact.Any(c=>c<33 || c>126))
{ Console.Error.WriteLine("A valid owner contact address is required. No requests were made."); return 2; }
var output = Path.Combine(Directory.GetCurrentDirectory(), $"PublicData-Snapshot-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}");
if (Directory.Exists(output) || File.Exists(output+".zip")) throw new IOException("Output collision; no previous evidence overwritten.");
Directory.CreateDirectory(Path.Combine(output,"raw"));
using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect=false, AutomaticDecompression=DecompressionMethods.None }) { Timeout=Timeout.InfiniteTimeSpan };
var results=new List<Result>();
foreach (var source in sources)
{
    var result=await Acquisition.Fetch(http,source,output,contact);
    results.Add(result);
    Console.WriteLine($"{result.Id}: {result.Status} | HTTP {result.HttpStatus?.ToString() ?? "no response"} | {result.Error ?? result.Sha256}");
    await Task.Delay(500);
}
File.WriteAllBytes(Path.Combine(output,"provenance.json"), JsonSerializer.SerializeToUtf8Bytes(new { version=1, sources=results }, JsonOptions.Value));
ZipFile.CreateFromDirectory(output,output+".zip",CompressionLevel.Optimal,false);
Console.WriteLine($"Upload: {output}.zip (also if a source is BLOCKED)");
return results.All(r=>r.Status=="DOWNLOADED") ? 0 : 1;

internal static class JsonOptions
{
    internal static readonly JsonSerializerOptions Value=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true,WriteIndented=true};
}
internal sealed record Manifest(Source[] Sources);
internal sealed record Source(string Id,bool Required,string Url,[property:JsonPropertyName("proposed_file")] string ProposedFile);
internal sealed record Result(string Id,string Url,string File,string Status,string? FinalUrl=null,DateTimeOffset? RetrievedUtc=null,int? HttpStatus=null,string? Sha256=null,long? Bytes=null,string? ContentType=null,string? Error=null);
internal static class Acquisition
{
    private const int MaxBytes=32*1024*1024;
    internal static void ValidateSource(Source source)
    {
        var expected=source.Id switch {
            "SEC-MS"=>("https://data.sec.gov/api/xbrl/companyfacts/CIK0000789019.json","sec-microsoft-companyfacts.json"),
            "WB-GDP"=>("https://api.worldbank.org/v2/country/US/indicator/NY.GDP.MKTP.CD?format=json&per_page=100","worldbank-us-gdp.json"),
            "TREASURY"=>("https://api.fiscaldata.treasury.gov/services/api/fiscal_service/v2/accounting/od/avg_interest_rates?sort=-record_date&page%5Bsize%5D=100","treasury-average-interest-rates.json"),
            _=>throw new InvalidDataException("Unexpected source")};
        if (source.Url!=expected.Item1 || source.ProposedFile!="data/real-world/raw/"+expected.Item2) throw new InvalidDataException("Source manifest differs from approved endpoint/path.");
    }
    internal static async Task<Result> Fetch(HttpClient client,Source source,string output,string contact)
    {
        ValidateSource(source);
        var file="raw/"+Path.GetFileName(source.ProposedFile);
        var result=new Result(source.Id,source.Url,file,"BLOCKED");
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,source.Url);
            // SEC's identifying UA requires a real contact address. The address is not persisted.
            var userAgent = source.Id=="SEC-MS" ? $"TEKlocity VisualReports-SampleAcquisition/1.0 {contact}" : "TEKlocity VisualReports-SampleAcquisition/1.0";
            if(!request.Headers.TryAddWithoutValidation("User-Agent",userAgent)) throw new InvalidDataException("Could not set acquisition User-Agent.");
            request.Headers.Accept.ParseAdd("application/json");
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
            result=result with {HttpStatus=(int)response.StatusCode, FinalUrl=response.RequestMessage?.RequestUri?.AbsoluteUri, RetrievedUtc=DateTimeOffset.UtcNow, ContentType=response.Content.Headers.ContentType?.MediaType};
            if(response.StatusCode!=HttpStatusCode.OK || response.RequestMessage?.RequestUri!=new Uri(source.Url))
                return result with {Error="Unexpected HTTP status or final URI; no replacement source requested."};
            if(response.Content.Headers.ContentLength>MaxBytes) return result with {Error="Response exceeds 32 MiB bound."};
            await using var stream=await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer=new MemoryStream(); var chunk=new byte[64*1024]; int n;
            while((n=await stream.ReadAsync(chunk,timeout.Token))!=0)
            {
                if(buffer.Length+n>MaxBytes) return result with {Error="Response exceeds 32 MiB bound."};
                buffer.Write(chunk,0,n);
            }
            var bytes=buffer.ToArray();
            using var doc=JsonDocument.Parse(bytes);
            ValidateEnvelope(source.Id,doc.RootElement);
            var path=Path.Combine(output,file);
            var staging=path+".partial";
            try { File.WriteAllBytes(staging,bytes); File.Move(staging,path); }
            finally { if(File.Exists(staging)) File.Delete(staging); }
            return result with {Status="DOWNLOADED",Bytes=bytes.LongLength,Sha256=Convert.ToHexStringLower(SHA256.HashData(bytes))};
        }
        catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException or IOException or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            // Keep diagnostics without persisting the owner email even if a provider echoes it.
            return result with {Error=$"{ex.GetType().Name}: {ex.Message.Replace(contact,"[contact redacted]",StringComparison.OrdinalIgnoreCase)}"};
        }
    }
    private static void ValidateEnvelope(string id,JsonElement root)
    {
        var valid=id switch {
            "SEC-MS"=>root.GetProperty("cik").ToString()=="789019" && root.GetProperty("facts").GetProperty("us-gaap").ValueKind==JsonValueKind.Object,
            "WB-GDP"=>root.GetArrayLength()==2 && root[0].GetProperty("pages").ValueKind is JsonValueKind.Number or JsonValueKind.String && root[1].ValueKind==JsonValueKind.Array,
            "TREASURY"=>root.GetProperty("data").ValueKind==JsonValueKind.Array && root.GetProperty("meta").ValueKind==JsonValueKind.Object,
            _=>false};
        if(!valid) throw new InvalidDataException("Unexpected upstream envelope/schema.");
    }
    internal static async Task SelfTest(Source[] sources)
    {
        // Local mocked HTTP only, test envelopes are not financial datasets or retained snapshots.
        var temp=Path.Combine(Path.GetTempPath(),"vr-acquisition-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Path.Combine(temp,"raw"));
        try
        {
            var source=sources.Single(s=>s.Id=="WB-GDP");
            using var good=new HttpClient(new Stub(HttpStatusCode.OK,"[{\"pages\":1},[]]"));
            var result=await Fetch(good,source,temp,"test@example.invalid");
            if(result.Status!="DOWNLOADED" || result.HttpStatus!=200 || result.Sha256!=Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(temp,result.File))))) throw new Exception("Hash/byte retention failed.");
            File.Delete(Path.Combine(temp,result.File));Console.WriteLine("PASS mocked HTTP 200, raw-byte hash and provenance");
            using var denied=new HttpClient(new Stub(HttpStatusCode.Forbidden,"denied"));
            result=await Fetch(denied,source,temp,"test@example.invalid");
            if(result.Status!="BLOCKED" || result.HttpStatus!=403 || File.Exists(Path.Combine(temp,result.File))) throw new Exception("HTTP rejection failed.");
            Console.WriteLine("PASS mocked HTTP 403 fails closed");
            using var malformed=new HttpClient(new Stub(HttpStatusCode.OK,"{}"));
            result=await Fetch(malformed,source,temp,"test@example.invalid");
            if(result.Status!="BLOCKED" || File.Exists(Path.Combine(temp,result.File))) throw new Exception("Schema rejection failed.");
            Console.WriteLine("PASS mocked invalid schema fails closed");
            var sec=sources.Single(s=>s.Id=="SEC-MS");
            using var secMock=new HttpClient(new Stub(HttpStatusCode.OK,"{\"cik\":789019,\"facts\":{\"us-gaap\":{}}}","test@example.invalid"));
            result=await Fetch(secMock,sec,temp,"test@example.invalid");
            if(result.Status!="DOWNLOADED" || JsonSerializer.Serialize(result).Contains("test@example.invalid",StringComparison.Ordinal)) throw new Exception("SEC contact header or redaction contract failed.");
            Console.WriteLine("PASS mocked SEC contact header and no contact in provenance");
        }
        finally{Directory.Delete(temp,true);}
    }
    private sealed class Stub(HttpStatusCode code,string body,string? requiredContact=null):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            if(requiredContact is not null && (!request.Headers.TryGetValues("User-Agent",out var headers) || !string.Join(" ",headers).Contains(requiredContact,StringComparison.Ordinal))) throw new Exception("Mock SEC identifying User-Agent missing.");
            return Task.FromResult(new HttpResponseMessage(code){RequestMessage=request,Content=new StringContent(body)});
        }
    }
}
