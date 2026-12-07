using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// Inspect declared CLR API without loading or executing target assemblies.
// Framework/dependency resolution is separate from this declared-member inventory.
if (args.Length != 2) throw new ArgumentException("Usage: ApiInventory <assembly-directory> <output.json>");
var directory = Path.GetFullPath(args[0]);
var inputs = Directory.GetFiles(directory, "VisualReports.*.dll").Order().ToArray();
if (inputs.Length == 0) throw new InvalidOperationException("No API assemblies supplied.");
var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
var refs = platform.Concat(Directory.GetFiles(directory, "*.dll"))
    .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).Select(g => g.Last())
    .Select(p => MetadataReference.CreateFromFile(p)).ToArray();
var compilation = CSharpCompilation.Create("ApiInventory", references: refs,
    options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, metadataImportOptions: MetadataImportOptions.Public));
var result = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
static bool Visible(ISymbol s) => s.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;
foreach (var input in inputs)
{
    var reference = refs.Single(r => r.FilePath == input);
    var assembly = compilation.GetAssemblyOrModuleSymbol(reference) as IAssemblySymbol ?? throw new InvalidOperationException(input);
    var ids = new SortedSet<string>(StringComparer.Ordinal);
    void Add(ISymbol s)
    {
        var id = s.GetDocumentationCommentId() ?? throw new InvalidOperationException($"No documentation ID: {s}");
        ids.Add(id);
    }
    void VisitType(INamedTypeSymbol t)
    {
        if (!Visible(t)) return;
        Add(t);
        foreach (var member in t.GetMembers())
        {
            if (member is INamedTypeSymbol nested) { VisitType(nested); continue; }
            if (!Visible(member)) continue;
            if (member is IMethodSymbol m && m.MethodKind is not (MethodKind.Ordinary or MethodKind.Constructor or MethodKind.UserDefinedOperator or MethodKind.Conversion)) continue;
            if (member is IFieldSymbol { AssociatedSymbol: not null }) continue;
            if (member is IMethodSymbol or IPropertySymbol or IEventSymbol or IFieldSymbol) Add(member);
        }
    }
    void VisitNamespace(INamespaceSymbol n)
    {
        foreach (var t in n.GetTypeMembers()) VisitType(t);
        foreach (var child in n.GetNamespaceMembers()) VisitNamespace(child);
    }
    VisitNamespace(assembly.GlobalNamespace);
    if (ids.Count == 0) throw new InvalidOperationException($"Empty API: {input}");
    result.Add(assembly.Name, ids);
    Console.WriteLine($"{assembly.Name}: {ids.Count} declared visible IDs");
}
File.WriteAllText(args[1], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine);
