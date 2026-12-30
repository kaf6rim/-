using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// The categories describe current responsibilities, not proposed assemblies.
// Use the member's own declaration part, not the first part of a partial class.
static class WorldGraph
{
    const string Source = "UnityStrategy/Assets/Fogvale/World";
    static readonly StringComparer Ord = StringComparer.Ordinal;
    sealed record Unit(string name,string role,string path,string[] references,string[] files);
    sealed record Policy(Dictionary<string,string> domains,Dictionary<string,string[]> files);
    static Unit[] Units;
    static readonly Dictionary<string,string> Default = new(Ord);
    static readonly Dictionary<string,string> Owner = new(Ord);
    static readonly Dictionary<string,string> TypeOwner = new(Ord);
    static string Responsibility(string file, string type, string member)
    {
        string fallback = Default[file];
        if (Owner[file]=="Fogvale.Contracts") return fallback;
        file=Path.GetFileName(file);
        if (type is "Place" or "GridPoint" or "Barrier") return "Core";
        if (type is "UnitSpec" or "Unit" or "Activity" or "Post" or "Troop" or "FacilitySpec" or "Weapon"
                    or "Armor" or "Fire" or "Targets") return "Entities";
        if (type == "Force") return "Economy";
        if (file == "Garrison" && type == "Landscape") return "World";
        if (file == "Passage" && type == "VoxelWorld") return "Terrain";
        if (file == "Army" && type == "Army")
        {
            if (member is "Step" or "Works" or ".ctor") return "Simulation";
            if (member is "Spawn" or "Deploy" or "Units") return "Entities";
        }
        if (file == "Engagement" && type == "Engagement")
        {
            if (member is "Train" or "CancelTraining" or "Produce" or "Upgrade" or "Build" or "Used" or "NeedsRescue") return "Economy";
            if (member is "AdvancePost" or "Finish" or "Cancel") return "Construction";
            if (member is "Enlist" or "Register" or "Posts") return "Entities";
        }
        if (file == "Construction" && member is "Tick" or "BeforeWork" or "TickBegan" or "TickEnded") return "Simulation";
        if (file == "Logistics" && member == "Restore") return "Combat";
        if (file == "Foundations" && member == "Eliminate") return "Simulation";
        return fallback;
    }

    readonly record struct Node(string File, string Type, string Domain)
    {
        public string Label => $"{Domain}/{Type}@{File}";
    }
    readonly record struct Edge(Node From, Node To);
    static readonly HashSet<Node> Nodes = new();
    static readonly Dictionary<Edge,string> Examples = new();
    static readonly Dictionary<ISymbol,Node> Cache = new(SymbolEqualityComparer.Default);

    static Node Locate(ISymbol symbol)
    {
        if (Cache.TryGetValue(symbol, out var cached)) return cached;
        var type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
        string name = type.ToDisplayString().Replace("Fogvale.","");
        string file = symbol.Locations.Where(l => l.IsInSource)
            .Select(l => l.SourceTree.FilePath)
            .OrderByDescending(path => Path.GetFileName(path) == type.Name)
            .ThenBy(path => path, Ord).First();
        var node = new Node(file, name, Responsibility(file, name, symbol.Name));
        Cache.Add(symbol, node);
        return node;
    }

    static IEnumerable<ISymbol> Declarations(SemanticModel model, MemberDeclarationSyntax part)
    {
        if (part is BaseFieldDeclarationSyntax fields)
        {
            foreach (var v in fields.Declaration.Variables)
                yield return model.GetDeclaredSymbol(v);
        }
        else if (model.GetDeclaredSymbol(part) is ISymbol s) yield return s;
    }

