namespace FantasyExploration.Engine;

// 遺跡與史事：知不知道在哪、知道了哪幾段、村民怎麼說
public sealed partial class GameState
{
    // 知道在哪的遺跡（世界座標），世界地圖上會標出來
    public HashSet<string> KnownRuins { get; } = new();

    // 知道了哪幾段史事（Fact.Id）
    public HashSet<string> KnownFacts { get; } = new();

    public bool KnowsRuin(int wx, int wy) => World.Ruins.At(wx, wy) is { } ruin && KnownRuins.Contains(ruin.Id);

    // 日誌的史事頁：一座遺跡、一個古國一組，知道幾段列幾段，照先後
    public IEnumerable<(string Group, List<Fact> Facts)> KnownHistory =>
        World.Ruins.Facts.Where(f => KnownFacts.Contains(f.Id)).GroupBy(f => f.Group).Select(g => (g.Key, g.ToList()));

    // 記下一段史事；已經知道的不再寫。照 Qud 的 JournalSultanNote：寫一行記在日誌的哪裡
    public bool Learn(Fact fact)
    {
        if (!KnownFacts.Add(fact.Id)) return false;
        Log.Add($"你在日誌的「史事」記下{fact.Group}的一段往事。");
        return true;
    }

    // 看墓碑、壁畫、雕像：那一段記進日誌，看過的顏色變暗。不花時間（照 Qud 的 Look）
    public void Read(GameObject o)
    {
        if (!IsUnread(o)) return;
        var fact = World.Ruins.Facts.First(f => f.Id == o.GetPart<Monument>()!.FactId);
        Log.Add($"{fact.Text}");
        Learn(fact);
        o.Tags["Read"] = "1";
        o.GetPart<Render>()!.Color = DfColor.DarkGray;
    }

    public bool IsUnread(GameObject o) => o.GetPart<Monument>() is { Text: not null } && !o.HasTag("Read");

    // 村民講得到幾格世界地圖以內的遺跡：Qud 的第一座最遠離開局村 8 格，開局村的人一定知道
    public const int RuinGossipCells = Ruins.Farthest;

    // 一個村子只知道一段，多半是毀滅，其他的是建立；同一個村子問誰都一樣（自訂）
    private const int DestroyedPercent = 75;

    // 說最近的遺跡在哪、知道的那一段；說了就記在世界地圖與日誌
    public string RuinGossip()
    {
        int Away(Ruin r) => Math.Max(Math.Abs(r.WX / ZoneManager.ZonesPerCell - Zone.WX / ZoneManager.ZonesPerCell), Math.Abs(r.WY / ZoneManager.ZonesPerCell - Zone.WY / ZoneManager.ZonesPerCell));
        if (World.Ruins.All.Where(r => Away(r) <= RuinGossipCells).OrderBy(Away).ThenBy(r => (r.WX, r.WY)).FirstOrDefault() is not { } ruin) return "這附近沒聽說過什麼古老的地方。";
        KnownRuins.Add(ruin.Id);
        var fact = ruin.Facts[new Random(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, 26)).Next(100) < DestroyedPercent ? Ruin.DestroyedFact : Ruin.FoundedFact];
        Learn(fact);
        return $"往{Compass(ruin.WX - Zone.WX, ruin.WY - Zone.WY)}走，在世界地圖上過 {Away(ruin)} 格是{ruin.Name}的遺跡。老人家說，{fact.Text}";
    }
}
