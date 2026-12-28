namespace FantasyExploration.Engine;

// 把據點的主人、手下、寶箱放進生成好的區（照 Qud 的 BasicLair、AddObjectBuilder、AddBlueprintBuilder）。
// 每一隻都記著是哪一處據點的（標籤 Lair），清掉了沒有就看還有沒有活的
public static class LairBuilder
{
    public const string Tag = "Lair", OwnerTag = "LairOwner", Mouth = "LairMouth";

    // 外面那一群離洞口幾格：樓梯 8 格內不放生物，再遠一點就看不到了
    private const int Near = 8, Far = 14;

    // 洞口落在水裡時，周圍幾格墊成乾的地面
    private const int DryRadius = 2;

    public static void DryGround(string?[,] solid, bool[,] wet, (int x, int y) mouth)
    {
        for (var x = mouth.x - DryRadius; x <= mouth.x + DryRadius; x++)
            for (var y = mouth.y - DryRadius; y <= mouth.y + DryRadius; y++)
                if (Zone.Inside(x, y) && wet[x, y]) (wet[x, y], solid[x, y]) = (false, null);
    }

    // 洞口外的一群：放在從洞口走得到、不遠的地方，之後自己到處走
    public static void AddOutside(Zone zone, Lair lair, (int x, int y) mouth, Random rng)
    {
        if (lair.Outside == 0) return;
        var reach = ZoneBuilder.Reachable(zone, mouth.x, mouth.y);
        int Away(int x, int y) => Math.Abs(x - mouth.x) + Math.Abs(y - mouth.y);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) reach[x, y] &= Away(x, y) is >= Near and <= Far;
        AddGroup(zone, lair, lair.Outside, rng, reach);
    }

    // 地下的一層：手下一群一群放；最底層先放主人與寶箱，洞穴很小時才不會被手下擠到沒地方放。
    // heroRng 是主人變成英雄用的亂數，舊存檔的世界沒有英雄，是 null
    public static void Fill(Zone zone, Lair lair, bool[,] reach, (int x, int y) stairs, Random rng, Random? heroRng, ZoneManager? world = null)
    {
        if (zone.Z == lair.Bottom) AddOwner(zone, lair, reach, stairs, rng, heroRng, world);
        foreach (var count in lair.Below[zone.Depth - 1]) AddGroup(zone, lair, count, rng, reach);
    }

    private static void AddOwner(Zone zone, Lair lair, bool[,] reach, (int x, int y) stairs, Random rng, Random? heroRng, ZoneManager? world)
    {
        var level = GameObjectFactory.Template(lair.Owner)!.Stat(Stats.Level, 1);
        if (ZoneBuilder.AddPack(zone, lair.Owner, 1, rng, reach) is [var owner])
        {
            owner.Tags[Tag] = owner.Tags[OwnerTag] = lair.Id;
            // 有手下的主人是英雄；身上的東西照地表的階級（GenerateLairOwner 的 ZoneTier）
            if (heroRng != null && !lair.Solitary) Heroes.Make(owner, heroRng, zone.SurfaceTier, lairOwner: true);
            // 獨居的少數幾隻是世界裡有名字的巨獸（G17）：名字與稱號照 Heroes
            if (world != null && GreatBeasts.Find(world, lair.Id) is { } beast) GreatBeasts.Apply(owner, beast);
            level = owner.Stat(Stats.Level, 1);
        }
        // 寶箱照主人的等級（AddLairAt 的 Chest）：等級 ÷ 5 ＋ 1，2～8 階
        ZoneBuilder.AddChest(zone, stairs.x, stairs.y, reach, rng, Math.Clamp(level / 5 + 1, 2, 8), anywhere: true);
    }

    private static void AddGroup(Zone zone, Lair lair, int count, Random rng, bool[,] reach)
    {
        foreach (var o in ZoneBuilder.AddPack(zone, lair.Owner, count, rng, reach)) o.Tags[Tag] = lair.Id;
    }
}
