namespace FantasyExploration.Engine;

// 附加特性的稀有度，由常見到稀有（照 Qud 的 C、U、R、R2、R3）
public enum ModRarity { C, U, R, R2, R3 }

// 一種附加特性：Tables 對藍圖標籤 Mods 裡的類別，MinTier 是物品至少第幾階，Value 是價值乘幾倍，Weight 是重量乘幾倍；
// Fits 是類別以外的條件；Apply 套上去時改數值（第二個參數是特性等級）；Effect 是查看時寫的效果
public sealed record ItemMod(string Id, string Name, ModRarity Rarity, double Value, string Tables, Func<GameObject, string> Effect)
{
    public int MinTier { get; init; } = 1;
    public double Weight { get; init; } = 1;
    public Func<GameObject, bool> Fits { get; init; } = _ => true;
    public Action<GameObject, int> Apply { get; init; } = (_, _) => { };
}

// 附加特性（照 Qud 的 Mods.xml、ModificationFactory 與各個 Mod 零件）：生出來時擲，最多三個。
// 數值直接改在武器、護甲這些零件上，存檔與拆疊自動跟著；這裡只記有哪幾個（List，用逗號分開，順序照 All）。
// 名字前綴、價值與重量的倍率看 List 算，不改藍圖的數字
public sealed class ItemMods : Part
{
    public string List { get; set; } = "";

    public static readonly ItemMod[] All =
    {
        new("sharp", "銳利", ModRarity.C, 1.1, "Blade", _ => "穿透 +1")
        {
            Apply = (o, _) =>
            {
                if (o.GetPart<MeleeWeapon>() is { } w) w.PenBonus++;
                if (o.GetPart<ThrownWeapon>() is { } t) t.PenetrationBonus++;
            },
        },
        new("masterwork", "精工", ModRarity.U, 1.2, "Weapon,Missile", _ => $"暴擊率 {MeleeCombat.CriticalPercentOf(1)}%")
        {
            Apply = (o, _) =>
            {
                if (o.GetPart<MeleeWeapon>() is { } w) w.CritBonus++;
                if (o.GetPart<MissileWeapon>() is { } m) m.CritBonus++;
            },
        },
        new("counterweighted", "配重", ModRarity.C, 1.1, "Weapon", o => $"命中率 +{5 * (o.GetPart<MeleeWeapon>()?.HitBonus ?? 0)}%")
        {
            Apply = (o, tier) => { if (o.GetPart<MeleeWeapon>() is { } w) w.HitBonus += (tier + 3) / 3; },
        },
        new("reinforced", "強化", ModRarity.U, 1.2, "Body", _ => "護甲值 +1") { Apply = (o, _) => o.GetPart<Armor>()!.AV++ },
        new("visored", "覆面", ModRarity.C, 1.1, "Helmet", _ => "閃避值 +1") { MinTier = 2, Apply = (o, _) => o.GetPart<Armor>()!.DV++ },
        new("sixfingered", "靈巧", ModRarity.R, 1.3, "Glove", _ => "敏捷 +1") { MinTier = 3, Apply = (o, _) => o.GetPart<Armor>()!.Agility++ },
        new("wooly", "襯絨", ModRarity.U, 1.2, "Glove,Head,Helmet,Body,Cloak,Boot", o => $"抗熱、抗寒 +{Wool(o)}")
        {
            Apply = (o, _) =>
            {
                var a = o.GetPart<Armor>()!;
                a.HeatResist += Wool(o);
                a.ColdResist += Wool(o);
            },
        },
        new("lanterned", "嵌燈", ModRarity.U, 1.2, "Helmet", o => $"照亮身邊 {o.GetPart<LightSource>()?.Radius} 格")
        {
            Fits = o => !o.HasPart<LightSource>(), Apply = (o, tier) => o.AddPart(new LightSource { Radius = tier + 1 }),
        },
        new("slender", "輕巧", ModRarity.C, 1.1, "Common", _ => "重量減半") { Weight = 0.5 },
        new("willowy", "羽輕", ModRarity.R, 1.3, "Common", _ => "重量剩四分之一") { Weight = 0.25 },
        new(Sturdy, "堅固", ModRarity.C, 1.1, "Common", _ => "不會壞掉、不會破甲，但還是打得爛")
        {
            Apply = (o, _) => { if (o.GetStat(Stats.Hitpoints) is { } hp) hp.BaseValue += hp.BaseValue / 4; },
        },
        new(Lacquered, "上漆", ModRarity.C, 1.1, "Common", _ => "不會生鏽")
        {
            // 布與軟皮這類很有彈性的套不上（ModLacquered 看 Springy），標籤 Springy
            Fits = o => !o.HasTag("Springy"),
        },
        new("engraved", "雕紋", ModRarity.C, 2, "Common", _ => "刻著花紋，比較值錢"),
        new("jewel", "鑲寶石", ModRarity.R, 5, "Common", _ => "嵌著寶石，值錢得多"),
    };