    static void Scan(CSharpCompilation compilation, SyntaxTree tree)
    {
        var model = compilation.GetSemanticModel(tree);
        var parts = new Dictionary<MemberDeclarationSyntax,Node>();
        foreach (var part in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            if (part is BaseNamespaceDeclarationSyntax) continue;
            foreach (var s in Declarations(model,part))
            {
                var type = s as INamedTypeSymbol ?? s.ContainingType;
                string name = type.ToDisplayString().Replace("Fogvale.","");
                if (TypeOwner.TryGetValue(name,out string prior) && prior!=Owner[tree.FilePath])
                    throw new InvalidDataException($"Type {name} split across {prior} and {Owner[tree.FilePath]}");
                TypeOwner[name] = Owner[tree.FilePath];
                var node = new Node(tree.FilePath, name, Responsibility(tree.FilePath,name,s.Name));
                Nodes.Add(node);
                parts.TryAdd(part,node);
            }
        }
        foreach (var syntax in tree.GetRoot().DescendantNodes())
        {
            if (syntax is not (SimpleNameSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax
                    or InvocationExpressionSyntax or ElementAccessExpressionSyntax or BinaryExpressionSyntax
                    or PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax or CastExpressionSyntax)) continue;
            var source = syntax.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
            if (source == null || !parts.TryGetValue(source, out var from)) continue;
            var s = model.GetSymbolInfo(syntax).Symbol;
            if (s is IMethodSymbol method)
            {
                if (method.MethodKind is MethodKind.LocalFunction or MethodKind.AnonymousFunction) continue;
                s = method.ReducedFrom ?? method;
            }
            if (s is not (INamedTypeSymbol or IMethodSymbol or IPropertySymbol or IFieldSymbol or IEventSymbol)) continue;
            s = s.OriginalDefinition;
            if (s.IsImplicitlyDeclared || !s.Locations.Any(l => l.IsInSource && Owner.ContainsKey(l.SourceTree.FilePath))) continue;
            var to = Locate(s);
            if (from == to) continue;
            Nodes.Add(to);
            string label = s is INamedTypeSymbol || s.Name.StartsWith(".",StringComparison.Ordinal)
                ? to.Type : $"{to.Type}.{s.Name}";
            Examples.TryAdd(new Edge(from,to),label);
        }
    }

