using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 田由村民採收（GameState.Farming）：農夫採農作物、藥師採藥草，離開的時候也在收
public class FarmingTests
{
    public FarmingTests() => TestData.Load();

    private const string Home = "Village:1.1";
    private const int Day = Calendar.TurnsPerDay;

    // 空地上一個採田的人，離冒險者 10 格
    private static (GameState g, GameObject o) One(string blueprint)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        TestData.NeverThirsty(g);
        var o = ConditionTests.Put(g, blueprint, 10, 0, hostile: false);
        o.GetPart<Brain>()!.Faction = Home;
        return (g, o);
    }

    private static GameObject Plant(GameState g, string blueprint, int dx, int dy, string owner = Home)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Physics>()!.Owner = owner;
        o.GetPart<Harvestable>()!.Ripe = true;
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    private static bool Ripe(GameObject o) => o.GetPart<Harvestable>()!.Ripe;
    private static int Has(GameObject o, string blueprint) => o.GetPart<Inventory>()!.Objects.Where(i => i.Blueprint == blueprint).Sum(i => i.Count);

    [Theory]
    [InlineData("Farmer", "ReedRootPlant", "ReedRoot", "MintPlant")]
    [InlineData("Herbalist", "MintPlant", "Mint", "ReedRootPlant")]
    [InlineData("Herbalist", "YarrowPlant", "Yarrow", "ReedRootPlant")]
    [InlineData("Herbalist", "AloePlant", "Aloe", "ReedRootPlant")]
    [InlineData("Herbalist", "LemongrassPlant", "Lemongrass", "ReedRootPlant")]
    public void 只採自己那一種_走到旁邊一次一株_收下的在身上(string who, string mine, string product, string other)
    {
        var (g, o) = One(who);
        var plants = Enumerable.Range(0, 8).Select(i => Plant(g, mine, 16 + i % 4, 2 + i / 4)).ToList();
        var left = new[] { Plant(g, other, 12, 2), Plant(g, mine, 12, -2, owner: ""), Plant(g, mine, 13, -2, owner: "Village:4.4") };
        var before = plants.Count(Ripe);
        for (var i = 0; i < 300 && plants.Any(Ripe); i++)
        {
            g.Wait();
            var now = plants.Count(Ripe);
            Assert.InRange(before - now, 0, 2);
            if (now < before) Assert.Contains(plants, p => !Ripe(p) && Math.Max(Math.Abs(p.X - o.X), Math.Abs(p.Y - o.Y)) <= 2);
            before = now;
        }
        Assert.All(plants, p => Assert.False(Ripe(p)));
        Assert.All(left, p => Assert.True(Ripe(p)));
        // 8 株至少 8 個，只留得下 5 個
        Assert.Equal(GameState.MostCarried, Has(o, product));
        Assert.All(plants, p => Assert.Contains(Harvestable.UnripeSuffix, p.Name));
    }

    [Theory]
    [InlineData("Villager", false)]
    [InlineData("Apothecary", false)]
    [InlineData("Farmer", true)]
    public void 一般村民與開店的藥師不採_晚上都不採(string who, bool night)
    {
        var (g, _) = One(who);
        if (night) g.Actions.PassAlone(g.Player, 700, ActionManager.ActionCost);
        Assert.Equal(!night, g.Now.IsDay);
        var plants = new[] { Plant(g, "ReedRootPlant", 12, 1), Plant(g, "MintPlant", 12, 2) };
        for (var i = 0; i < 100; i++) g.Wait();
        Assert.All(plants, p => Assert.True(Ripe(p)));
    }

    [Fact]
    public void 收下來的可以跟他買()
    {
        var (g, o) = One("Farmer");
        o.GetPart<Inventory>()!.Add(GameObjectFactory.Create("ReedRoot"));
        g.Zone.Remove(o);
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        Assert.True(g.CanTrade(o, out _));
        Assert.Contains(new Conversation(g, o).Options, t => t.Act == TalkAct.Trade);
    }

    // 田裡的二十五天再熟，野生的三十天
    [Fact]
    public void 田二十五天再熟_野生三十天()
    {
        var (g, zone, plants, who) = Outskirt();
        Assert.All(plants, p => Assert.Equal(25, p.GetPart<Harvestable>()!.RegrowDays));
        g.GoTo(zone.WX, zone.WY);
        zone.Remove(who);
        var field = plants[0].GetPart<Harvestable>()!;
        var wild = Plant(g, plants[0].Blueprint, 0, 0, owner: "").GetPart<Harvestable>()!;
        Assert.Equal(30, wild.RegrowDays);
        // 隔 days 天那時候熟了沒有
        bool Grown(Harvestable h, int days)
        {
            (h.Ripe, h.PickedTurn) = (false, (int)g.TurnsSurvived - (days - 1) * Day);
            g.Actions.Segments += (long)Day * ActionManager.SegmentsPerTurn;
            g.Wait();
            return h.Ripe;
        }
        g.Wait();
        // 等的那一回合也算進去，所以少一天才是還沒到
        Assert.Equal((false, true), (Grown(field, 24), Grown(field, 25)));
        Assert.Equal((false, true), (Grown(wild, 29), Grown(wild, 30)));
    }

    // 第 51 版以前沒採過的存成 -1：讀進來還是沒採過，不會自己變熟；田改成二十五天
    [Fact]
    public void 舊存檔沒採過的不會自己變熟()
    {
        var (g, zone, plants, _) = Outskirt();
        var wild = GameObjectFactory.Create("YarrowPlant");
        wild.GetPart<Harvestable>()!.Ripe = false;
        g.Zone.Add(wild, g.Player.X, g.Player.Y);
        var path = Path.Combine(Path.GetTempPath(), $"fe-unpicked-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 51;
            foreach (var o in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()))
                foreach (var part in o!["Parts"]!.AsArray().Where(p => (string?)p!["Type"] == "Harvestable"))
                {
                    if ((string?)o["Blueprint"] == "YarrowPlant") part!["PickedTurn"] = "-1";
                    part!.AsObject().Remove("RegrowDays");
                }
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!;
            var old = back.Zone.ObjectsAt(wild.X, wild.Y).Single(o => o.Blueprint == "YarrowPlant").GetPart<Harvestable>()!;
            Assert.Equal((Harvestable.NeverPicked, 30), (old.PickedTurn, old.RegrowDays));
            back.Actions.Segments += 60L * Day * ActionManager.SegmentsPerTurn;
            back.Wait();
            Assert.False(old.Ripe);
            Assert.All(back.World.Zones[zone.Id].AllObjects().Where(o => o.Tags.ContainsKey("Field")), o => Assert.Equal(25, o.GetPart<Harvestable>()!.RegrowDays));
        }
        finally { File.Delete(path); }
    }

    // 找一區有田的郊外，連採那塊田的人
    private static (GameState g, Zone zone, List<GameObject> plants, GameObject who) Outskirt()
    {
        for (var seed = 1; seed < 30; seed++)
        {
            var g = new GameState(seed);
            var (x, y) = (g.Zone.WX, g.Zone.WY);
            foreach (var (dx, dy) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
            {
                if (g.World.HomeOf(x + dx, y + dy) != null) continue;
                var zone = g.World.GetZone(x + dx, y + dy, Zone.SurfaceZ);
                var plants = zone.AllObjects().Where(o => o.Tags.ContainsKey("Field")).ToList();
                if (plants.Count < 50) continue;
                return (g, zone, plants, zone.Creatures.First(o => o.BlueprintTag("Harvests") != null));
            }
        }
        throw new InvalidOperationException("沒有找到有田的郊外");
    }

    // 離開很久再回來：有人照顧的大約兩成熟，沒有人照顧的全熟
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 離開後回來_有人收的田有熟有沒熟(bool tended)
    {
        var (g, zone, plants, who) = Outskirt();
        var (hx, hy) = (g.Zone.WX, g.Zone.WY);
        Assert.InRange(plants.Count(Ripe), 1, plants.Count / 2);
        g.GoTo(zone.WX, zone.WY);
        g.Wait();
        g.GoTo(hx, hy);
        if (!tended) zone.Remove(who);
        else who.GetPart<Inventory>()!.Objects.Clear();
        g.Actions.Segments += 100L * Day * ActionManager.SegmentsPerTurn;
        g.GoTo(zone.WX, zone.WY);
        g.Wait();
        if (!tended) { Assert.All(plants, p => Assert.True(Ripe(p))); return; }
        Assert.InRange(plants.Count(Ripe) / (double)plants.Count, 0.03, 0.4);
        Assert.Equal(GameState.MostCarried, who.GetPart<Inventory>()!.Objects.Where(o => o.Blueprint == plants[0].GetPart<Harvestable>()!.Product).Sum(o => o.Count));
        // 沒熟的還會再熟
        Assert.All(plants.Where(p => !Ripe(p)), p => Assert.InRange(g.TurnsSurvived - p.GetPart<Harvestable>()!.PickedTurn, 0, 25 * Day));
    }

    // 剛離開馬上回來，剛採過的不會變熟
    [Fact]
    public void 離開一下子就回來_沒熟的還是沒熟_存讀檔也一樣()
    {
        var (g, zone, plants, _) = Outskirt();
        var (hx, hy) = (g.Zone.WX, g.Zone.WY);
        g.GoTo(zone.WX, zone.WY);
        g.Wait();
        foreach (var h in plants.Select(p => p.GetPart<Harvestable>()!)) (h.Ripe, h.PickedTurn) = (false, (int)g.TurnsSurvived);
        g.GoTo(hx, hy);
        g.Actions.Segments += 200L * ActionManager.SegmentsPerTurn;
        g = ConditionTests.Reload(g);
        g.GoTo(zone.WX, zone.WY);
        g.Wait();
        Assert.All(g.Zone.AllObjects().Where(o => o.Tags.ContainsKey("Field")), p => Assert.False(Ripe(p)));
    }

    // 開局就離開時採的回合是負的，存讀檔後還記得
    [Fact]
    public void 開局前採的_存讀檔還記得()
    {
        var (g, zone, plants, _) = Outskirt();
        Assert.Contains(plants, p => p.GetPart<Harvestable>()!.PickedTurn is < 0 and not Harvestable.NeverPicked);
        var back = ConditionTests.Reload(g).World.Zones[zone.Id].AllObjects().Where(o => o.Tags.ContainsKey("Field")).OrderBy(o => (o.X, o.Y)).ToList();
        Assert.Equal(plants.OrderBy(o => (o.X, o.Y)).Select(p => (Ripe(p), p.GetPart<Harvestable>()!.PickedTurn)), back.Select(p => (Ripe(p), p.GetPart<Harvestable>()!.PickedTurn)));
    }

}