    public const string Sturdy = "sturdy", Lacquered = "lacquered";

    private static int Wool(GameObject o) => o.GetPart<Armor>()?.WornOn == "Body" ? 10 : 5;

    // 每次擲到的機率（%，Qud 的 BaseModChance），一件擲 Rolls 次。測試設成 0 就不擲
    public static int Chance { get; set; } = 3;
    public const int Rolls = 3;

    // 各稀有度的權重（ModificationFactory.getBaseRarityWeight）
    private static readonly int[] RarityWeights = { 100000, 40000, 10500, 1500, 150 };

    // 剛生出來的東西擲附加特性：沒有 Mods 標籤的不擲。先抽稀有度再從那一級均抽，那一級沒有能用的、抽到已經有的都落空
    internal static void Roll(GameObject o, Random rng)
    {
        if (Chance <= 0 || o.Tags.GetValueOrDefault("Mods") is not { Length: > 0 } tag) return;
        var tables = tag.Split(',');
        var tier = Math.Clamp(int.TryParse(o.Tags.GetValueOrDefault("Tier"), out var t) ? t : 1, 1, 8);
        for (var i = 0; i < Rolls; i++)
        {
            if (rng.Next(100) >= Chance) continue;
            var pick = rng.Next(RarityWeights.Sum());
            var rarity = 0;
            while (pick >= RarityWeights[rarity]) pick -= RarityWeights[rarity++];
            var able = All.Where(m => (int)m.Rarity == rarity && tier >= m.MinTier && m.Tables.Split(',').Any(tables.Contains) && m.Fits(o)).ToList();
            if (able.Count > 0) Add(o, able[rng.Next(able.Count)].Id, FuzzTier(tier, rng));
        }
    }

    // 套上一個特性；已經有的不再套，回傳有沒有套上
    public static bool Add(GameObject o, string id, int tier)
    {
        var mod = All.Single(m => m.Id == id);
        if (Has(o, id)) return false;
        var mine = o.GetPart<ItemMods>() ?? o.AddPart(new ItemMods());
        mine.List = string.Join(',', mine.Mods.Append(mod).OrderBy(m => Array.IndexOf(All, m)).Select(m => m.Id));
        mod.Apply(o, tier);
        return true;
    }

    // 特性等級在物品階級上下浮動（ModificationFactory.fuzzTier）：擲 1～10 減一再擲，11～20 加一再擲，其他就定了
    internal static int FuzzTier(int tier, Random rng)
    {
        while (true)
        {
            var roll = rng.Next(1, 101);
            if (roll <= 10 && tier > 1) tier--;
            else if (roll > 20 || tier >= 8) return tier;
            else tier++;
        }
    }

    public IEnumerable<ItemMod> Mods => Read(List);
    private static IEnumerable<ItemMod> Read(string list) => All.Where(m => list.Split(',').Contains(m.Id));

    public static bool Has(GameObject o, string id) => o.GetPart<ItemMods>()?.Mods.Any(m => m.Id == id) == true;

    // 接在本名前面：「銳利、配重的」
    public string Prefix => PrefixOf(List);
    public static string PrefixOf(string list) => list == "" ? "" : string.Join("、", Read(list).Select(m => m.Name)) + "的";

    // 查看時一個特性一行：「銳利：穿透 +1」
    public IEnumerable<string> Lines => Mods.Select(m => $"{m.Name}：{m.Effect(Parent)}");

    public double ValueFactor => Mods.Aggregate(1.0, (v, m) => v * m.Value);
    public double WeightFactor => Mods.Aggregate(1.0, (v, m) => v * m.Weight);
}
