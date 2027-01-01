using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 聚落的首領：村長、市長、指揮官、國王；國王住在城堡裡（Leaders）
public class LeaderTests
{
    public LeaderTests() => TestData.Load();

    // 找一個有這種聚落的世界，冒險者在首領那一區
    internal static (GameState g, Settlement s, GameObject leader) At(SettlementKind kind)
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var g = new GameState(seed);
            if (g.World.Villages.Select(v => g.World.SettlementAt(v.x, v.y)!).FirstOrDefault(s => s.Kind == kind) is not { } s) continue;
            var at = Leaders.ZoneOf(g.World, s);
            g.GoTo(at.x, at.y);
            return (g, s, g.Zone.Creatures.Single(o => o.Blueprint == Leaders.Blueprint));
        }
        throw new InvalidOperationException($"找不到 {kind}");
    }

    [Theory]
    [InlineData(SettlementKind.Village, "村長", "elder")]
    [InlineData(SettlementKind.Town, "市長", "elder")]
    [InlineData(SettlementKind.Outpost, "指揮官", "commander")]
    [InlineData(SettlementKind.Fortress, "指揮官", "commander")]
    [InlineData(SettlementKind.Castle, "國王", "king")]
    public void 照聚落的種類稱呼_說自己的話_問路也換(SettlementKind kind, string title, string word)
    {
        var (g, s, leader) = At(kind);
        Assert.EndsWith(title, leader.Name);
        // 白天、沒受傷，第一次見面才說這一句
        var talk = new Conversation(g, leader);
        Assert.Equal(Speech.Say($"greet.first.{word}", null, ("name", Person.Of(leader).Name), ("here", g.World.SpokenKind(s.Home.x, s.Home.y))), talk.Text);
        Assert.Equal(Temper.Warm, Person.Of(leader).Temper);
        Assert.False(g.CanAskToJoin(leader));
        Assert.NotEmpty(Speech.Raw($"how.{word}"));
        // 在中心問得到他在哪
        g.GoTo(s.Home.x, s.Home.y);
        var folk = g.Zone.Creatures.First(o => o.Blueprint == "Villager");
        talk = ErrandTests.Pick(new Conversation(g, folk), "you.from");
        talk.Options.Single(o => o.Label == $"{title}在哪裡？").Do();
        Assert.Contains(Person.Of(leader).Name, talk.Text);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 國王在城堡裡_床與箱子也在_每個聚落剛好一個首領()
    {
        var kings = 0;
        for (var seed = 1; seed <= 6; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var s in zm.Villages.Select(v => zm.SettlementAt(v.x, v.y)!).Where(s => s.Kind != SettlementKind.Village))
            {
                var at = Leaders.ZoneOf(zm, s);
                Assert.Single(s.Zones.SelectMany(z => zm.GetZone(z.x, z.y, Zone.SurfaceZ).Creatures), o => o.Blueprint == Leaders.Blueprint);
                if (s.Kind != SettlementKind.Castle) { Assert.Equal(s.Home, at); continue; }
                if (at == s.Home) continue;
                kings++;
                var (zone, castle) = (zm.GetZone(at.x, at.y, Zone.SurfaceZ), VillagePlan.Of(zm, at.x, at.y).HouseOf(WorkHouses.Castle)!);
                var king = zone.Creatures.Single(o => o.Blueprint == Leaders.Blueprint);
                var brain = king.GetPart<Brain>()!;
                Assert.True(castle.Covers(king.X, king.Y) && castle.Covers(brain.HomeX, brain.HomeY) && castle.Covers(brain.BedX, brain.BedY));
                Assert.Contains(zone.ObjectsAt(brain.BedX, brain.BedY), o => o.HasPart<Bed>() && o.HasTag(VillageBuilder.TakenBed));
                Assert.Contains(castle.Cells, p => zone.ObjectsAt(p.x, p.y).Any(o => o.Blueprint == "Chest"));
                Assert.Equal(Factions.OfVillage(s.Home.x, s.Home.y), brain.Faction);
                Assert.True(king.HasPart<Species>() && king.HasPart<Person>());
                // 屋裡照樣走得到他
                var reach = ZoneBuilder.Reachable(zone, VillagePlan.Of(zm, at.x, at.y).Square.Center.x, VillagePlan.Of(zm, at.x, at.y).Square.Center.y);
                Assert.True(reach[king.X, king.Y]);
            }
        }
        Assert.True(kings >= 6, $"{kings}");
    }

    // 國王在別的區，也託得了事、出得了面
    [Fact]
    public void 國王託事_別人翻臉了也由他出面()
    {
        var (g, s, king) = At(SettlementKind.Castle);
        Assert.NotEqual(s.Home, (g.Zone.WX, g.Zone.WY));
        g.GoTo(s.Home.x, s.Home.y);
        var given = false;
        for (var i = 0; i < 40 && !given; i++)
        {
            given = g.OffersHere.Any(q => q.GiverId == king.Id);
            g.Quests.Add(new Quest { GiverZone = g.Zone.Id, TurnedIn = true });
            g.Offers.Clear();
        }
        Assert.True(given);
        var folk = g.Zone.Creatures.First(o => o.Blueprint == "Villager");
        var quest = new Quest { Id = g.Quests.Count + 1, Kind = QuestKind.Slay, Target = "Wolf", TargetName = "狼", Title = "打倒狼", GiverZone = g.Zone.Id, GiverId = folk.Id, Giver = Person.Of(folk).Name };
        g.AcceptQuest(quest);
        Assert.Empty(g.MattersOf(king));
        HostileGiverTests.Anger(g, folk);
        Assert.Same(quest, Assert.Single(g.MattersOf(king)));
        Assert.DoesNotContain(g.Zone.Creatures.Where(o => o != folk && o.HasPart<Talker>()), o => g.MattersOf(o).Count > 0);
    }

    // 以前的存檔：每一種首領都叫村長，國王住中心那一區；人、編號都留著，搬進城堡
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 以前的存檔_國王搬進城堡_稱呼換掉(bool seenCastle)
    {
        var (g, s, king) = At(SettlementKind.Castle);
        var at = (x: g.Zone.WX, y: g.Zone.WY);
        var castle = VillagePlan.Of(g.World, at.x, at.y).HouseOf(WorkHouses.Castle)!;
        var castleZone = g.Zone;
        g.GoTo(s.Home.x, s.Home.y);
        // 改回以前的樣子
        var spot = VillagePlan.Of(g.World, s.Home.x, s.Home.y).Regions.SelectMany(r => r).First(p => g.Zone.CanEnter(king, p.x, p.y));
        castleZone.Remove(king);
        foreach (var o in castle.Cells.SelectMany(p => castleZone.ObjectsAt(p.x, p.y)).Where(o => o.Blueprint is "Chest" or "Bed").ToList()) castleZone.Remove(o);
        king.GetPart<Render>()!.DisplayName = king.GetPart<Render>()!.DisplayName.Replace("國王", "村長");
        (king.GetPart<Brain>()!.HomeX, king.GetPart<Brain>()!.HomeY) = (-1, -1);
        g.Zone.Add(king, spot.x, spot.y);
        if (!seenCastle) ((Dictionary<string, Zone>)g.World.Zones).Remove(castleZone.Id);

        var back = ConditionTests.Reload(g);
        var (zone, moved) = (back.World.Zones[castleZone.Id], back.World.Zones.Values.SelectMany(z => z.Creatures).Single(o => o.Blueprint == Leaders.Blueprint && back.World.SettlementAt(o.Zone!.WX, o.Zone.WY)!.Home == s.Home));
        Assert.Equal((king.Id, zone.Id), (moved.Id, moved.Zone!.Id));
        Assert.EndsWith("國王", moved.Name);
        var brain = moved.GetPart<Brain>()!;
        Assert.True(castle.Covers(moved.X, moved.Y) && castle.Covers(brain.HomeX, brain.HomeY) && castle.Covers(brain.BedX, brain.BedY));
        // 再存再讀不會多出一個
        back = ConditionTests.Reload(back);
        Assert.Single(s.Zones.Where(z => back.World.Zones.ContainsKey(ZoneManager.MakeId(z.x, z.y, Zone.SurfaceZ))).SelectMany(z => back.World.GetZone(z.x, z.y, Zone.SurfaceZ).Creatures), o => o.Blueprint == Leaders.Blueprint);
    }
}
