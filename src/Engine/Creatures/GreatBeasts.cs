using System.Runtime.CompilerServices;

namespace FantasyExploration.Engine;

// 有名字的巨獸（G17）：每個世界從獨居的大型生物（九頭蛇、山丘巨人）裡挑幾隻，用 Heroes 的名字與稱號，住在原本那一處獨居據點。
// 名字、稱號、殺過幾個人都由世界種子與據點位置算出來，不用存檔；打倒過沒有照樣看 Deeds。
public sealed class GreatBeast
{
    public required Lair Lair { get; init; }
    public required string Name { get; init; }
    public required int Kills { get; init; }
    public string Blueprint => Lair.Owner;
    public string LairId => Lair.Id;
}

public static class GreatBeasts
{
    // 身上記著是哪一隻巨獸的標籤（值同據點編號）
    public const string Tag = "GreatBeast";

    // 每個世界挑幾隻；候選是獨居的據點，最多放到這麼多
    public const int PerWorld = 3;

    // 算名字與殺過幾個人的亂數（跟其他用途分開）
    public const int Salt = 107;

    private static readonly ConditionalWeakTable<ZoneManager, IReadOnlyList<GreatBeast>> Cache = new();

    public static IReadOnlyList<GreatBeast> Of(ZoneManager world) => Cache.GetValue(world, Build);

    public static GreatBeast? Find(ZoneManager world, string lairId) => Of(world).FirstOrDefault(b => b.LairId == lairId);

    private static IReadOnlyList<GreatBeast> Build(ZoneManager world)
    {
        var rngs = world.Lairs.All.Where(l => l.Solitary && l.Owner is "Hydra" or "HillGiant")
            .Select(l => (Lair: l, Key: world.ZoneSeed(l.WX, l.WY, l.Bottom, Salt)))
            .OrderBy(x => x.Key).ThenBy(x => (x.Lair.WX, x.Lair.WY)).Take(PerWorld).ToList();
        var used = new HashSet<string>();
        var beasts = new List<GreatBeast>();
        foreach (var (lair, key) in rngs)
        {
            var rng = new Random(key);
            var faction = GameObjectFactory.Template(lair.Owner)?.GetPart<Brain>()?.Faction ?? "";
            var titles = Heroes.TitlesFor(faction);
            var title = titles[rng.Next(titles.Count)];
            var people = Names.People(Heroes.NamesFor(faction));
            var name = Names.Pick(people, used, rng);
            used.Add(name);
            beasts.Add(new GreatBeast { Lair = lair, Name = title.Name + GameObjectFactory.NameOf(lair.Owner) + name, Kills = rng.Next(3, 13) });
        }
        return beasts;
    }

    // 據點主人出生的時候套上名字與顏色（名字跟稱號照 Heroes）
    public static void Apply(GameObject owner, GreatBeast beast)
    {
        owner.Tags[Tag] = beast.LairId;
        if (owner.GetPart<Render>() is not { } look) return;
        look.DisplayName = beast.Name;
        look.Color = DfColor.LightMagenta;
    }
}
