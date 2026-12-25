using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 冒險者去市集：世界地圖、日誌、說話交易、客人逛店、偷竊、存讀檔
public class MarketVisitTests
{
    public MarketVisitTests() => TestData.Load();

    private static GameState Arrive(int seed)
    {
        var g = new GameState(seed);
        TestData.NeverThirsty(g);
        var (x, y) = g.World.Market!.Landing;
        g.GoTo(x, y);
        return g;
    }

    private static GameState Reload(GameState g, Action<JsonObject>? change = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-market-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            if (change != null)
            {
                var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(root);
                File.WriteAllText(path, root.ToJsonString());
            }
            return SaveGame.Load(path)!;
        }
        finally { File.Delete(path); }
    }

    private static GameObject MapCell(GameState g) =>
        g.World.WorldMap.ObjectsAt(g.World.Market!.Cell.x, g.World.Market.Cell.y).Single(o => o.HasPart<TerrainTravel>());

    [Fact]
    public void 沒去過的看不到標記_去過就有標記說明與日誌()
    {
        var g = new GameState(3);
        g.RefreshWorldMap();
        Assert.False(g.KnowsMarket);
        Assert.Equal(Market.Terrain, MapCell(g).Blueprint);
        Assert.DoesNotContain(g.KnownPlaces(), p => p.Name == Market.Name);
        Assert.DoesNotContain(Market.Faction, g.KnownFactions);

        g.GoTo(g.World.Market!.Landing.x, g.World.Market.Landing.y);
        g.RefreshWorldMap();
        Assert.True(g.KnowsMarket);
        var look = MapCell(g).GetPart<Render>()!;
        Assert.Equal((Market.Name, "■", DfColor.LightCyan), (look.DisplayName, look.RenderString, look.Color));
        Assert.NotEqual("", MapCell(g).Description);
        Assert.Contains(Market.Faction, g.KnownFactions);
        Assert.Equal(Market.Name, g.FactionName(Market.Faction));

        // 日誌裡取消標記就變回地形
        var place = Assert.Single(g.KnownPlaces(), p => p.Name == Market.Name);
        g.ToggleMark(place);
        Assert.Equal(Market.Terrain, MapCell(g).Blueprint);
    }

    [Fact]
    public void 從世界地圖下來落在南邊那一區的路上()
    {
        var g = new GameState(3) { CanGetLost = false };
        var market = g.World.Market!;
        Assert.True(g.EnterWorldMap());
        g.Zone.TryMove(g.Player, market.Cell.x - 1, market.Cell.y);
        g.PlayerStep(1, 0);
        Assert.True(g.LeaveWorldMap());
        Assert.Equal(market.Landing, (g.Zone.WX, g.Zone.WY));
        Assert.InRange(Math.Max(Math.Abs(g.Player.X - Market.LandingSpot.x), Math.Abs(g.Player.Y - Market.LandingSpot.y)), 0, 3);
        Assert.Equal(Market.Name, g.Zone.Name);
    }

    [Fact]
    public void 經過的時候約一成發現()
    {
        var (found, times) = (0, 300);
        var g = new GameState(3) { CanGetLost = false };
        TestData.NeverThirsty(g);
        var (x, y) = g.World.Market!.Cell;
        Assert.True(g.EnterWorldMap());
        for (var i = 0; i < times; i++)
        {
            g.Zone.TryMove(g.Player, x - 1, y);
            g.PlayerStep(1, 0);
            if (g.Discovery == g.World.Market.Landing) found++;
            g.AnswerDiscovery(false);
        }
        Assert.InRange(found, 14, 50);
    }

    [Fact]
    public void 能說話能交易_台詞是市集的()
    {
        var g = Arrive(4);
        foreach (var blueprint in new[] { "MarketFruit", "MarketBooks", "MarketApothecary", "MarketFish", "MarketShoes", "MarketHats", "MarketGloves", "MarketCloaks", "MarketArmor", "MarketHerder", "MarketTraveler" })
        {
            var o = GameObjectFactory.Create(blueprint, new Random(1), 2);
            o.GetPart<Brain>()!.Faction = Market.Faction;
            var (dx, dy) = TestData.FreeDir(g);
            g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
            var talk = new Conversation(g, o);
            Assert.EndsWith($"{o.Name}）", talk.Title);
            if (blueprint != "MarketTraveler")
            {
                Assert.True(g.CanTrade(o, out _), blueprint);
                talk.Options.Single(p => p.Label == "這些東西是哪裡來的？").Do();
                Assert.Equal(blueprint is "MarketFruit" or "MarketFish" or "MarketApothecary", !talk.Text.Contains("到處收的"));
            }
            talk.Options.Single(p => p.Label == "最近怎麼樣？").Do();
            Assert.DoesNotContain("屋裡", talk.Text);
            Assert.DoesNotContain("井", talk.Text);
            talk.Options.Single(p => p.Label == "你是哪裡人？").Do();
            g.Zone.Remove(o);
        }
    }

    [Fact]
    public void 客人會走去攤子旁邊()
    {
        var g = Arrive(4);
        var shopper = GameObjectFactory.Create("MarketTraveler", new Random(1), 2);
        shopper.GetPart<Brain>()!.Faction = Market.Faction;
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(shopper, g.Player.X + dx, g.Player.Y + dy);
        var near = false;
        for (var i = 0; i < 600 && !near; i++)
        {
            g.Wait();
            near = g.Zone.Creatures.Any(o => o.IsTrader && Math.Max(Math.Abs(o.X - shopper.X), Math.Abs(o.Y - shopper.Y)) == 1);
        }
        Assert.True(near);
    }

    [Fact]
    public void 動帳篷裡的東西會惹到市集的人()
    {
        var g = Arrive(4);
        var box = g.World.Market!.Zones.Select(p => g.World.GetZone(p.x, p.y, Zone.SurfaceZ)).SelectMany(z => z.AllObjects()).First(o => o.Blueprint == "MarketChest");
        g.GoTo(box.Zone!.WX, box.Zone.WY);
        Assert.True(g.WouldOffend(box));
        Assert.Empty(box.GetPart<Inventory>()!.Objects);
    }

    [Fact]
    public void 柵門關著也看得過去_一般的門不行()
    {
        foreach (var (blueprint, blocks) in new[] { (MarketBuilder.Gate, false), ("Door", true) })
        {
            var o = GameObjectFactory.Create(blueprint);
            Assert.Equal(blocks, o.GetPart<Render>()!.Occluding);
            o.GetPart<Door>()!.Set(true);
            Assert.False(o.GetPart<Render>()!.Occluding);
            o.GetPart<Door>()!.Set(false);
            Assert.Equal(blocks, o.GetPart<Render>()!.Occluding);
        }
    }

    [Fact]
    public void 存讀檔_市集還在原地_攤商與貨照舊()
    {
        var g = Arrive(5);
        g.RefreshWorldMap();
        var back = Reload(g);
        Assert.Equal(g.World.Market!.Cell, back.World.Market!.Cell);
        Assert.True(back.KnowsMarket);
        Assert.Equal(Market.MapBlueprint, MapCell(back).Blueprint);
        static string People(GameState s) => string.Join("|", s.Zone.Creatures.Where(o => o.HasPart<Talker>())
            .Select(o => $"{o.X},{o.Y},{o.Name},{Person.Of(o).Name},{o.GetPart<Brain>()!.Faction},{string.Join("+", o.GetPart<Inventory>()!.Objects.Select(i => i.Name))}").Order());
        Assert.Equal(People(g), People(back));
    }

    [Fact]
    public void 舊存檔的世界沒有市集_再存一次還是沒有()
    {
        var g = new GameState(5);
        var (x, y) = g.World.Market!.Landing;
        var old = Reload(g, root =>
        {
            root["FormatVersion"] = 41;
            root.Remove("NoMarket");
        });
        foreach (var world in new[] { old, Reload(old) })
        {
            Assert.Null(world.World.Market);
            Assert.False(world.KnowsMarket);
            world.GoTo(x, y);
            Assert.DoesNotContain(world.Zone.AllObjects(), o => o.Blueprint == MarketBuilder.Canvas);
            Assert.Equal(GameObjectFactory.NameOf(Market.Terrain), world.Zone.Name);
        }
        Assert.NotNull(Reload(g).World.Market);
    }
}
