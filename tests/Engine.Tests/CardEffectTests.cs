using System.Security.Cryptography;
using System.Text;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 開局前填的空格（WorldCards）真的用在世界上：據點、村莊
public class CardEffectTests
{
    public CardEffectTests() => TestData.Load();

    private static readonly Lazy<List<ZoneManager>> Worlds = new(() => Enumerable.Range(1, 12).Select(s => new ZoneManager(s)).ToList());

    // 舊存檔的世界：沒有設定值、據點照舊的規則（這兩樣只有引擎內部能設）
    internal static ZoneManager Old(int seed)
    {
        var zm = new ZoneManager(seed);
        typeof(ZoneManager).GetProperty("Plain")!.SetValue(zm, true);
        typeof(ZoneManager).GetProperty("OldLairSpots")!.SetValue(zm, true);
        return zm;
    }

    private static string LairsOf(ZoneManager zm) => string.Join("\n", zm.Lairs.All.Select(l => $"{l.Id} {l.Owner} {l.Outside} {string.Join("/", l.Below.Select(b => string.Join(",", b)))}"));

    private static string Look(Zone z) => string.Join("\n", z.AllObjects().Select(o => $"{o.Blueprint} {o.X} {o.Y} {o.GetPart<Person>()?.Name} {o.GetPart<Person>()?.Temper} {o.GetPart<Species>()?.Race} {o.GetPart<Species>()?.Race2}").Order(StringComparer.Ordinal));

    private static Zone Surface(ZoneManager zm, (int x, int y) v) => zm.GetZone(v.x, v.y, Zone.SurfaceZ);

    // 抽到那一種的村莊，最多拿幾個
    private static List<(ZoneManager World, VillageCard Card, Zone Zone)> VillagesOf(Func<VillageCard, bool> want, int most = 12) =>
        (from w in Worlds.Value from v in w.Villages let c = w.Cards!.Village(v.x, v.y)! where want(c) select (w, c, v)).Take(most).Select(t => (t.w, t.c, Surface(new ZoneManager(t.w.WorldSeed), t.v))).ToList();

    private static List<GameObject> Folk(Zone z) => z.AllObjects().Where(o => o.HasPart<Talker>()).ToList();

    // ---- 據點 ----

    [Fact]
    public void 各國的那群怪物真的有據點_主人對_總數125()
    {
        var found = 0;
        foreach (var w in Worlds.Value)
        {
            Assert.Equal(Lairs.Count, w.Lairs.All.Count);
            foreach (var g in w.Cards!.Nations.Where(c => c.Foe != "" && c.Site != null).GroupBy(c => c.Site!.Value))
            {
                found++;
                var lair = w.Lairs.At(g.Key.x, g.Key.y);
                Assert.NotNull(lair);
                Assert.Equal(g.First().Foe, lair.Owner);
                Assert.InRange(lair.Below.Count, 1, Lairs.MostBelow);
            }
        }
        Assert.True(found > 10);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 那群怪物的據點每一層都有主人那一種_最底層有主人與寶箱()
    {
        // 每一種怪物各看一處
        var sites = (from w in Worlds.Value from c in w.Cards!.Nations where c.Foe != "" && c.Site != null
            let l = w.Lairs.At(c.Site!.Value.x, c.Site.Value.y)! where l.Owner == c.Foe select (w, l)).DistinctBy(t => t.l.Owner).ToList();
        Assert.Contains(sites, t => WorldCards.IsDead(t.l.Owner));
        foreach (var (w, lair) in sites)
        {
            var zm = new ZoneManager(w.WorldSeed);
            for (var z = Zone.SurfaceZ; z <= lair.Bottom; z++)
            {
                var level = zm.GetZone(lair.WX, lair.WY, z);
                Assert.Contains(level.Creatures, o => o.Blueprint == lair.Owner && o.Tags.GetValueOrDefault(LairBuilder.Tag) == lair.Id);
            }
            var bottom = zm.GetZone(lair.WX, lair.WY, lair.Bottom);
            Assert.Single(bottom.Creatures, o => o.HasTag(LairBuilder.OwnerTag));
            Assert.Single(bottom.AllObjects(), o => o.HasTag("Chest"));
        }
    }

    [Fact]
    public void 怪物多的國家每一群比較大_太平的比較小()
    {
        double Average(Func<NationCard, bool> want) => (from w in Worlds.Value from l in w.Lairs.All where !l.Solitary && want(w.Cards!.At(l.WX, l.WY)) from level in l.Below from n in level select n).Average();
        bool Calm(NationCard c) => c.Found.Id == "peace" || c.Danger.Id == "rare";
        bool Crowded(NationCard c) => c.Found.Id == "hordes" || c.Danger.Id == "everywhere";
        var usual = Average(c => !Calm(c) && !Crowded(c));
        Assert.True(Average(c => Crowded(c) && !Calm(c)) > usual);
        Assert.True(Average(c => Calm(c) && !Crowded(c)) < usual);
    }

    // ---- 舊存檔的世界、同一個種子 ----

    // 沒有設定值的時候據點該長的樣子（種子 2 的全部據點）；世界地圖改成先有海陸之後重新記的
    private const string Before = "506C2E536FF5CE15B3196B35934C4B1F21BD06603";

    [Fact]
    public void 沒有設定值的世界_據點不受設定值影響_沒去過的村莊全是方屋()
    {
        var zm = Old(2);
        Assert.Null(zm.Cards);
        Assert.StartsWith(Before, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(LairsOf(zm)))));
        Assert.All(zm.Villages.Take(12), v => Assert.All(VillagePlan.Of(zm, v.x, v.y).Houses, h => Assert.False(h.Round)));
        Assert.All(zm.Villages.Take(12), v => Assert.DoesNotContain(Surface(zm, v).AllObjects(), o => o.Blueprint == "OldBook"));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 同一個種子兩次一樣()
    {
        var (a, b) = (new ZoneManager(3), new ZoneManager(3));
        Assert.Equal(LairsOf(a), LairsOf(b));
        foreach (var v in a.Villages.Take(12)) Assert.Equal(Look(Surface(a, v)), Look(Surface(b, v)));
    }

