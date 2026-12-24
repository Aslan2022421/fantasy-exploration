using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村莊裡的人各是哪一族（Species、VillageBuilder.AssignRaces）
public class VillagerRaceTests
{
    public VillagerRaceTests() => TestData.Load();

    private static List<GameObject> Folk(Zone z) => z.AllObjects().Where(o => o.HasPart<Talker>()).ToList();

    private static string RaceOf(GameObject o) => o.GetPart<Species>()!.Race;

    // 一個人看得到的與比得出的全部
    private static string Sheet(GameObject o) => $"{o.Blueprint} {o.X},{o.Y} {o.GetPart<Species>()?.Race} {o.Name} {o.GetPart<Render>()!.RenderString} {o.GetPart<Render>()!.Color} {o.Description} "
        + string.Join(",", o.Statistics.Values.OrderBy(s => s.Name).Select(s => $"{s.Name}={s.BaseValue}"));

    // 套種族不該碰的：每樣東西在哪裡、主人是誰、身上帶什麼、行動能量
    private static List<string> Layout(Zone z) => z.AllObjects().Select(o => $"{o.Blueprint} {o.X},{o.Y} {o.Owner} {o.Stat(Stats.Energy)} {o.Stat(Stats.Hitpoints)} "
        + string.Join(",", (o.GetPart<Inventory>()?.Objects ?? new()).Select(i => $"{i.Blueprint}x{i.Count}"))).ToList();

