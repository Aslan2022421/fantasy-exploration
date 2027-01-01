using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G16 雞與小甲蟲：村莊養雞（屬於村子）；小甲蟲不擋路、不打人、不算敵人；雞走過去啄掉
public class ChickenTests
{
    public ChickenTests() => TestData.Load();

    [Fact]
    public void 雞在村莊裡_屬於村子_字c棕色()
    {
        var g = new GameState(5) { UseLight = false };
        var chicken = GameObjectFactory.Create("Chicken");
        var look = chicken.GetPart<Render>()!;
        Assert.Equal(("雞", "c", DfColor.Brown), (look.DisplayName, look.RenderString, look.Color));
        Assert.True(chicken.GetPart<Brain>()!.Calm);
        Assert.Null(chicken.GetPart<MeleeWeapon>());
        var chickens = g.Zone.Creatures.Where(o => o.Blueprint == "Chicken").ToList();
        Assert.NotEmpty(chickens);
        var faction = g.Zone.Creatures.First(o => o.Blueprint == "Villager").GetPart<Brain>()!.Faction;
        Assert.All(chickens, c =>
        {
            Assert.Equal(faction, c.GetPart<Brain>()!.Faction);
            Assert.Equal(faction, c.Owner);
        });
    }

    // 雞與小甲蟲最後才放：拿掉牠們，剩下的跟沒放之前一格不差
    [Fact]
    public void 雞與小甲蟲不影響村莊與野外其他東西的位置()
    {
        static bool Critter(GameObject o) => o.Blueprint is "Chicken" or "GroundBeetle";
        static List<string> Look(Zone z) => z.AllObjects().Where(o => !Critter(o))
            .Select(o => $"{o.Blueprint} {o.X} {o.Y} {o.Owner} {o.GetPart<Person>()?.Name} {o.Stat(Stats.Energy)}").Order(StringComparer.Ordinal).ToList();
        foreach (var seed in new[] { 4, 5, 9 })
        {
            var (a, b) = (new ZoneManager(seed), new ZoneManager(seed));
            var home = a.Villages[0];
            foreach (var (x, y) in a.Villages.Take(6).Append((x: home.x + 2, y: home.y)))
            {
                var bare = ZoneBuilder.Surface(b, x, y, new Random(b.ZoneSeed(x, y, Zone.SurfaceZ, 0)));
                Provisions.Place(b, bare);
                if (b.HomeOf(x, y) == null) PlantBuilder.PlaceBank(bare, b.TerrainAt(x, y), new Random(b.ZoneSeed(x, y, Zone.SurfaceZ, PlantBuilder.BankSalt)));
                Assert.DoesNotContain(bare.AllObjects(), Critter);
                Assert.Equal(Look(bare), Look(a.GetZone(x, y, Zone.SurfaceZ)));
                // 後面的村子取名會避開這裡的人
                b.Restore(bare);
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 小甲蟲不在屋裡_門口_門前與路上()
    {
        var beetles = 0;
        foreach (var seed in new[] { 21, 22 })
        {
            var zm = new ZoneManager(seed);
            // 村莊，和村莊旁邊有路經過的野外
            foreach (var z in zm.Villages.SelectMany(v => new[] { v, (x: v.x + 1, v.y), (x: v.x, y: v.y + 1) }).Where(p => ZoneManager.Exists(p.x, p.y, Zone.SurfaceZ)).Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ)))
                foreach (var bug in z.AllObjects().Where(o => o.Blueprint == "GroundBeetle"))
                {
                    beetles++;
                    Assert.DoesNotContain(z.ObjectsAt(bug.X, bug.Y), o => o.Blueprint == "WoodFloor" || o.HasPart<Door>() || o.HasTag("Road"));
                    Assert.DoesNotContain(Roads.Ways.Where(w => Zone.Inside(bug.X + w.DX, bug.Y + w.DY)).SelectMany(w => z.ObjectsAt(bug.X + w.DX, bug.Y + w.DY)), o => o.HasPart<Door>());
                }
        }
        Assert.True(beetles > 60, $"{beetles}");
    }

    [Fact]
    public void 小甲蟲不擋路不打人不算敵人_雞會走過去啄掉()
    {
        var g = new GameState(5) { UseLight = false };
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        foreach (var o in g.Zone.AllObjects().Where(o => o.Blueprint == "GroundBeetle").ToList()) g.Zone.Remove(o);
        TestData.NeverTired(g);
        var (dx, dy) = TestData.FreeDir(g);
        int bx = g.Player.X + dx, by = g.Player.Y + dy;
        var bug = GameObjectFactory.Create("GroundBeetle");
        g.Zone.Add(bug, bx, by);
        TestData.Look(g);
        Assert.False(bug.IsCreature);
        Assert.False(g.Zone.ObjectsAt(bx, by).Any(o => o.GetPart<Physics>()?.Solid == true));
        Assert.True(g.Zone.CanEnter(g.Player, bx, by));
        Assert.False(g.IsFoe(bug));
        Assert.DoesNotContain(g.ActionsFor(bug), a => a.Command == Physics.Attack);
        // 雞在離小甲蟲幾格的地方，沒事時會走過來啄掉
        int cdx = dx == 0 ? 1 : -dx, cdy = dy == 0 ? 1 : -dy;
        var chicken = GameObjectFactory.Create("Chicken");
        g.Zone.Add(chicken, g.Player.X + dx + cdx * 3, g.Player.Y + dy + cdy * 3);
        TestData.Look(g);
        for (var i = 0; i < 120 && bug.Zone != null; i++) g.Wait();
        Assert.Null(bug.Zone);
        Assert.Contains(g.Log, l => l.Contains("啄掉了小甲蟲"));
    }
}
