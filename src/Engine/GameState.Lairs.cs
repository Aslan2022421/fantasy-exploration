namespace FantasyExploration.Engine;

// 據點：洞口寫什麼、清掉了沒有、村民怎麼說、知不知道在哪
public sealed partial class GameState
{
    // 聽說的據點（世界座標），世界地圖上會標出來；去過的不用記
    public HashSet<string> KnownLairs { get; } = new();

    public bool KnowsLair(int wx, int wy) => World.Lairs.At(wx, wy) is { } lair && (VisitedZone(wx, wy) || KnownLairs.Contains(lair.Id));

    public static string LairName(Lair lair) => $"{GameObjectFactory.NameOf(lair.Owner)}的據點";

    // 清掉了：每一層都去過，而且這一處的一隻都不剩（追出來、跑到別區的也算）
    public bool IsCleared(Lair lair) =>
        Enumerable.Range(Zone.SurfaceZ, lair.Below.Count + 1).All(z => World.Zones.ContainsKey(ZoneManager.MakeId(lair.WX, lair.WY, z)))
        && !World.Zones.Values.Any(z => z.Creatures.Any(o => !o.IsDead && o.Tags.GetValueOrDefault(LairBuilder.Tag) == lair.Id));

    // 查看洞口的一句：「獸人的據點，壯大」；獨居的沒有勢力
    public string LairText(Lair lair) => LairName(lair) + (IsCleared(lair) ? "，已經沒有怪物了" : lair.Strength == "" ? "" : "，" + lair.Strength);

    // 村民說最近的據點，最遠到隔壁那一格世界地圖（舊版是離村子約一區）；說了就知道在哪
    private const int GossipZones = ZoneManager.ZonesPerCell + 1;

    public string LairGossip()
    {
        int Away(Lair l) => Math.Max(Math.Abs(l.WX - Zone.WX), Math.Abs(l.WY - Zone.WY));
        if (World.Lairs.All.Where(l => Away(l) <= GossipZones).OrderBy(Away).ThenBy(l => (l.WX, l.WY)).FirstOrDefault() is not { } lair) return "附近還算太平。";
        KnownLairs.Add(lair.Id);
        var where = $"{Compass(lair.WX - Zone.WX, lair.WY - Zone.WY)}邊";
        return IsCleared(lair) ? $"{where}那處{LairName(lair)}已經沒有怪物了。"
            : $"{where}有一處{LairName(lair)}{(lair.Strength == "" ? "" : $"，勢力{lair.Strength}")}。";
    }
}
