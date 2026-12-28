using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FantasyExploration.Engine.Tests;

// 程式的樹狀圖（design/plan/tree.md）：src/Engine 與 src/Game 底下一個資料夾是一枝，越界就報錯。
// 用 .NET SDK 裡的編譯器把整份程式讀過一次，看每個名字是哪一枝宣告的、在這裡是讀還是改。
// 簡化：先把別枝的清單存進變數再改，看不出來；清單常常這樣用時，改成對外只給唯讀的
public class TreeTests
{
    // 還沒整理的枝：先不查別人怎麼動它，整理好就拿掉
    private static readonly HashSet<string> Pending = new()
    {
        "Quests", "Talk", "Society", "Creatures", "Villagers", "Companions", "Items", "Trade", "Crafting", "Cooking", "Gathering",
        "Survival", "Conditions", "Liquids", "Fire", "Auto", "Journal", "WorldMap", "World", "Villages", "Ruins", "Lairs", "History",
        "Core", "Combat", "Save",
        "畫面/Screen", "畫面/Widgets", "畫面/Sheet", "畫面/Trading", "畫面/Places",
    };

    // 大家共用的樹幹：各枝可以直接改它的東西
    private static readonly HashSet<string> Trunk = new() { "Core", "Combat", "Save", "畫面/Widgets" };

    // 只有這一枝認得的型別
    private static readonly Dictionary<string, string> Own = new() { ["QuestKind"] = "Quests" };

    // 會改到清單內容的函式
    private static readonly HashSet<string> Changes = new()
    {
        "Add", "AddRange", "Remove", "RemoveAt", "RemoveAll", "RemoveRange", "RemoveWhere", "Clear", "Insert", "InsertRange", "UnionWith", "ExceptWith",
        "IntersectWith", "Enqueue", "Dequeue", "Push", "Pop", "TryAdd", "Sort", "Reverse",
    };

    [Fact]
    public void 各枝不越界()
    {
        var found = Check(Sources(Root)).Where(v => !Pending.Contains(v.Branch)).Select(v => v.Text).ToList();
        Assert.True(found.Count == 0, $"越界 {found.Count} 處（規矩在 design/plan/tree.md）：\n" + string.Join("\n", found.Take(60)));
    }

    // 檢查本身抓不抓得到：兩枝各一個檔
    [Theory]
    [InlineData("s.Count = 1;", 1)]
    [InlineData("s.Count++;", 1)]
    [InlineData("(s.Count, var x) = (1, 2);", 1)]
    [InlineData("s.Names.Add(\"a\");", 1)]
    [InlineData("s.Names[0] = \"a\";", 1)]
    [InlineData("s.Trunk.Hits = 1;", 0)]
    [InlineData("var n = s.Count + s.Names.Count;", 0)]
    [InlineData("s.Change();", 0)]
    [InlineData("var t = new Other { Count = 1 };", 0)]
    [InlineData("game.Hidden();", 1)]
    [InlineData("game.Open();", 0)]
    [InlineData("var k = QuestKind.Slay;", 1)]
    public void 越界抓得到(string line, int count)
    {
        var sources = new[]
        {
            ("Engine/Core/T.cs", "public class Shared { public int Hits; }"),
            ("Engine/Quests/A.cs", """
                using System.Collections.Generic;
                public enum QuestKind { Slay }
                public class Other { public int Count { get; set; } public List<string> Names { get; } = new(); public Shared Trunk = new(); public void Change() => Count++; }
                public partial class Game { private void Hidden() { } internal void Open() { } }
                """),
            ("Engine/Talk/B.cs", "public partial class Game { void Use(Other s, Game game) { " + line + " } }"),
        };
        Assert.Equal(count, Check(sources).Count);
    }

