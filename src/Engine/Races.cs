using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 一個種族：地圖上的字、跟一般生物不同的屬性、住在哪種地形的比重
public sealed record Race(string Id, string Name, string Glyph, IReadOnlyDictionary<string, int> Stats, IReadOnlyDictionary<string, int> Homes)
{
    // 查看時看得出是哪一族的一句
    public string Look { get; init; } = "";
}

// 村民的種族：data/races/*.xml。每個村子有一個主要種族，照所在的地形抽；村裡的人多半是那一族
public static class Races
{
    public const string Human = "Human";

    // 村民是別族的機率：Qud 的 VillageBase.getBaseVillager，10% 的例外裡有一半不看村子的派系
    public const int OutsiderPercent = 5;

    // 挑主要種族、挑每個人的種族用的 salt，不動村子生成的亂數
    public const int VillageSalt = 32, FolkSalt = 31;

    private static readonly List<Race> Known = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (Known)
            foreach (var r in XDocument.Parse(xml).Root!.Elements("race"))
            {
                var id = (string)r.Attribute("Name")!;
                var stats = r.Elements("stat").ToDictionary(e => (string)e.Attribute("Name")!, e => (int)e.Attribute("Value")!);
                var homes = r.Elements("home").SelectMany(e => ((string)e.Attribute("Terrains")!).Split(',').Select(t => (t, (int)e.Attribute("Weight")!)))
                    .ToDictionary(h => h.t, h => h.Item2);
                Known.RemoveAll(k => k.Id == id);
                Known.Add(new Race(id, (string)r.Attribute("DisplayName")!, (string)r.Attribute("Glyph")!, stats, homes) { Look = ((string?)r.Element("look") ?? "").Trim() });
            }
    }

    // 照資料檔的順序
    public static IReadOnlyList<Race> All
    {
        get { lock (Known) return Known.ToList(); }
    }

    public static Race Get(string id) => All.First(r => r.Id == id);

    // 這種地形的村子是哪一族：照各族的比重抽；沒有一族列到的地形是 null，那裡的人沒有種族
    public static Race? Pick(string terrain, Random rng)
    {
        var races = All.Where(r => r.Homes.ContainsKey(terrain)).ToList();
        if (races.Count == 0) return null;
        var left = rng.Next(races.Sum(r => r.Homes[terrain]));
        foreach (var race in races)
            if ((left -= race.Homes[terrain]) < 0) return race;
        return races[^1];
    }

    // 某個村莊的主要種族，由世界種子決定；沒有就是 null
    public static Race? OfVillage(ZoneManager zm, int wx, int wy) =>
        Pick(zm.TerrainAt(wx, wy), new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageSalt)));

    // 村裡的一個人是哪一族；別族的平均挑（Claude 建議）
    public static Race PickVillager(Race main, Random rng)
    {
        if (rng.Next(100) >= OutsiderPercent) return main;
        var others = All.Where(r => r.Id != main.Id).ToList();
        return others.Count == 0 ? main : others[rng.Next(others.Count)];
    }
}