    static void Analyze(string root, string pack, string manifest)
    {
        Units = JsonSerializer.Deserialize<Unit[]>(File.ReadAllText(manifest));
        var policy = JsonSerializer.Deserialize<Policy>(File.ReadAllText(Path.Combine(root,"tools/governance/layers.json")));
        var assigned = policy.files.SelectMany(d => d.Value.Select(name => (name,d.Key)))
            .ToDictionary(entry => entry.name,entry => entry.Key,Ord);
        var options = new CSharpParseOptions(LanguageVersion.CSharp9);
        var libraries = Directory.GetFiles(pack,"*.dll").OrderBy(x => x, Ord)
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();
        var compiled = new Dictionary<string,CSharpCompilation>(Ord);
        foreach (var unit in Units.Where(u => u.role=="simulation"))
        {
            var trees = unit.files.OrderBy(p => p,Ord).Select(path => {
                string file = path["World/".Length..^3];
                if (!assigned.TryGetValue(file,out var domain) && !policy.domains.TryGetValue(unit.name["Fogvale.".Length..],out domain))
                    throw new InvalidDataException($"Classify {file}.cs in tools/governance/layers.json");
                Default.Add(file,domain);
                Owner.Add(file,unit.name);
                return CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(root,Source,file+".cs")).ReplaceLineEndings("\n"),options,file);
            }).ToArray();
            // Compilation references retain actual source locations for referenced
            // members without granting access to the other assembly's internals.
            var refs = libraries.Concat(unit.references.Select(name => compiled[name].ToMetadataReference()));
            var compilation = CSharpCompilation.Create(unit.name,trees,refs,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            var errors = compilation.GetDiagnostics().Where(d => d.Severity==DiagnosticSeverity.Error).ToArray();
            if (errors.Length>0) throw new InvalidDataException(string.Join("\n",errors.Select(e => e.ToString())));
            compiled.Add(unit.name,compilation);
            foreach (var tree in trees) Scan(compilation,tree);
        }
        var stale = assigned.Keys.Except(Default.Keys).OrderBy(x=>x,Ord).ToArray();
        if (stale.Length>0) throw new InvalidDataException("Stale layers.json file categories: "+string.Join(", ",stale));
    }

    // The graph is small. Mutual reachability gives each maximal cyclic group
    // without enumerating the exponential number of possible simple cycles.
    sealed class Graph
    {
        public readonly SortedDictionary<string,SortedSet<string>> Next = new(Ord);
        public int Count => Next.Values.Sum(row => row.Count);
        public Graph(Func<Node,string> project)
        {
            foreach (var n in Nodes) Next.TryAdd(project(n),new SortedSet<string>(Ord));
            foreach (var e in Examples.Keys)
            {
                string a = project(e.From), b = project(e.To);
                if (a != b) Next[a].Add(b);
            }
        }
        HashSet<string> Reach(string start)
        {
            var seen = new HashSet<string>(Ord);
            var todo = new Stack<string>();
            todo.Push(start);
            while (todo.Count>0)
            {
                string key=todo.Pop();
                if (seen.Add(key)) foreach (var dest in Next[key]) todo.Push(dest);
            }
            return seen;
        }
        public IEnumerable<string[]> Cycles()
        {
            var reachable = Next.Keys.ToDictionary(x => x,Reach,Ord);
            var done = new HashSet<string>(Ord);
            foreach (string a in Next.Keys)
            {
                if (done.Contains(a)) continue;
                var group = reachable[a].Where(b => reachable[b].Contains(a)).OrderBy(x => x,Ord).ToArray();
                done.UnionWith(group);
                if (group.Length>1) yield return group;
            }
        }
    }

    static string Join(IEnumerable<string> items) => string.Join(" · ",items.DefaultIfEmpty("—"));
    static string Link(string file) => $"[{file}.cs](../../{Source}/{file}.cs)";
    static string Render()
    {
        var domains = new Graph(n => n.Domain);
        var files = new Graph(n => n.File);
        var types = new Graph(n => n.Type);
        var detail = new Graph(n => n.Label);
        var lines = new List<string>();
        void Line(string value="") => lines.Add(value);
        Line("<!-- generated by tools/governance/WorldGraph.cs -->");
        Line("# World 当前静态依赖");
        Line();
        Line($"[模拟源码](../../{Source}/) 中，{files.Next.Count} 个源文件声明 {types.Next.Count} 个类型。按 [领域职责](DOMAINS.md) 归为 {domains.Next.Count} 组。箭头从使用者指向声明方。下表每个目标均有实际符号引用，跨领域共 {domains.Count} 条有向边。");
        Line();
        Line("## 程序集");
        Line();
        Line("按项目依赖优先排列。声明列来自 asmdef，仅列项目内引用。实际列来自各个无引擎程序集的独立 Roslyn 编译。客户端和编辑器使用 Unity 包，实际引用需在 Unity 中核验。");
        Line();
        Line("| 程序集 | 所属文件数 | 声明的直接依赖 | 源码引用的其他程序集 |");
        Line("|---|---:|---|---|");
        foreach (var u in Units)
        {
            var targets = Examples.Keys.Where(e => Owner[e.From.File]==u.name && Owner[e.To.File]!=u.name)
                .Select(e => Owner[e.To.File]).Distinct().OrderBy(n=>n,Ord);
            Line($"| [{u.name}](../../UnityStrategy/Assets/Fogvale/{u.path}) | {u.files.Length} | {Join(u.references)} | {(u.role=="simulation" ? Join(targets) : "Unity 核验")} |");
        }
        Line();
        Line("## 模拟领域");
        Line();
        Line("| 领域 | 直接依赖 | 被多少领域引用 |");
        Line("|---|---|---:|");
        foreach (var (key,to) in domains.Next)
            Line($"| {key} | {Join(to)} | {domains.Next.Values.Count(set => set.Contains(key))} |");
        Line();
        Line("## 循环与成因");
        Line();
        Line("每行是一个强连通分量，组内任意两点都能沿箭头互达，途中可能经过其他节点。投影时去除自环。合并文件或类型会改变图的粒度，领域互达也可能来自同一职责下互不相干的成员。静态环无法证明运行时递归或越权。");
        Line();
        var cycles = types.Cycles().ToList();
        if (cycles.Count != 0)
        {
            Line("下图只画类型之间构成环的直接引用。每组内部双向引用用双箭头表示。");
            Line();
            Line("```mermaid");
            Line("flowchart LR");
            var id = cycles.SelectMany(g => g).Select((t,i) => (t,i)).ToDictionary(x => x.t,x => "n"+x.i, Ord);
            foreach (var group in cycles)
            {
                foreach (string t in group) Line($"    {id[t]}[\"{t}\"]");
                foreach (string a in group)
                    foreach (string b in types.Next[a].Intersect(group,Ord))
                    {
                        bool twoWay = types.Next[b].Contains(a);
                        if (!twoWay || Ord.Compare(a,b)<0)
                            Line($"    {id[a]} {(twoWay ? "<-->" : "-->")} {id[b]}");
                    }
            }
            Line("```");
            Line();
        }
        Line("| 粒度 | 非单点分量大小 | 成员 |");
        Line("|---|---:|---|");
        void Groups(string name, Graph graph)
        {
            var groups=graph.Cycles().ToArray();
            if (groups.Length==0) Line($"| {name} | 0 | — |");
            foreach (var g in groups) Line($"| {name} | {g.Length} | {Join(g)} |");
        }
        Groups("领域",domains);
        Groups("文件",files);
        Groups("类型",types);
        Line();
        Line("### 双向引用举例");
        Line();
        void Pair(string a,string b,string reason)
        {
            if (!types.Next.TryGetValue(a,out var row) || !row.Contains(b) || !types.Next[b].Contains(a)) return;
            string Witness(string from,string to)
            {
                var sample = Examples.Where(kv => kv.Key.From.Type==from && kv.Key.To.Type==to)
                    .OrderByDescending(kv => kv.Key.From.File==from)
                    .ThenByDescending(kv => kv.Key.To.File==to)
                    .ThenBy(kv => kv.Key.From.Label, Ord).ThenBy(kv => kv.Key.To.Label, Ord).First();
                return $"{Link(sample.Key.From.File)} 中的 {from} → {Link(sample.Key.To.File)} 中的 {sample.Value}";
            }
            Line($"- **{a} ↔ {b}**　{reason} 例见 {Witness(a,b)}，反向见 {Witness(b,a)}。");
        }
        Pair("Army","Construction","Army 创建施工系统并注册步进回调，施工系统把人员接口转回 Army 以查询对局。接口没有完全隔开实际依赖。");
        Pair("Army","Engagement","军队部署时构造对战对象，对战逻辑又持有军队以访问单位和地图。单位生命周期与结算互相依赖。");
        Pair("VoxelWorld","WaterSimulation","地形维护水体并通知净空变化，水体反向读取地形和更新区块。拆分时需保留同一次变更的顺序。");
        Pair("ActionJournal","Engagement","对战逻辑访问记录接口，接口又直接从对战实例读取当前观察与余额。若要隔离记录器，可让调用方传入确定的事件值。");
        if (Default.ContainsKey("MapGenerator") && Default.ContainsKey("Baseline.g") && Default.ContainsKey("Noise") &&
            types.Next.TryGetValue("Noise",out var noise) && noise.Contains("Baseline") &&
            types.Next.TryGetValue("MapGenerator",out var map) && map.Contains("Noise") && !types.Next["Baseline"].Contains("Noise"))
            Line("- **Core ↔ World**　[地形生成](../../"+Source+"/MapGenerator.cs) 引用 Noise，"+
                 "[噪声计算](../../"+Source+"/Noise.cs) 又读取 [地图常量](../../"+Source+
                 "/Baseline.g.cs) 的种子掩码。这条链在领域图上闭合，但 Baseline 没有反向引用 Noise。领域循环与类型循环需要分开检查。");
        Line();
        Line("## 统计范围");
        Line();
        Line("- 使用 Unity 自带 Roslyn，按 C# 9 和 SDK 基础库编译 World 下全部 C# 文件，含生成表。未定义实验条件符号，不含客户端、编辑器、测试宿主。统计无引擎程序集之间和各自内部的命名类型、字段、属性、事件、方法与构造函数引用。包含嵌套类型、基础类型和接口。");
        Line("- 使用绑定后的符号，忽略注释、字符串、未使用的命名空间导入和局部变量自身。局部函数内的引用归入所属成员。反射、运行时委托分派及隐式生成的代码不展开。边只记录存在性，重复调用不增加权重，也不推断读写权限。");
        Line("- 分部类型的成员引用归到实际声明文件。直接引用类型时优先同名文件，其余按文件标识的序数排序取首项。成员按职责细分，例如 Place 和 GridPoint 归 Core，单位状态归 Entities，固定步与 Recon 归 Simulation，训练与升级归 Economy。每个文件可能出现多个领域。分类规则见 [生成器](../../tools/governance/WorldGraph.cs)。");
        Line("- 在项目根目录运行 ./tools/governance/graph.ps1 更新，附加 -Check 只验证，附加 -Editor 指定 Unity 编辑器目录。[层次配置](../../tools/governance/layers.json) 的 allows 规定各层可直接引用的层，名称省略 Fogvale.。domains 设置程序集默认领域，files 按 World 下去掉 .cs 的相对路径指定例外，混合职责再按成员细分。移除文件时同步移除显式分类。校验统一换行，在文件、类型、领域或其有向边变化时失败。");
        Line();
        Line($"## 文件图 · {files.Count} 条边");
        Line();
        Line("各标识省略 .cs。点击源文件可查看具体声明。每行列出该文件直接引用的其他文件。");
        Line();
        Line("| 源文件 | 程序集 | 涉及领域 | 直接引用的文件 |");
        Line("|---|---|---|---|");
        foreach (var (file,to) in files.Next)
            Line($"| {Link(file)} | {Owner[file]} | {Join(Nodes.Where(n => n.File==file).Select(n => n.Domain).Distinct().OrderBy(x => x,Ord))} | {Join(to)} |");
        Line();
        Line($"## 类型图 · {types.Count} 条边");
        Line();
        Line("同名分部类合为一个类型。下方保留职责与文件的详细边表，用于区分同一类型在不同职责间的调用。");
        Line();
        Line("<details><summary>按类型查看直接依赖</summary>");
        Line();
        Line("| 类型 | 引用的其他类型 |");
        Line("|---|---|");
        foreach (var (type,to) in types.Next) Line($"| {type} | {Join(to)} |");
        Line();
        Line("</details>");
        Line();
        Line($"<details><summary>按领域/类型@文件查看全部 {detail.Count} 条有向边</summary>");
        Line();
        Line("~~~text");
        foreach (var (node,to) in detail.Next) Line($"{node} -> {string.Join(", ",to.DefaultIfEmpty("—"))}");
        Line("~~~");
        Line();
        Line("</details>");
        return string.Join("\n",lines)+"\n";
    }

    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length!=4 || args[2] is not ("--check" or "--write")) return 2;
        try
        {
            Analyze(args[0],args[1],args[3]);
            var current = Render();
            string path = Path.Combine(args[0],"docs/architecture/CURRENT.md");
            if (args[2]=="--write") File.WriteAllText(path,current,new UTF8Encoding(false));
            else
            {
                var expected = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";
                if (expected!=current)
                {
                    Console.Error.WriteLine("World graph differs from CURRENT.md. Review dependencies and rerun graph.ps1.");
                    foreach (string row in current.Split('\n').Except(expected.Split('\n')).Where(r => r.Contains(" -> ")).Take(4))
                        Console.Error.WriteLine("+ "+row);
                    foreach (string row in expected.Split('\n').Except(current.Split('\n')).Where(r => r.Contains(" -> ")).Take(4))
                        Console.Error.WriteLine("- "+row);
                    return 1;
                }
            }
            Console.WriteLine($"World graph {args[2]} OK. {Default.Count} sources, {Nodes.Count} classified nodes, {Examples.Count} edges.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
