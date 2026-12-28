namespace FantasyExploration.Engine;

// 地下的蛛網（G6）：用自己的亂數，不動那一區原本放的東西。有巨蜘蛛就有一窩 2～8 張在牠附近 4 格內，
// 每一區再散放 1～3 張；只放在走得到、只有地面的格子（不蓋樓梯、箱子、生物、東西）
public static class WebBuilder
{
    public const int Salt = 101, NestLeast = 2, NestMost = 8, NestRadius = 4, ScatterMost = 3;

    public static void Place(ZoneManager zm, Zone zone, bool[,]? reach)
    {
        var rng = new Random(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, Salt));
        bool Free(int x, int y) => Zone.Inside(x, y) && reach?[x, y] != false && zone.ObjectsAt(x, y) is { Count: > 0 } here
            && here.All(o => o.HasTag("Floor") && !o.HasPart<Web>());
        void AddWeb(int x, int y) => zone.Add(GameObjectFactory.Create(nameof(Web), rng, zone.Tier), x, y);

        // 巨蜘蛛附近一窩
        if (zone.Creatures.Where(o => o.Blueprint == "CaveSpider").ToList() is { Count: > 0 } spiders)
        {
            var center = spiders[rng.Next(spiders.Count)];
            var around = (from x in Enumerable.Range(Math.Max(0, center.X - NestRadius), Math.Min(Zone.Width, center.X + NestRadius + 1) - Math.Max(0, center.X - NestRadius))
                from y in Enumerable.Range(Math.Max(0, center.Y - NestRadius), Math.Min(Zone.Height, center.Y + NestRadius + 1) - Math.Max(0, center.Y - NestRadius))
                where Free(x, y) select (x, y)).ToList();
            Shuffle(around, rng);
            foreach (var (x, y) in around.Take(rng.Next(NestLeast, NestMost + 1))) AddWeb(x, y);
        }

        // 這一區散放的網
        var open = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where Free(x, y) select (x, y)).ToList();
        Shuffle(open, rng);
        foreach (var (x, y) in open.Take(rng.Next(1, ScatterMost + 1))) AddWeb(x, y);
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