    private static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(dir!.FullName, "FantasyExploration.sln"))) dir = dir.Parent;
            return dir.FullName;
        }
    }

    // 路徑從 src 底下寫起，例如 Engine/Quests/Quest.cs
    private static IEnumerable<(string Path, string Text)> Sources(string root)
    {
        var src = Path.Combine(root, "src");
        return from top in new[] { "Engine", "Game" }
            from dir in Directory.GetDirectories(Path.Combine(src, top))
            where Path.GetFileName(dir) is not ("bin" or "obj")
            from file in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories)
            select (Path.GetRelativePath(src, file).Replace('\\', '/'), File.ReadAllText(file));
    }

    private static string BranchOf(string path)
    {
        var parts = path.Split('/');
        return parts[0] == "Game" ? "畫面/" + parts[1] : parts[1];
    }

    // Branch 是被動到的那一枝
    private static List<(string Branch, string Text)> Check(IEnumerable<(string Path, string Text)> sources)
    {
        const string usings = "global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq; global using System.Threading; global using System.Threading.Tasks;";
        var trees = sources.Select(s => CSharpSyntaxTree.ParseText(s.Text, path: s.Path)).ToList();
        var libraries = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => !Path.GetFileName(p).StartsWith("Engine.")).Select(p => MetadataReference.CreateFromFile(p));
        var all = CSharpCompilation.Create("Tree", trees.Append(CSharpSyntaxTree.ParseText(usings)), libraries);
        return trees.AsParallel().AsOrdered().SelectMany(tree => CheckFile(all.GetSemanticModel(tree), tree)).ToList();
    }

    private static IEnumerable<(string, string)> CheckFile(SemanticModel model, SyntaxTree tree)
    {
        var here = BranchOf(tree.FilePath);
        foreach (var name in tree.GetRoot().DescendantNodes().OfType<SimpleNameSyntax>())
        {
            var info = model.GetSymbolInfo(name);
            // 畫面那一側的 SadConsole 不在參考裡，參數型別對不上時編譯器只給候選
            var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
            if (symbol is IMethodSymbol { ReducedFrom: { } extension }) symbol = extension;
            symbol = symbol?.OriginalDefinition;
            if (symbol is not (IFieldSymbol or IPropertySymbol or IMethodSymbol or INamedTypeSymbol)) continue;
            if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.SyntaxTree.FilePath is not { Length: > 0 } declared) continue;
            var there = BranchOf(declared);
            if (there == here || name.Identifier.Text == "var") continue;
            var what = symbol is INamedTypeSymbol ? symbol.Name : $"{symbol.ContainingType?.Name}.{symbol.Name}";
            var at = $"{tree.FilePath}:{tree.GetLineSpan(name.Span).StartLinePosition.Line + 1}";
            if (Own.TryGetValue(symbol.Name, out var owner) && symbol is INamedTypeSymbol)
                yield return (there, $"{at}　{symbol.Name} 只有 {owner} 枝認得");
            else if (symbol.DeclaredAccessibility == Accessibility.Private && symbol is not INamedTypeSymbol)
                yield return (there, $"{at}　用了 {there} 枝的 {what}，那是它自己的（private）");
            else if (!Trunk.Contains(there) && here != "Save" && symbol is IFieldSymbol or IPropertySymbol && IsChanged(name, model))
                yield return (there, $"{at}　直接改了 {there} 枝的 {what}");
        }
    }

    // 這個欄位或清單在這裡有沒有被改：指定、加減、當 ref／out 傳出去、動清單的內容。建立新東西時填的不算
    private static bool IsChanged(SimpleNameSyntax name, SemanticModel model)
    {
        SyntaxNode at = name.Parent is MemberAccessExpressionSyntax access && access.Name == name || name.Parent is MemberBindingExpressionSyntax ? name.Parent! : name;
        while (at.Parent is ElementAccessExpressionSyntax cell && cell.Expression == at || at.Parent.IsKind(SyntaxKind.SuppressNullableWarningExpression)) at = at.Parent!;
        var left = at;
        while (left.Parent is ArgumentSyntax { Parent: TupleExpressionSyntax tuple }) left = tuple;
        return at.Parent switch
        {
            _ when left.Parent is AssignmentExpressionSyntax set && set.Left == left => set.Parent is not InitializerExpressionSyntax,
            PostfixUnaryExpressionSyntax => true,
            PrefixUnaryExpressionSyntax sign => sign.IsKind(SyntaxKind.PreIncrementExpression) || sign.IsKind(SyntaxKind.PreDecrementExpression),
            ArgumentSyntax given => !given.RefKindKeyword.IsKind(SyntaxKind.None),
            // 清單自己的函式；我們自己寫的同名函式是叫它做事，不算
            MemberAccessExpressionSyntax call when call.Expression == at && call.Parent is InvocationExpressionSyntax && Changes.Contains(call.Name.Identifier.Text)
                => model.GetSymbolInfo(call).Symbol is not { DeclaringSyntaxReferences.Length: > 0 },
            // 可能是 null 的清單：list?.Add(…)
            ConditionalAccessExpressionSyntax { WhenNotNull: InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax call } } maybe when maybe.Expression == at
                => Changes.Contains(call.Name.Identifier.Text) && model.GetSymbolInfo(call).Symbol is not { DeclaringSyntaxReferences.Length: > 0 },
            _ => false,
        };
    }
}
