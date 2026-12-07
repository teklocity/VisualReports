using System.Net;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.StaticFiles;

if (args.Length is < 1 or > 2 || !File.Exists(Path.Combine(args[0], "index.html")))
{
    Console.Error.WriteLine("Supply the generated DocFX site directory containing index.html.");
    return 2;
}
var port = 8081;
if (args.Length == 2 && (!int.TryParse(args[1], out port) || port is < 1024 or > 65535))
{
    Console.Error.WriteLine("Port must be between 1024 and 65535.");
    return 2;
}
var site = Path.GetFullPath(args[0]);
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], ContentRootPath = site });
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));
using var files = new PhysicalFileProvider(site);
var app = builder.Build();
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
var types = new FileExtensionContentTypeProvider();
types.Mappings[".yml"] = "application/yaml";
app.UseStaticFiles(new StaticFileOptions { FileProvider = files, ContentTypeProvider = types, OnPrepareResponse = context => { context.Context.Response.Headers.CacheControl = "no-store"; } });
// No directory browsing, upload, API, or remote listener.
await app.StartAsync();
Console.WriteLine($"Private documentation review: http://127.0.0.1:{port}/ (Ctrl+C to stop)");
await app.WaitForShutdownAsync();
return 0;
