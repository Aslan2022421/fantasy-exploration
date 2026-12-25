namespace FantasyExploration.Engine;

// 野外與洞穴裡的英雄從哪裡來（照 Qud）：混在平常的隊伍裡、洞穴的頭目、一整隊的派系隊伍。
// 用自己的亂數，不動那一區原本放的東西；舊存檔的世界（ZoneManager.Plain）沒有英雄
public static class HeroParties
{
    public const int Salt = 60, LairSalt = 61;

    // 護衛幾隻（Qud 的 HeroHasGuards）
    public const string Guards = "2-4";

    // 洞穴有頭目的機率（ZoneTemplates.xml 的 Caves，Furthest），牠守著那一區的箱子；頭目是誰在 Boss 1～4 這幾張表
    public const int BossPercent = 20;

    // 派系隊伍（FactionEncounters）：一區擲幾次、每次的機率、等級最多差多少
    public const int FactionRolls = 2, FactionPercent = 2, FactionLevelGap = 10;

    // GenericFactionPopulation 有 11 派，機會一樣；我們有對應生物的是這 4 派，抽到其他的就沒有
    public const int FactionKinds = 11;
    public static readonly (string[] Kinds, string Number)[] FactionParties =
    {
        (new[] { "BrownBear" }, "3-5"),
        (new[] { "CaveSpider", "GiantScorpion" }, "10-16"),
        (new[] { "Ape" }, "6-10"),
        (new[] { "GiantEagle" }, "12-18"),
    };

    // packs 是這一區已經放好的一群一群；標籤 HeroPercent 是那種生物的一隊有多少機率帶著英雄（SnapjawParty 3、GoatfolkParty 5）
    public static void Place(ZoneManager zm, Zone zone, IEnumerable<List<GameObject>> packs, bool[,]? reach = null)
    {
        if (zm.Plain) return;
        var rng = new Random(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, Salt));
        foreach (var pack in packs)
            if (pack.FirstOrDefault() is { } first && int.TryParse(first.BlueprintTag("HeroPercent"), out var percent) && rng.Next(100) < percent)
                AddHero(zone, first.Blueprint, rng, reach, first);
        if (zone.Z > Zone.SurfaceZ && rng.Next(100) < BossPercent && Populations.Has($"Boss {zone.Tier}"))
            foreach (var (kind, count) in Populations.Roll($"Boss {zone.Tier}", rng))
                for (var i = 0; i < count; i++) AddHero(zone, kind, rng, reach, zone.AllObjects().FirstOrDefault(o => o.HasTag("Chest")));
        for (var i = 0; i < FactionRolls; i++)
            if (rng.Next(100) < FactionPercent && rng.Next(FactionKinds) is var pick && pick < FactionParties.Length)
                AddFaction(zone, FactionParties[pick].Kinds, FactionParties[pick].Number, rng, reach);
    }

    // 一隻英雄加 2～4 隻同類的護衛
    public static GameObject? AddHero(Zone zone, string kind, Random rng, bool[,]? reach = null, GameObject? near = null)
    {
        if (ZoneBuilder.AddPack(zone, kind, 1, rng, reach, near) is not [var hero]) return null;
        Heroes.Make(hero, rng, zone.Tier);
        foreach (var guard in ZoneBuilder.AddPack(zone, kind, Dice.Roll(Guards, rng), rng, reach, hero)) Follower.Follow(guard, hero);
        return hero;
    }

    // 一隊同一派的：等級跟這一區差太多的不來，越接近越常見（25 減差距，至少 5）；第一隻是英雄，其他跟著牠
    public static GameObject? AddFaction(Zone zone, IEnumerable<string> kinds, string number, Random rng, bool[,]? reach = null)
    {
        // Qud 的一階是 5 級（FactionEncounters 的指令也這樣換算）
        int Gap(string kind) => Math.Abs(zone.Tier * 5 - GameObjectFactory.Template(kind)!.Stat(Stats.Level, 1));
        var bag = kinds.Where(k => Gap(k) <= FactionLevelGap).SelectMany(k => Enumerable.Repeat(k, Math.Max(5, 25 - Gap(k)))).ToList();
        if (bag.Count == 0) return null;
        GameObject? hero = null;
        for (var left = Dice.Roll(number, rng); left > 0; left--)
            foreach (var o in ZoneBuilder.AddPack(zone, bag[rng.Next(bag.Count)], 1, rng, reach, hero))
                if (hero != null) Follower.Follow(o, hero);
                else Heroes.Make(hero = o, rng, zone.Tier);
        return hero;
    }
}
