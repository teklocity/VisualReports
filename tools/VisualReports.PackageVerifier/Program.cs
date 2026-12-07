using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml.Linq;

// PRIVATE engineering verifier: .NET SDK only, no Python, no package publication.
// Usage: dotnet run --project tools/VisualReports.PackageVerifier -- <feed-directory> <source-root> <version>
if (args.Length is not 3 and not 4 || (args.Length == 4 && args[3] != "--include-winforms"))
{
    Console.Error.WriteLine("Usage: VisualReports.PackageVerifier <feed-directory> <source-root> <version> [--include-winforms]");
    return 2;
}
var feed = Path.GetFullPath(args[0]);
var source = Path.GetFullPath(args[1]);
var version = args[2];
var errors = new List<string>();
if (!Directory.Exists(feed) || !File.Exists(Path.Combine(source, "LICENSE")))
{
    Console.Error.WriteLine("Missing feed directory or source root; qualification blocked.");
    return 2;
}
var projects = new List<string> { "Core", "Charts", "Engine", "Pdf", "Rendering.Skia", "Printing.Windows", "Preview.Avalonia" };
var includeWinForms = args.Length == 4;
if (includeWinForms) projects.Add("Preview.WinForms");
var expected = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
{
    ["Core"] = [],
    ["Charts"] = ["TEKlocity.VisualReports.Core"],
    ["Engine"] = ["TEKlocity.VisualReports.Core", "TEKlocity.VisualReports.Charts"],
    ["Pdf"] = ["TEKlocity.VisualReports.Engine"],
    ["Rendering.Skia"] = ["TEKlocity.VisualReports.Engine", "SkiaSharp", "SkiaSharp.NativeAssets.Linux",
        "SkiaSharp.NativeAssets.macOS", "SkiaSharp.NativeAssets.Win32"],
    ["Printing.Windows"] = ["TEKlocity.VisualReports.Engine", "TEKlocity.VisualReports.Rendering.Skia"],
    ["Preview.Avalonia"] = ["Avalonia", "TEKlocity.VisualReports.Core", "TEKlocity.VisualReports.Engine",
        "TEKlocity.VisualReports.Pdf", "TEKlocity.VisualReports.Rendering.Skia",
        "TEKlocity.VisualReports.Printing.Windows"],
    ["Preview.WinForms"] = ["TEKlocity.VisualReports.Engine", "TEKlocity.VisualReports.Pdf",
        "TEKlocity.VisualReports.Rendering.Skia", "TEKlocity.VisualReports.Printing.Windows"]
};
var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (var project in projects)
{
    var id = "TEKlocity.VisualReports." + project;
    var path = Path.Combine(feed, $"{id}.{version}.nupkg");
    if (!File.Exists(path)) { errors.Add($"MISSING {Path.GetFileName(path)}"); continue; }
    seen.Add(Path.GetFullPath(path));
    try
    {
        using var archive = ZipFile.OpenRead(path);
        var entries = archive.Entries.ToDictionary(x => x.FullName, StringComparer.OrdinalIgnoreCase);
        var legalFiles = new List<(string, string)>
        {
            ("LICENSE", "LICENSE"), ("NOTICE", "NOTICE"),
            ("legal/THIRD-PARTY-NOTICES.md", "third_party/THIRD-PARTY-NOTICES.md"),
            ("legal/MIT-LICENSE.txt", "third_party/licenses/MIT-LICENSE.txt"),
            ("legal/ANGLE-LICENSE.txt", "third_party/licenses/ANGLE-LICENSE.txt")
        };
        if (version == "1.0.0")
        {
            legalFiles.Add(("legal/VENDOR-NOTICE-SUPPLEMENT.md", "third_party/VENDOR-NOTICE-SUPPLEMENT.md"));
            legalFiles.Add(("legal/vendor-inventory.json", "third_party/licenses/vendor-inventory.json"));
            foreach (var vendor in Directory.GetFiles(Path.Combine(source, "third_party/licenses/vendor")))
                legalFiles.Add(("legal/vendor/" + Path.GetFileName(vendor), "third_party/licenses/vendor/" + Path.GetFileName(vendor)));
        }
        foreach (var (file, refFile) in legalFiles)
        {
            if (!entries.TryGetValue(file, out var item)) { errors.Add(id + ": missing " + file); continue; }
            using var s = item.Open();
            using var memory = new MemoryStream();
            s.CopyTo(memory);
            if (!memory.ToArray().SequenceEqual(File.ReadAllBytes(Path.Combine(source, refFile))))
                errors.Add(id + ": changed legal content " + file);
        }
        var tfm = project == "Preview.WinForms" ? "net10.0-windows7.0" : "net10.0";
        foreach (var file in new[] { "README.SDK.md", $"lib/{tfm}/VisualReports.{project}.dll",
            $"lib/{tfm}/VisualReports.{project}.xml" })
            if (!entries.ContainsKey(file)) errors.Add(id + ": missing " + file);
        // Verify actual CLR assembly identity, not merely that a file named .dll exists.
        // This prevents a renamed/unrelated binary or dummy placeholder from qualifying.
        var assemblyPath = $"lib/{tfm}/VisualReports.{project}.dll";
        if (entries.TryGetValue(assemblyPath, out var assemblyEntry))
        {
            try
            {
                using var payload = new MemoryStream();
                using (var content = assemblyEntry.Open()) content.CopyTo(payload);
                payload.Position = 0;
                using var pe = new PEReader(payload);
                if (!pe.HasMetadata) throw new InvalidDataException("not a managed .NET assembly");
                var metadata = pe.GetMetadataReader();
                if (!metadata.IsAssembly) throw new InvalidDataException("not a CLR assembly");
                var name = metadata.GetString(metadata.GetAssemblyDefinition().Name);
                if (name != "VisualReports." + project)
                    throw new InvalidDataException("assembly identity mismatch: " + name);
                // Framework isolation is a binary contract, not just a .nuspec convention.
                // The native WinForms viewer must NEVER depend on Avalonia UI assemblies.
                if (project == "Preview.WinForms")
                {
                    var references = metadata.AssemblyReferences
                        .Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name))
                        .ToArray();
                    if (!references.Contains("System.Windows.Forms", StringComparer.OrdinalIgnoreCase))
                        throw new InvalidDataException("native WinForms UI assembly reference is absent");
                    if (references.Any(reference => reference.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException("native WinForms binary unexpectedly references Avalonia UI");
                }
            }
            catch (Exception ex) { errors.Add(id + ": invalid managed DLL: " + ex.Message); }
        }
        var externalAssemblies = entries.Keys.Where(x => x.StartsWith("lib/", StringComparison.OrdinalIgnoreCase)
            && x.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
            && !x.Equals($"lib/{tfm}/VisualReports.{project}.dll", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (externalAssemblies.Length != 0) errors.Add(id + ": duplicate/foreign assemblies " + string.Join(',', externalAssemblies));
        var nuspecEntry = entries.Values.SingleOrDefault(x => x.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        if (nuspecEntry is null) { errors.Add(id + ": missing nuspec"); continue; }
        using var nuspecStream = nuspecEntry.Open();
        var xml = XDocument.Load(nuspecStream);
        XNamespace ns = xml.Root?.Name.Namespace ?? XNamespace.None;
        var meta = xml.Root?.Element(ns + "metadata");
        if (meta?.Element(ns + "id")?.Value != id || meta.Element(ns + "version")?.Value != version
            || meta.Element(ns + "license")?.Value != "Apache-2.0")
            errors.Add(id + ": wrong package identity, version or license");
        var deps = meta?.Element(ns + "dependencies")?.Descendants(ns + "dependency").ToList() ?? [];
        var names = deps.Select(x => (string?)x.Attribute("id") ?? "").Order(StringComparer.OrdinalIgnoreCase).ToArray();
        var expectedNames = expected[project].Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (!names.SequenceEqual(expectedNames, StringComparer.OrdinalIgnoreCase))
            errors.Add(id + ": dependency graph mismatch: " + string.Join(",", names));
        foreach (var dep in deps)
        {
            var depName = (string?)dep.Attribute("id") ?? "";
            var requested = (string?)dep.Attribute("version") ?? "";
            var pinned = depName.StartsWith("TEKlocity.VisualReports.", StringComparison.OrdinalIgnoreCase)
                ? version : depName == "Avalonia" ? "12.1.2" : "3.119.4";
            if (requested != pinned) errors.Add(id + ": dependency version mismatch: " + depName + " = " + requested);
        }
        if (meta?.Element(ns + "dependencies")?.Elements(ns + "group").Any(g => (string?)g.Attribute("targetFramework") != tfm) == true)
            errors.Add(id + ": unsupported target group");
        Console.WriteLine($"PASS {id} {version} ({deps.Count} declared dependencies)");
    }
    catch (Exception ex) { errors.Add(id + ": " + ex.Message); }
}
foreach (var unexpected in Directory.GetFiles(feed, "*.nupkg"))
    if (!seen.Contains(Path.GetFullPath(unexpected))) errors.Add("Unexpected package in first-party feed: " + Path.GetFileName(unexpected));
if (errors.Count > 0)
{
    foreach (var error in errors) Console.Error.WriteLine("FAIL " + error);
    return 1;
}
Console.WriteLine(includeWinForms
    ? "PASS eight PRIVATE NuGet SDK packages: native WinForms target/dependencies/legal payload. Native Windows GUI acceptance and production approval remain separate."
    : "PASS seven PRIVATE NuGet SDK packages: original API/dependency graphs preserved; native WinForms package not present/approved.");
return 0;
