using System.Globalization;
using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 生成表（照 Qud 的 PopulationTables.xml 與 PopulationManager），放在 data/populations/*.xml：
//   <population Name="Loot 1C">
//     <group Style="pickone">                                       照 Weight 挑一項；不寫 Style 就每項各自判斷
//       <object Blueprint="WoodenArrow" Number="3d6" Weight="100" />
//       <table Name="Loot 2C" Weight="1" />
//       <group Chance="50" Number="2">…</group>                     Chance 是百分比，不寫就一定有
//     </group>
//   </population>
// 名字結尾是階級（「Loot 1」），沒有那一階的表就往下找最近的
public static class Populations
{
    private sealed record Node(string Kind, string Name, int Weight, string Chance, string Number, bool PickOne, List<Node> Children);

    private static readonly Dictionary<string, Node> Tables = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (Tables)
            foreach (var p in XDocument.Parse(xml).Root!.Elements("population"))
                Tables[(string)p.Attribute("Name")!] = Read(p);
    }

    private static Node Read(XElement e) => new(e.Name.LocalName,
        (string?)e.Attribute(e.Name == "object" ? "Blueprint" : "Name") ?? "",
        (int?)e.Attribute("Weight") ?? 1, (string?)e.Attribute("Chance") ?? "", (string?)e.Attribute("Number") ?? "1",
        ((string?)e.Attribute("Style"))?.ToLowerInvariant() == "pickone", e.Elements().Select(Read).ToList());

    public static bool Has(string name)
    {
        lock (Tables) return Tables.ContainsKey(name);
    }

    // 擲一次表：哪些藍圖、各幾個
    public static List<(string Blueprint, int Count)> Roll(string name, Random rng)
    {
        var result = new List<(string, int)>();
        lock (Tables) RollInside(Find(name), rng, result);
        return result;
    }

    // 這張表擲得出哪些藍圖。表可以繞回自己（重抽，例如圖紙與稀有掉落），所以每張表只走一次
    public static List<string> BlueprintsIn(string name)
    {
        var (found, walked) = (new List<string>(), new HashSet<string>());
        lock (Tables) Walk(name);
        return found.Distinct().ToList();

        void Walk(string table)
        {
            if (walked.Add(table)) Inside(Find(table));
        }
        void Inside(Node n)
        {
            foreach (var c in n.Children)
                if (c.Kind == "object") found.Add(c.Name);
                else if (c.Kind == "table") Walk(c.Name);
                else Inside(c);
        }
    }

    // 擲某一階的表（「Loot」加階級，suffix 是「R」就只擲稀有的那一張），直接生出物件；能堆的一種一疊，不能堆的一個一個
    public static List<GameObject> Create(string name, int tier, Random rng, string suffix = "")
    {
        while (tier > 1 && !Has($"{name} {tier}{suffix}")) tier--;
        var made = new List<GameObject>();
        foreach (var (blueprint, count) in Roll($"{name} {tier}{suffix}", rng))
            for (var left = count; left > 0;)
            {
                var o = GameObjectFactory.Create(blueprint, rng);
                if (o.GetPart<Stacker>() is { } pile) pile.Count = left;
                made.Add(o);
                left -= o.Count;
            }
        return made;
    }

    private static Node Find(string name) => Tables.GetValueOrDefault(name) ?? throw new KeyNotFoundException($"沒有生成表 {name}");

    private static void RollNode(Node n, Random rng, List<(string, int)> result)
    {
        if (n.Chance != "" && rng.NextDouble() * 100 >= double.Parse(n.Chance, CultureInfo.InvariantCulture)) return;
        var number = Dice.Roll(n.Number, rng);
        if (n.Kind == "object")
        {
            if (number > 0) result.Add((n.Name, number));
            return;
        }
        for (var i = 0; i < number; i++) RollInside(n.Kind == "table" ? Find(n.Name) : n, rng, result);
    }

    private static void RollInside(Node n, Random rng, List<(string, int)> result)
    {
        if (!n.PickOne)
        {
            foreach (var c in n.Children) RollNode(c, rng, result);
            return;
        }
        var roll = rng.Next(n.Children.Sum(c => c.Weight));
        foreach (var c in n.Children)
        {
            if ((roll -= c.Weight) >= 0) continue;
            RollNode(c, rng, result);
            return;
        }
    }

    // 測試用：每張表提到的藍圖與表都要存在
    public static IEnumerable<string> MissingReferences()
    {
        IEnumerable<Node> All(Node n) => n.Children.SelectMany(c => All(c).Prepend(c));
        lock (Tables)
            return Tables.Values.SelectMany(All)
                .Where(n => n.Kind == "object" ? !GameObjectFactory.Has(n.Name) : n.Kind == "table" && !Tables.ContainsKey(n.Name))
                .Select(n => n.Name).ToList();
    }
}