    // ---- 村莊 ----

    [Fact]
    public void 做買賣的村子一定有商人()
    {
        var all = VillagesOf(c => c.Place.Id == "market");
        Assert.NotEmpty(all);
        Assert.All(all, t => Assert.Contains(t.Zone.Creatures, o => o.Blueprint == "Merchant"));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 中立地帶的村子有兩國的人()
    {
        // 只看鄰國有、自己國家沒有的種族，才分得出是哪一國的人
        var all = VillagesOf(c => c.Place.Id == "between" && c.Nation.Neighbor is { } n && n.Land.Keys.Except(c.Nation.Nation.Land.Keys).Any());
        Assert.NotEmpty(all);
        var (ours, theirs) = (0, 0);
        foreach (var (_, card, zone) in all)
            foreach (var s in Folk(zone).Select(o => o.GetPart<Species>()!))
            {
                bool From(Nation n) => n.Land.ContainsKey(s.Race) && (s.Race2.Length == 0 || n.Land.ContainsKey(s.Race2));
                Assert.True(From(card.Nation.Nation) || From(card.Nation.Neighbor!));
                if (!From(card.Nation.Nation)) theirs++;
                else ours++;
            }
        Assert.True(ours > 0 && theirs > 0);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 抄書的村子每間屋子有一本書_是村子的()
    {
        var all = VillagesOf(c => c.Place.Id == "books");
        Assert.NotEmpty(all);
        Assert.All(all, t =>
        {
            var books = t.Zone.AllObjects().Where(o => o.Blueprint == "OldBook").ToList();
            Assert.Equal(t.Zone.AllObjects().Count(o => o.HasPart<Door>()), books.Count);
            Assert.All(books, b => Assert.Contains(t.Zone.ObjectsAt(b.X, b.Y), o => o.Blueprint == "WoodFloor"));
            Assert.All(books, b => Assert.Equal(Factions.OfVillage(t.Zone.WX, t.Zone.WY), b.GetPart<Physics>()!.Owner));
        });
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 燒掉過的村子地上有碎石堆_不在屋裡()
    {
        var all = VillagesOf(c => c.Place.Id == "burnt");
        Assert.NotEmpty(all);
        Assert.All(all, t =>
        {
            var rubble = t.Zone.AllObjects().Where(o => o.Blueprint == RuinBuilder.Rubble).ToList();
            Assert.NotEmpty(rubble);
            Assert.All(rubble, r => Assert.DoesNotContain(t.Zone.ObjectsAt(r.X, r.Y), o => o.Blueprint == "WoodFloor"));
        });
    }

    [Theory]
    [InlineData(Temper.Warm, "kind", "fun")]
    [InlineData(Temper.Timid, "hard", "risky")]
    [InlineData(Temper.Cool, "busy", "tired")]
    [Trait("Speed", "Slow")]
    public void 日子過得怎樣_那種脾氣的村民比較多_村長一定熱心(Temper temper, string one, string two)
    {
        var folk = VillagesOf(c => c.Nation.Life.Id == one || c.Nation.Life.Id == two, 14).SelectMany(t => Folk(t.Zone)).ToList();
        Assert.All(folk.Where(o => o.GetPart<Talker>()!.QuestGiver), o => Assert.Equal(Temper.Warm, Person.Of(o).Temper));
        var others = folk.Where(o => !o.GetPart<Talker>()!.QuestGiver).ToList();
        // 兩次有一次就算，該有九分之五；其他人三分之一
        Assert.True(others.Count(o => Person.Of(o).Temper == temper) > others.Count * 0.42, $"{others.Count(o => Person.Of(o).Temper == temper)}/{others.Count}");
    }
}