    private static T WithFile<T>(Func<string, T> use)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-race-{Guid.NewGuid():N}.json");
        try { return use(path); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 同一個種子每次一樣()
    {
        List<string> Sheets() => Folk(new GameState(7).Zone).Select(Sheet).ToList();
        Assert.Equal(Sheets(), Sheets());
    }

    [Fact]
    public void 每個人都有種族_字名稱屬性描述照那一族_顏色與生命照職業_山羊不套()
    {
        for (var seed = 1; seed <= 8; seed++)
        {
            var zone = new GameState(seed).Zone;
            Assert.NotEmpty(Folk(zone));
            foreach (var o in Folk(zone))
            {
                var race = Races.Get(RaceOf(o));
                var plain = GameObjectFactory.Create(o.Blueprint, new Random(1));
                var (look, was) = (o.GetPart<Render>()!, plain.GetPart<Render>()!);
                Assert.Equal((race.Glyph, race.Name + was.DisplayName, was.Color), (look.RenderString, o.Name, look.Color));
                Assert.NotEqual("", race.Look);
                Assert.Equal(plain.Description + race.Look, o.Description);
                foreach (var s in o.Statistics.Values.Where(s => s.Name != Stats.Energy))
                    Assert.Equal((s.Name, race.Stats.GetValueOrDefault(s.Name, plain.GetStat(s.Name)!.BaseValue)), (s.Name, s.BaseValue));
                Assert.Equal(15, o.Stat(Stats.Hitpoints));
            }
            Assert.All(zone.AllObjects().Where(o => !o.HasPart<Talker>()), o => Assert.False(o.HasPart<Species>()));
        }
    }

    [Theory]
    [InlineData("Dwarf", "Villager", "矮人村民", "d", DfColor.Cyan)]
    [InlineData("Elf", "Merchant", "精靈商人", "e", DfColor.Yellow)]
    [InlineData("Human", "VillageElder", "人類村長", "U", DfColor.LightCyan)]
    [InlineData("Halfling", "Villager", "半身人村民", "u", DfColor.Cyan)]
    public void 套上種族(string race, string blueprint, string name, string glyph, DfColor color)
    {
        var o = GameObjectFactory.Create(blueprint, new Random(1));
        Species.Apply(o, Races.Get(race));
        var look = o.GetPart<Render>()!;
        Assert.Equal((name, glyph, color, blueprint), (o.Name, look.RenderString, look.Color, o.Blueprint));
    }

    [Fact]
    public void 一村多半是主要種族_也有別族()
    {
        int main = 0, all = 0;
        for (var seed = 1; seed <= 4; seed++)
        {
            var world = new ZoneManager(seed);
            foreach (var (x, y) in world.Villages.Where(v => Races.OfVillage(world, v.x, v.y) != null).Take(15))
            {
                var races = Folk(world.GetZone(x, y, Zone.SurfaceZ)).Select(RaceOf).ToList();
                main += races.Count(r => r == Races.OfVillage(world, x, y)!.Id);
                all += races.Count;
            }
        }
        Assert.InRange(main / (double)all, 0.88, 0.99);
    }

    [Fact]
    public void 查不到哪一族住的地形_村民沒有種族_字與名稱照藍圖()
    {
        var world = new ZoneManager(1);
        var (x, y) = world.Villages.First(v => Races.OfVillage(world, v.x, v.y) == null);
        var folk = Folk(world.GetZone(x, y, Zone.SurfaceZ));
        Assert.NotEmpty(folk);
        Assert.All(folk, o =>
        {
            Assert.False(o.HasPart<Species>());
            Assert.Equal((GameObjectFactory.NameOf(o.Blueprint), "U"), (o.Name, o.GetPart<Render>()!.RenderString));
        });
    }

    [Fact]
    public void 套種族不動房子位置與物品()
    {
        var world = new ZoneManager(5);
        var (x, y) = world.Villages[0];
        var zone = new Zone { WX = x, WY = y, Z = Zone.SurfaceZ };
        VillageBuilder.Build(zone, 5, 5, new Random(11), new Random(12));
        var before = Layout(zone);
        VillageBuilder.AssignRaces(zone, Races.Get("Dwarf"), new Random(13));
        Assert.All(Folk(zone), o => Assert.True(o.HasPart<Species>()));
        Assert.Equal(before, Layout(zone));
    }

    [Fact]
    public void 存檔讀檔原樣回來()
    {
        var g = new GameState(6);
        // 四族都放一個，不靠種子剛好抽到
        foreach (var (o, race) in Folk(g.Zone).Zip(Races.All))
        {
            o.RemovePart(o.GetPart<Species>()!);
            o.GetPart<Render>()!.DisplayName = GameObjectFactory.NameOf(o.Blueprint);
            Species.Apply(o, race);
        }
        var back = WithFile(path => { SaveGame.Save(g, path); return SaveGame.Load(path)!; });
        Assert.Equal(Folk(g.Zone).Select(Sheet), Folk(back.Zone).Select(Sheet));
    }

    [Theory]
    [InlineData(36, true)]
    [InlineData(19, false)]
    public void 舊存檔去過的村莊維持原樣_沒去過的有種族(int version, bool merchant)
    {
        var g = new GameState(4);
        var back = WithFile(path =>
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = version;
            foreach (var zone in root["Zones"]!.AsArray())
            {
                var objects = zone!["Objects"]!.AsArray();
                foreach (var o in objects.ToList())
                {
                    if (!merchant && (string?)o!["Blueprint"] == "Merchant") { objects.Remove(o); continue; }
                    // 舊版沒有 Species，外觀與數值跟藍圖一樣所以沒寫
                    var parts = o!["Parts"]!.AsArray();
                    if (parts.FirstOrDefault(p => (string?)p!["Type"] == "Species") is not { } species) continue;
                    parts.Remove(species);
                    var look = parts.Single(p => (string?)p!["Type"] == "Render")!.AsObject();
                    look.Remove("RenderString");
                    look.Remove("DisplayName");
                    foreach (var stat in new[] { Stats.Strength, Stats.Agility, Stats.Toughness }) o["Stats"]!.AsObject().Remove(stat);
                }
            }
            File.WriteAllText(path, root.ToJsonString());
            return SaveGame.Load(path)!;
        });
        Assert.Single(Folk(back.Zone), o => o.Blueprint == "Merchant");
        Assert.All(Folk(back.Zone), o =>
        {
            Assert.False(o.HasPart<Species>());
            Assert.Equal((GameObjectFactory.NameOf(o.Blueprint), "U", 16), (o.Name, o.GetPart<Render>()!.RenderString, o.Stat(Stats.Strength)));
        });
        var (x, y) = back.World.Villages.First(v => Races.OfVillage(back.World, v.x, v.y) != null && !back.World.Zones.ContainsKey(ZoneManager.MakeId(v.x, v.y, Zone.SurfaceZ)));
        var fresh = Folk(back.World.GetZone(x, y, Zone.SurfaceZ));
        Assert.NotEmpty(fresh);
        Assert.All(fresh, o => Assert.True(o.HasPart<Species>()));
    }
}
