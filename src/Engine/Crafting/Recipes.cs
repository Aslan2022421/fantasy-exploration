using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 配方要的一種材料：Of 裡哪一種都行，Mix 是可以混著湊；Name 是畫面上怎麼寫
public sealed record RecipeNeed(IReadOnlyList<string> Of, int Count, bool Mix, string Name);

// 一張配方；Makes 是做出來的藍圖名，也當編號。第一種材料是主料
public sealed record Recipe(string Makes, int Count, string Group, bool Anvil, bool Gear, IReadOnlyList<RecipeNeed> Needs, bool Basic = false)
{
    public string Name => GameObjectFactory.NameOf(Makes);

    // 做出來的東西是第幾階；材料、補給沒有階級的是 0
    public int Tier => int.Parse(GameObjectFactory.Get(Makes).Tags.GetValueOrDefault("Tier") ?? "0");
}

// 所有配方：data/recipes/*.xml，格式寫在檔案開頭。要在藍圖之後讀
public static class Recipes
{
    // 配方裡的類別怎麼寫給玩家看
    private static readonly Dictionary<string, string> KindNames = new() { ["Wood"] = "木材（同一種）", ["Pelt"] = "獸皮" };

    private static readonly List<Recipe> Known = new();

    public static IReadOnlyList<Recipe> All
    {
        get { lock (Known) return Known.ToList(); }
    }

    public static Recipe? Find(string makes)
    {
        lock (Known) return Known.Find(r => r.Makes == makes);
    }

    // 拆得開的裝備照哪一張；不能拆是 null。遺物只有一件，不能拆
    public static Recipe? ToTakeApart(GameObject o) => !o.HasPart<Relic>() && Find(o.Blueprint) is { Gear: true } r ? r : null;

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (Known)
            foreach (var e in XDocument.Parse(xml).Root!.Elements("recipe"))
            {
                var recipe = new Recipe((string)e.Attribute("Makes")!, (int?)e.Attribute("Count") ?? 1, (string)e.Attribute("Group")!,
                    (bool?)e.Attribute("Anvil") ?? false, (bool?)e.Attribute("Gear") ?? false, e.Elements("need").Select(ReadNeed).ToList(), (bool?)e.Attribute("Basic") ?? false);
                Known.RemoveAll(r => r.Makes == recipe.Makes);
                Known.Add(recipe);
            }
    }

    private static RecipeNeed ReadNeed(XElement e)
    {
        var kind = (string?)e.Attribute("Kind");
        var of = kind == null ? ((string)e.Attribute("Of")!).Split(',').ToList()
            // 類別本身的藍圖（Wood、Pelt）只拿來繼承，不算一種材料
            : GameObjectFactory.Names.Where(n => n != kind && GameObjectFactory.Get(n).Tags.GetValueOrDefault("Material") == kind).Order(StringComparer.Ordinal).ToList();
        return new RecipeNeed(of, (int?)e.Attribute("Number") ?? 1, (bool?)e.Attribute("Mix") ?? false,
            kind == null ? string.Join("或", of.Select(GameObjectFactory.NameOf)) : KindNames[kind]);
    }
}
