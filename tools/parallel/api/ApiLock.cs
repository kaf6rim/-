using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

// Export public and inheritable declarations. Resolve partial types, aliases,
// optional values and implicit enum numbers with the SDK's C# compiler.
static class ApiLock
{
    static readonly StringComparer Ord = StringComparer.Ordinal;
    static readonly SymbolDisplayFormat Signature = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeVariance |
            SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers |
            SymbolDisplayMemberOptions.IncludeType | SymbolDisplayMemberOptions.IncludeContainingType |
            SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeConstantValue |
            SymbolDisplayMemberOptions.IncludeRef,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName |
            SymbolDisplayParameterOptions.IncludeParamsRefOut | SymbolDisplayParameterOptions.IncludeDefaultValue |
            SymbolDisplayParameterOptions.IncludeExtensionThis,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        kindOptions: SymbolDisplayKindOptions.IncludeTypeKeyword | SymbolDisplayKindOptions.IncludeMemberKeyword,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    static IEnumerable<string> PublicApi(INamespaceOrTypeSymbol parent)
    {
        foreach (var member in parent.GetMembers())
        {
            if (member is INamespaceSymbol ns) {
                foreach (var row in PublicApi(ns)) yield return row;
                continue;
            }
            if (member.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal)) continue;
            if (member is INamedTypeSymbol t) {
                var bases = t.Interfaces.Select(i=>i.ToDisplayString()).OrderBy(x=>x,Ord).ToList();
                if (t.EnumUnderlyingType!=null) bases.Insert(0,t.EnumUnderlyingType.ToDisplayString());
                else if (t.TypeKind==TypeKind.Class && t.BaseType is {SpecialType:not SpecialType.System_Object} b)
                    bases.Insert(0,b.ToDisplayString());
                string access=t.DeclaredAccessibility switch {
                    Accessibility.Public=>"public ",Accessibility.Protected=>"protected ",_=>"protected internal "
                };
                string modifier=t.TypeKind!=TypeKind.Class?"":t.IsStatic?"static ":t.IsSealed?"sealed ":t.IsAbstract?"abstract ":"";
                yield return access+modifier+t.ToDisplayString(Signature)+(bases.Count>0?" : "+string.Join(", ",bases):"");
                if (t.TypeKind!=TypeKind.Delegate)
                    foreach (var row in PublicApi(t)) yield return row;
            } else if (member is IMethodSymbol {AssociatedSymbol: not null} ||
                       member.IsImplicitlyDeclared && parent is INamedTypeSymbol {TypeKind:TypeKind.Enum}) {
                continue; // Accessors are part of the owning property or event.
            } else if (member is IMethodSymbol or IFieldSymbol or IPropertySymbol or IEventSymbol) {
                yield return member.ToDisplayString(Signature);
            }
        }
    }

    sealed class AssemblyInfo
    {
        public string[] References;
        public readonly List<string> Sources = new();
    }

    static Dictionary<string,AssemblyInfo> Discover(string root)
    {
        var assemblies = new Dictionary<string,AssemblyInfo>(Ord);
        var owners = new Dictionary<string,string>(Ord);
        var guids = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> Files(string pattern) => Directory.EnumerateFiles(root,pattern,SearchOption.AllDirectories).OrderBy(s=>s,Ord);
        string Resolve(string key) => key.StartsWith("GUID:",StringComparison.OrdinalIgnoreCase) ? guids[key[5..]] : key;
        foreach (string file in Files("*.asmdef")) {
            var json = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(file));
            string name = json.GetProperty("name").GetString();
            owners.Add(Path.GetDirectoryName(file),name);
            if (File.Exists(file+".meta"))
                guids.Add(File.ReadLines(file+".meta").Single(s=>s.StartsWith("guid:"))[5..].Trim(),name);
            assemblies.Add(name,new AssemblyInfo {
                References=json.TryGetProperty("references",out var refs) ? refs.Deserialize<string[]>() : Array.Empty<string>()
            });
        }
        foreach (var a in assemblies.Values) a.References=a.References.Select(Resolve).ToArray();
        foreach (string file in Files("*.asmref")) {
            string target=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(file)).GetProperty("reference").GetString();
            owners.Add(Path.GetDirectoryName(file),Resolve(target));
        }
        foreach (string file in Files("*.cs")) {
            string dir=Path.GetDirectoryName(file);
            while (dir!=root&&!owners.ContainsKey(dir)) dir=Path.GetDirectoryName(dir);
            if (!owners.TryGetValue(dir,out string owner)||!assemblies.TryGetValue(owner,out var a))
                throw new InvalidDataException("No asmdef owner for "+Path.GetRelativePath(root,file));
            a.Sources.Add(file);
        }
        if (assemblies.Count==0) throw new InvalidDataException("No assemblies under "+root);
        return assemblies;
    }

    static SortedSet<string> Scan(Dictionary<string,AssemblyInfo> graph,MetadataReference[] refs,params string[] defines)
    {
        var rows=new SortedSet<string>(Ord);
        var compiled=new Dictionary<string,MetadataReference>(Ord);
        var visiting=new HashSet<string>(Ord);
        MetadataReference Build(string name) {
            if (compiled.TryGetValue(name,out var result)) return result;
            if (!visiting.Add(name)) throw new InvalidDataException("Assembly cycle at "+name);
            var a=graph[name];
            rows.Add(name+"\t@assembly");
            foreach (string r in a.References) rows.Add(name+"\t@ref "+r);
            var imports=a.References.Where(graph.ContainsKey).Select(Build).ToArray();
            var trees=a.Sources.Select(f=>CSharpSyntaxTree.ParseText(File.ReadAllText(f),
                new CSharpParseOptions(preprocessorSymbols:defines),f));
            var c=CSharpCompilation.Create(name,trees,imports.Concat(refs),new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var error=c.GetParseDiagnostics().FirstOrDefault(d=>d.Severity==DiagnosticSeverity.Error);
            if (error!=null) throw new InvalidDataException(error.ToString());
            foreach (string row in PublicApi(c.Assembly.GlobalNamespace)) rows.Add(name+"\t"+row);
            visiting.Remove(name);
            return compiled[name]=c.ToMetadataReference();
        }
        foreach (string name in graph.Keys) Build(name);
        return rows;
    }

    static int Compare(SortedSet<string> current,string path) {
        var old=new SortedSet<string>(File.ReadLines(path),Ord);
        var delta=old.Except(current).Select(s=>"- "+s).Concat(current.Except(old).Select(s=>"+ "+s)).ToArray();
        if (delta.Length==0) {
            Console.WriteLine($"PASS API lock ({current.Count} rows)");
            return 0;
        }
        var changed=delta.Select(x=>x[2..x.IndexOf('\t')]).ToHashSet(Ord);
        var impacted=new SortedSet<string>(changed,Ord);
        // Include the old graph for removed assemblies and dropped references.
        var edges=old.Union(current).Where(x=>x.Contains("\t@ref ")).Select(x=>x.Split("\t@ref ")).ToArray();
        var pending=new Queue<string>(changed);
        while (pending.TryDequeue(out string next))
            foreach (var edge in edges)
                if (edge[1]==next&&impacted.Add(edge[0])) pending.Enqueue(edge[0]);
        Console.WriteLine("API changed: "+string.Join(", ",changed.OrderBy(s=>s,Ord)));
        Console.WriteLine("Downstream: "+string.Join(", ",impacted.Except(changed)));
        foreach (string line in delta.Take(32)) Console.WriteLine(line);
        if (delta.Length>32) Console.WriteLine($"{delta.Length-32} more differences");
        return 1;
    }

    public static int Main(string[] args) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        try {
            var graph=Discover(Path.GetFullPath(args[0]));
            var refs=Directory.GetFiles(args[1],"*.dll").Concat(Directory.GetFiles(args[2],"Unity*.dll"))
                .Select(f=>MetadataReference.CreateFromFile(f)).ToArray();
            var common=Scan(graph,refs);
            var rows=new SortedSet<string>(common,Ord);
            // Keep the common surface once and tag any changes in conditional builds.
            foreach (string define in new[]{"UNITY_EDITOR","BALANCE"}) {
                var variant=Scan(graph,refs,define);
                foreach (string line in variant.Except(common)) rows.Add(line.Replace("\t",$"\t#if {define} + "));
                foreach (string line in common.Except(variant)) rows.Add(line.Replace("\t",$"\t#if {define} - "));
            }
            if (args[4]=="--check") return Compare(rows,args[3]);
            if (args[4]!="--write") throw new ArgumentException("Expected --check or --write");
            File.WriteAllText(args[3],string.Join("\n",rows)+"\n");
            Console.WriteLine($"Wrote {rows.Count} API lock rows");
            return 0;
        } catch(Exception e) {
            Console.Error.WriteLine("API lock error: "+e.Message);
            return 2;
        }
    }
}
