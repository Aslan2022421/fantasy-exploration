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
    [Trait("Speed", "Slow")]
    public void 每個人都有種族_字名稱描述照那一族_顏色與數值照職業_山羊不套()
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
                var mixed = o.GetPart<Species>()!.Race2.Length > 0;
                Assert.Equal((race.Glyph, (mixed ? "混血" : race.Name) + was.DisplayName, was.Color), (look.RenderString, o.Name, look.Color));
                Assert.NotEqual("", race.Look);
                Assert.Equal(plain.Description + (mixed ? $"{race.Name}與{Races.Get(o.GetPart<Species>()!.Race2).Name}的混血。" : race.Look), o.Description);
                foreach (var s in o.Statistics.Values.Where(s => s.Name != Stats.Energy))
                    Assert.Equal((s.Name, plain.GetStat(s.Name)!.BaseValue), (s.Name, s.BaseValue));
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
    [InlineData("Orc", "Villager", "獸人村民", "o", DfColor.Cyan)]
    [InlineData("Gnome", "Merchant", "地精商人", "g", DfColor.Yellow)]
    [InlineData("Dragonborn", "Villager", "龍裔村民", "s", DfColor.Cyan)]
    public void 套上種族(string race, string blueprint, string name, string glyph, DfColor color)
    {
        var o = GameObjectFactory.Create(blueprint, new Random(1));
        Species.Apply(o, Races.Get(race));
        var look = o.GetPart<Render>()!;
        Assert.Equal((name, glyph, color, blueprint), (o.Name, look.RenderString, look.Color, o.Blueprint));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 村裡的人都是所在國家有的種族_合起來接近各國的比例()
    {
        var (seen, expected) = (new Dictionary<string, double>(), new Dictionary<string, double>());
        for (var seed = 1; seed <= 6; seed++)
        {
            var world = new ZoneManager(seed);
            // 中立地帶的村子有兩國的人，另外測（CardEffectTests）
            foreach (var (x, y) in world.Villages.Take(15).Where(v => world.Cards!.Village(v.x, v.y)!.Place.Id != "between"))
            {
                var nation = world.NationAt(x, y);
                foreach (var race in Folk(world.GetZone(x, y, Zone.SurfaceZ)).Select(RaceOf))
                {
                    Assert.Contains(race, nation.Land.Keys);
                    seen[race] = seen.GetValueOrDefault(race) + 1;
                    foreach (var (r, cells) in nation.Land) expected[r] = expected.GetValueOrDefault(r) + cells / (double)nation.Size;
                }
            }
        }
        var all = seen.Values.Sum();
        foreach (var (race, count) in expected) Assert.InRange(seen.GetValueOrDefault(race) / all, count / all - 0.07, count / all + 0.07);
    }

    [Fact]
    public void 混血的字用第一個家長_查看寫是哪兩族_同族不算混血()
    {
        var mixed = GameObjectFactory.Create("Villager", new Random(1));
        Species.Apply(mixed, Races.Get("Elf"), Races.Get("Human"));
        Assert.Equal(("混血村民", "e"), (mixed.Name, mixed.GetPart<Render>()!.RenderString));
        Assert.EndsWith("精靈與人類的混血。", mixed.Description);
        var same = GameObjectFactory.Create("Villager", new Random(1));
        Species.Apply(same, Races.Get("Elf"), Races.Get("Elf"));
        Assert.Equal(("精靈村民", ""), (same.Name, same.GetPart<Species>()!.Race2));
    }

    [Fact]
    public void 村裡的獸人是村子的人_同村的不會打他()
    {
        var g = new GameState(4);
        var (a, b) = (Folk(g.Zone)[0], Folk(g.Zone)[1]);
        a.RemovePart(a.GetPart<Species>()!);
        Species.Apply(a, Races.Get("Orc"));
        Assert.Equal(Factions.OfVillage(g.Zone.WX, g.Zone.WY), a.GetPart<Brain>()!.Faction);
        Assert.False(g.IsHostile(a));
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Equal(a.GetStat(Stats.Hitpoints)!.BaseValue, a.Stat(Stats.Hitpoints));
        Assert.False(b.IsDead);
    }

    [Fact]
    public void 套種族不動房子位置與物品()
    {
        var world = new ZoneManager(5);
        var (x, y) = world.Villages[0];
        var zone = new Zone { WX = x, WY = y, Z = Zone.SurfaceZ };
        for (var a = 0; a < Zone.Width; a++) for (var b = 0; b < Zone.Height; b++) zone.Add(GameObjectFactory.Create("Dirt"), a, b);
        VillageBuilder.Build(zone, VillagePlan.Of(world, x, y), 7, new Random(11), new Random(14), new Random(12));
        var before = Layout(zone);
        VillageBuilder.AssignRaces(zone, world.NationAt(x, y), new Random(13));
        Assert.All(Folk(zone), o => Assert.True(o.HasPart<Species>()));
        Assert.Equal(before, Layout(zone));
    }

    [Fact]
    public void 存檔讀檔原樣回來()
    {
        var g = new GameState(6);
        // 各族都放一個，不靠種子剛好抽到
        foreach (var (o, race) in Folk(g.Zone).Zip(Races.All))
        {
            o.RemovePart(o.GetPart<Species>()!);
            o.GetPart<Render>()!.DisplayName = GameObjectFactory.NameOf(o.Blueprint);
            Species.Apply(o, race);
        }
        var last = Folk(g.Zone)[^1];
        last.RemovePart(last.GetPart<Species>()!);
        last.GetPart<Render>()!.DisplayName = GameObjectFactory.NameOf(last.Blueprint);
        Species.Apply(last, Races.Get("Orc"), Races.Get("Human"));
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
                    // 舊版沒有 Species，外觀跟藍圖一樣所以沒寫
                    var parts = o!["Parts"]!.AsArray();
                    if (parts.FirstOrDefault(p => (string?)p!["Type"] == "Species") is not { } species) continue;
                    parts.Remove(species);
                    var look = parts.Single(p => (string?)p!["Type"] == "Render")!.AsObject();
                    look.Remove("RenderString");
                    look.Remove("DisplayName");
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
        var (x, y) = back.World.Villages.First(v => !back.World.Zones.ContainsKey(ZoneManager.MakeId(v.x, v.y, Zone.SurfaceZ)));
        var fresh = Folk(back.World.GetZone(x, y, Zone.SurfaceZ));
        Assert.NotEmpty(fresh);
        Assert.All(fresh, o => Assert.True(o.HasPart<Species>()));
    }
}
