using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 一個種族：地圖上的字、世界上有哪幾支、每一支抽到時留下來的機率（Nations 照它分布）
public sealed record Race(string Id, string Name, string Glyph, IReadOnlyList<double> Branches)
{
    // 查看時看得出是哪一族的一句
    public string Look { get; init; } = "";
}

// 村民的種族：data/races/*.xml。村裡的人各是哪一族，照村子所在國家的比例抽（Nation.PickVillager）
public static class Races
{
    // 挑每個人的種族用的 salt，不動村子生成的亂數
    public const int FolkSalt = 31;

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
                Known.RemoveAll(k => k.Id == id);
                Known.Add(new Race(id, (string)r.Attribute("DisplayName")!, (string)r.Attribute("Glyph")!, ((string)r.Attribute("Branches")!).Split(',').Select(b => double.Parse(b, System.Globalization.CultureInfo.InvariantCulture)).ToList()) { Look = ((string?)r.Element("look") ?? "").Trim() });
            }
    }

    // 照資料檔的順序
    public static IReadOnlyList<Race> All
    {
        get { lock (Known) return Known.ToList(); }
    }

    public static Race Get(string id) => All.First(r => r.Id == id);
}
