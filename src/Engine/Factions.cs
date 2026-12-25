using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 一個派系（照 Qud 的 Faction）：開局聲望，以及對其他派的好感（Feelings 沒列到的用 Others）
public sealed record Faction(string Id, string Name, int StartReputation, IReadOnlyDictionary<string, int> Feelings, int Others)
{
    // 對另一派的好感，自己派是 100（Faction.GetFeelingTowardsFaction）
    public int FeelingTowards(string other) => other == Id ? 100 : Feelings.GetValueOrDefault(other, Others);
}

// 所有派系：data/factions/*.xml 加上村莊。每個村子自成一派（照 Qud 的 VillageBase.CreateVillageFaction）：
// 開局聲望 0，編號是「Village:世界座標」；好惡照 Qud 的 Joppa 村：野獸 −50、羊人（我們的獸人）−50，其他是 0
public static class Factions
{
    private const string VillagePrefix = "Village:";
    private static readonly Dictionary<string, Faction> Known = new();
    private static readonly Dictionary<string, int> VillageFeelings = new() { ["Beasts"] = -50, ["Orcs"] = -50 };

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (Known)
            foreach (var f in XDocument.Parse(xml).Root!.Elements("faction"))
            {
                var feelings = f.Elements("feeling").ToDictionary(e => (string)e.Attribute("Faction")!, e => (int)e.Attribute("Value")!);
                feelings.Remove("*", out var others);
                var id = (string)f.Attribute("Name")!;
                Known[id] = new Faction(id, (string?)f.Attribute("DisplayName") ?? id, (int?)f.Attribute("Reputation") ?? 0, feelings, others);
            }
    }

    // 資料檔裡的派系（不含村莊），照檔案的順序
    public static IReadOnlyList<Faction> Listed
    {
        get { lock (Known) return Known.Values.ToList(); }
    }

    public static string OfVillage(int wx, int wy) => $"{VillagePrefix}{wx}.{wy}";

    // 是哪一個村莊的派系；不是村莊就是 null
    public static (int x, int y)? VillageOf(string id)
    {
        if (!id.StartsWith(VillagePrefix)) return null;
        var at = id[VillagePrefix.Length..].Split('.');
        return (int.Parse(at[0]), int.Parse(at[1]));
    }

    // 沒有這個派系就是 null（空字串是沒有派系）
    public static Faction? Get(string id)
    {
        if (id.Length == 0) return null;
        lock (Known) if (Known.TryGetValue(id, out var found)) return found;
        // 市集自成一派，好惡跟村莊一樣；開局聲望 0 照 Qud 的 Merchants
        if (id == Market.Faction) return new Faction(id, Market.Name, 0, VillageFeelings, 0);
        return VillageOf(id) == null ? null : new Faction(id, "村莊", 0, VillageFeelings, 0);
    }
}
