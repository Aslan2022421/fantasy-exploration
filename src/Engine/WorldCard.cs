using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 詞庫裡的一個選項（data/world/Card.xml）
public sealed record CardOption(string Slot, string Id, string Text, int Mood, IReadOnlySet<string> Themes, IReadOnlySet<string> Never,
    IReadOnlySet<string> Hopes, IReadOnlySet<string> Buts, IReadOnlyList<string> Foes);

// 世界簡介卡：開新的一局時，生成世界之前先填好，決定這一局的故事線（空格參考《奇幻探索物語 Quest》「構築一個世界」）。
// 由世界種子決定，不用存檔。前面填了什麼會影響後面：有關的比較容易一起出現，氣氛差太多的不會放在一起
public sealed record WorldCard(CardOption Where, CardOption Place, string From, string To, CardOption Found, CardOption Danger, CardOption Life,
    CardOption Hope, CardOption But, CardOption Cause, string Foe, string Hook)
{
    // 每有一個相同的主題，機會乘幾倍；同一張卡裡的描述，氣氛最多差多少（Mood 是 -2～2）
    private const int ThemeWeight = 3, MostMoodGap = 2;

    // 這一帶從哪裡到哪裡：世界地圖的地形，挑兩種
    private static readonly string[] Lands =
    {
        "WorldGrassland", "WorldCanyon", "WorldMarsh", "WorldHills", "WorldDesert", "WorldJungle", "WorldMountains", "WorldReedMarsh", "WorldCraters",
        "WorldFungalForest", "WorldDeepJungle", "WorldGreatLake", "WorldCrystalLand",
    };

    private static List<CardOption> options = new();
    public static IReadOnlyList<CardOption> Options => options;

    public static void LoadDirectory(string dir) => options = Directory.GetFiles(dir, "*.xml").Order().SelectMany(f => XDocument.Load(f).Root!.Elements()).Select(e =>
    {
        string[] Words(string name) => ((string?)e.Attribute(name) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return new CardOption(e.Name.LocalName, (string?)e.Attribute("Id") ?? "", e.Value.Trim(), (int?)e.Attribute("Mood") ?? 0, Words("Themes").ToHashSet(), Words("Never").ToHashSet(),
            Words("Hopes").ToHashSet(), Words(e.Name.LocalName == "hook" ? "But" : "Buts").ToHashSet(), Words("Foes"));
    }).ToList();

    public static WorldCard Fill(int seed)
    {
        var rng = new Random(seed);
        var picked = new List<CardOption>();
        CardOption Next(string slot) => Keep(Draw(Of(slot).Where(o => picked.All(p => Math.Abs(p.Mood - o.Mood) <= MostMoodGap && Fits(p, o))).ToList(), o => Weight(o, picked), rng));
        CardOption Keep(CardOption o) { picked.Add(o); return o; }

        var (where, place, found, danger, life) = (Next("where"), Next("place"), Next("found"), Next("danger"), Next("life"));
        // 希望、但是、原因要兜得起來，三個一起挑
        var knots = (from but in Of("but") where picked.All(p => Fits(p, but))
            from cause in Of("cause") where cause.Buts.Contains(but.Id)
            from wish in Of("hope") where but.Hopes.Contains(wish.Id) && (cause.Hopes.Count == 0 || cause.Hopes.Contains(wish.Id)) && (cause.Foes.Count > 0 || !wish.Text.Contains("{foe}"))
            select (wish, but, cause)).ToList();
        // 先挑「但是」再挑原因，配法多的才不會老是中
        var kind = Draw(knots.Select(k => k.but).Distinct().ToList(), o => Weight(o, picked), rng);
        var why = Draw(knots.Where(k => k.but == kind).Select(k => k.cause).Distinct().ToList(), o => Weight(o, picked), rng);
        var hope = Draw(knots.Where(k => k.but == kind && k.cause == why).Select(k => k.wish).ToList(), o => Weight(o, picked), rng);

        var ends = Lands.OrderBy(_ => rng.Next()).Take(2).Select(GameObjectFactory.NameOf).ToList();
        var foe = why.Foes.Count == 0 ? "" : why.Foes[rng.Next(why.Foes.Count)];
        var hooks = Of("hook").Where(h => h.Buts.Contains(kind.Id)).ToList();
        return new WorldCard(where, place, ends[0], ends[1], found, danger, life, hope, kind, why, foe, hooks[rng.Next(hooks.Count)].Text);
    }

    private static bool Fits(CardOption a, CardOption b) => !a.Never.Contains(b.Id) && !b.Never.Contains(a.Id);

    private static IEnumerable<CardOption> Of(string slot) => options.Where(o => o.Slot == slot);

    private static double Weight(CardOption o, List<CardOption> before) => Math.Pow(ThemeWeight, o.Themes.Count(t => before.Any(b => b.Themes.Contains(t))));

    private static CardOption Draw(List<CardOption> from, Func<CardOption, double> weight, Random rng)
    {
        var left = rng.NextDouble() * from.Sum(weight);
        foreach (var o in from)
            if ((left -= weight(o)) < 0) return o;
        return from[^1];
    }

    // 填好的卡寫成一段話；原因不在裡面，那是玩家要查的
    public string Text => $"{Where.Text}{Place.Text}\n從{From}到{To}，{Found.Text}。{Danger.Text}。{Turn}{Life.Text}。\n大家都盼著{Named(Hope.Text)}，可是{But.Text}。\n{Hook}";
    // 危險與日子一好一壞，中間接「不過」
    private string Turn => Math.Sign(Danger.Mood) * Math.Sign(Life.Mood) < 0 ? "不過" : "";

    public string Truth => Named(Cause.Text);

    private string Named(string text) => Foe == "" ? text : text.Replace("{foe}", GameObjectFactory.NameOf(Foe));
}
