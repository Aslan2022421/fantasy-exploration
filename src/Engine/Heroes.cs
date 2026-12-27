using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 英雄（照 Qud 的 HeroMaker.MakeHero）：普通生物套上樣板，生命 ×2、等級 ×1.5、六項屬性各 +25%，洋紅色，有稱號與名字，帶一份照階級的稀有東西。
// 藍圖標籤可以改樣板：Hero屬性Boost 是那項屬性加幾次 25%（熊、猿的力量 2，蛛蠍的敏捷 2）；
// HeroHitpoints、HeroAV、HeroDV、HeroSwarm 是變成英雄時換上的底子（哥布林照 Snapjaw Hero 0）。
// 名字用哪一族的名單、稱號有哪些在 data/names/Heroes.xml
public static class Heroes
{
    // 記在英雄身上的標籤，值是變成英雄以前的 Role（打倒的經驗要看，GameState.XpValue）
    public const string Tag = "Hero";

    public const string DefaultTitle = "傳奇", DefaultNames = "Orc";

    private static readonly string[] Attributes = { Stats.Strength, Stats.Agility, Stats.Constitution, Stats.Intelligence, Stats.Perception, Stats.Charisma };

    // 稱號：Stat 空的只是名稱；Boost 是加幾次 25%，不然就直接加 Amount
    public sealed record Title(string Name, string Stat, string Amount, bool Boost);

    private static readonly Dictionary<string, string> NameLists = new();
    private static readonly Dictionary<string, List<Title>> Titles = new();

    internal static void Read(XElement root)
    {
        static string[] Factions(XElement e) => ((string)e.Attribute("Factions")!).Split(',');
        lock (Titles)
        {
            foreach (var e in root.Elements("heronames"))
                foreach (var faction in Factions(e)) NameLists[faction] = (string)e.Attribute("Race")!;
            foreach (var e in root.Elements("herotitles"))
                foreach (var faction in Factions(e))
                    Titles[faction] = e.Elements("title").Select(t => new Title((string)t.Attribute("Name")!, (string?)t.Attribute("Stat") ?? "",
                        (string?)t.Attribute("Boost") ?? (string?)t.Attribute("Add") ?? "0", t.Attribute("Boost") != null)).ToList();
        }
    }

    public static string NamesFor(string faction) { lock (Titles) return NameLists.GetValueOrDefault(faction, DefaultNames); }
    public static IReadOnlyList<Title> TitlesFor(string faction) { lock (Titles) return Titles.GetValueOrDefault(faction) ?? new() { new(DefaultTitle, "", "0", false) }; }

    public static bool Is(GameObject o) => o.HasTag(Tag);

    // 把 o 變成英雄；tier 是身上東西的階級。lairOwner 是據點的主人，屬性再加一次、生命再加倍（JoppaWorldBuilder.GenerateLairOwner）
    public static void Make(GameObject o, Random rng, int tier, bool lairOwner = false)
    {
        if (Is(o)) return;
        int? Base(string stat) => int.TryParse(o.BlueprintTag("Hero" + stat), out var n) ? n : null;
        foreach (var stat in new[] { Stats.Hitpoints, Stats.AV, Stats.DV })
            if (Base(stat) is { } value && o.GetStat(stat) is { } s) s.BaseValue = value;
        var leads = Base("Swarm");
        if (leads is { } extra && o.GetPart<Swarmer>() is { } swarmer) swarmer.ExtraBonus = extra;

        // 主人的身分先寫成英雄才套樣板；底子是頭目的也不算雜兵
        o.Tags[Tag] = lairOwner || leads != null ? "Leader" : o.Tags.GetValueOrDefault("Role") ?? "";
        o.Tags["Role"] = "Hero";
        foreach (var name in Attributes) Boost(o, name, Base(name + "Boost") ?? 1);
        if (o.GetStat(Stats.Hitpoints) is { } hp) hp.BaseValue *= 2;
        if (o.GetStat(Stats.Level) is { } level) level.BaseValue = level.Value * 3 / 2;
        if (lairOwner)
        {
            foreach (var name in Attributes) Boost(o, name, 1);
            if (o.GetStat(Stats.Hitpoints) is { } more) more.BaseValue *= 2;
        }
        Name(o, rng);
        Equip(o, rng, tier);
    }

    // Qud 的 Statistic.BoostStat：每次加基礎值的四分之一，進位
    private static void Boost(GameObject o, string stat, int times)
    {
        if (o.GetStat(stat) is { } s && times > 0) s.BaseValue += (int)Math.Ceiling(s.BaseValue * 0.25 * times);
    }

    private static void Name(GameObject o, Random rng)
    {
        if (o.GetPart<Render>() is not { } look) return;
        var faction = o.GetPart<Brain>()?.Faction ?? "";
        var titles = TitlesFor(faction);
        var title = titles[rng.Next(titles.Count)];
        var amount = Dice.Roll(title.Amount, rng);
        if (title.Boost) Boost(o, title.Stat, amount);
        else if (o.GetStat(title.Stat) is { } s) s.BaseValue += amount;
        var people = Names.People(NamesFor(faction));
        look.DisplayName = title.Name + look.DisplayName + people[rng.Next(people.Count)];
        look.Color = DfColor.LightMagenta;
    }

    // 一份那一階的稀有東西（Qud 各派隊長的 Junk {zonetier}R）；穿得上、那個部位空著就穿上
    private static void Equip(GameObject o, Random rng, int tier)
    {
        var bag = o.GetPart<Inventory>() ?? o.AddPart(new Inventory());
        foreach (var item in Populations.Create("Loot", tier, rng, "R"))
        {
            var body = o.GetPart<Body>();
            if (body != null && Body.SlotsFor(item).FirstOrDefault(s => body.In(s.Id) == null) is { } slot)
            {
                item.Holder = o;
                body.Equipped[slot.Id] = item;
                body.RefreshGear();
            }
            else bag.Add(item);
        }
    }
}
