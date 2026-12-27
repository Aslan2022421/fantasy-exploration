using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 「找一個沒去過的地點」：距離與放寬、指路對得上世界、什麼時候算找到、報酬、對話、存檔
public class FindSiteTests
{
    public FindSiteTests() => TestData.Load();

    private static (int x, int y) ZoneOf(string id)
    {
        var p = id.Split('.').Select(int.Parse).ToArray();
        return (p[0], p[1]);
    }

    // 開局村第一件事就是找地點的那幾局。先照種子算輪到哪一種（同 GameState.OfferSite），才不用一局一局開
    private static GameState SiteGame(int skip = 0)
    {
        var seed = Enumerable.Range(0, 200).Where(s => new ZoneManager(s) is var zm
            && new Random(unchecked(zm.ZoneSeed(zm.Villages[0].x, zm.Villages[0].y, Zone.SurfaceZ, 75) * 31)).Next(3) == 0).ElementAt(skip);
        var g = new GameState(seed);
        Assert.Equal(QuestKind.Site, g.OfferQuest()!.Kind);
        return g;
    }

    // 託找地點的那個人，接下以後也是找他
    private static GameObject Giver(GameState g) => g.GiverOf(g.Quests.Concat(g.Offers).First(q => q.Kind == QuestKind.Site && !q.TurnedIn && q.GiverId != 0))!;
    private static string You(string id, params (string, string)[] with) => Speech.Say(id, null, with);

    private static Landmarks Of(ZoneManager zm, Func<Site, bool>? known = null, Func<Site, bool>? valid = null, int seed = 1) =>
        new(zm, known ?? (_ => false), valid ?? (_ => true), new Random(seed));

    [Fact]
    public void 目的地兩個方向都離村十二到十八區_沒有才放寬_知道的不挑()
    {
        int near = 0, wider = 0;
        for (var seed = 1; seed <= 8; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages)
            {
                var village = new Site(Site.Village, v.x, v.y);
                int Wider(Site s)
                {
                    int dx = Math.Abs(s.WX - v.x), dy = Math.Abs(s.WY - v.y);
                    return Math.Max(0, Math.Max(Math.Max(dx, dy) - Landmarks.Most, Landmarks.Least - Math.Min(dx, dy)));
                }
                var target = Of(zm, seed: seed).Target(village)!.Value;
                var least = Landmarks.AllOf(zm).Where(s => s != village).Min(Wider);
                Assert.Equal(least, Wider(target));
                if (least == 0) near++; else wider++;
                // 挑到的那幾處都知道了，就再放寬
                var next = Of(zm, s => Wider(s) <= least, seed: seed).Target(village)!.Value;
                Assert.True(Wider(next) > least);
            }
        }
        Assert.True(near > 0 && wider > 0);
    }

    [Fact]
    public void 整個世界都知道了還是給得出知道的_沒有合的才沒有()
    {
        var zm = new ZoneManager(1);
        var village = new Site(Site.Village, zm.Villages[0].x, zm.Villages[0].y);
        Assert.NotNull(Of(zm, _ => true).Target(village));
        Assert.Null(Of(zm, valid: _ => false).Target(village));
    }

    [Fact]
    public void 每一種指路都對得上世界()
    {
        var kinds = new Dictionary<WayKind, int>();
        for (var seed = 1; seed <= 6; seed++)
        {
            var zm = new ZoneManager(seed);
            var all = Landmarks.AllOf(zm).ToList();
            foreach (var target in all)
            {
                var r = Of(zm, seed: target.WX * 100 + target.WY).RouteTo(target)!;
                kinds[r.Kind] = kinds.GetValueOrDefault(r.Kind) + 1;
                Assert.Contains(r.Mark, all);
                Assert.NotEqual((target.WX, target.WY), (r.Mark.WX, r.Mark.WY));
                int dx = target.WX - r.Mark.WX, dy = target.WY - r.Mark.WY;
                switch (r.Kind)
                {
                    case WayKind.Road:
                        // 照說的方向真的有路通出去
                        var way = Roads.Ways.Single(w => GameState.Compass(w.DX, w.DY) == r.Dir);
                        Assert.True(zm.Roads.At(r.Mark.WX, r.Mark.WY).HasFlag(way.Side));
                        Assert.True(zm.Roads.HasRoad(target.WX, target.WY));
                        break;
                    case WayKind.River:
                        Assert.Equal(TerrainFeatures.River, zm.TerrainAt(target.WX, target.WY));
                        Assert.Equal(TerrainFeatures.River, zm.TerrainAt(r.Mark.WX, r.Mark.WY));
                        break;
                    case WayKind.Direction:
                        Assert.True(dx == 0 || dy == 0);
                        Assert.Equal(GameState.Compass(dx, dy), r.Dir);
                        Assert.InRange(Math.Max(1, r.Mark.Far(target) / 3), r.Min, r.Max);
                        break;
                    case WayKind.Beside:
                        Assert.InRange(Math.Max(Math.Abs(dx), Math.Abs(dy)), 1, 1);
                        break;
                    default:
                        Assert.InRange((Math.Max(Math.Abs(dx), Math.Abs(dy)) + 2) / 3, 1, r.Max);
                        break;
                }
            }
        }
        Assert.True(kinds.GetValueOrDefault(WayKind.Road) > 0 && kinds.GetValueOrDefault(WayKind.Direction) > 0);
    }

    [Fact]
    public void 旁邊有別的地方就說在旁邊_完全沒有同一行的才說不遠()
    {
        var zm = new ZoneManager(2);
        var target = Landmarks.AllOf(zm).First(s => !zm.Roads.HasRoad(s.WX, s.WY) && zm.TerrainAt(s.WX, s.WY) != TerrainFeatures.River);
        // 路與河走不通、旁邊沒有：不是方向就是附近
        for (var seed = 0; seed < 40; seed++) Assert.Contains(Of(zm, seed: seed).RouteTo(target)!.Kind, new[] { WayKind.Direction, WayKind.Beside, WayKind.Within });
    }

    [Fact]
    public void 找地點約三分之一_目的地的階級不超過二_問幾次都一樣()
    {
        var kinds = new List<QuestKind?>();
        for (var seed = 0; seed < 3; seed++)
        {
            var g = new GameState(seed);
            for (var done = 0; done < 60; done++)
            {
                g.Offers.Clear();
                var q = g.OfferQuest();
                kinds.Add(q?.Kind);
                g.Quests.Add(new Quest { GiverZone = g.Zone.Id, TurnedIn = true });
                if (q is not { Kind: QuestKind.Site }) continue;
                var (x, y) = ZoneOf(q.Target);
                Assert.InRange(g.World.SurfaceTierAt(x, y), 1, 2);
                Assert.False(g.Knows(Site.Parse(q.SiteId)));
                g.Quests.RemoveAt(g.Quests.Count - 1);
                var before = g.KnownVillages.ToList();
                g.KnownVillages.UnionWith(g.World.Villages.Select(v => $"{v.x}.{v.y}"));
                Assert.Equal((q.Text, q.Target), (g.OfferQuest()!.Text, g.OfferQuest()!.Target));
                g.KnownVillages.IntersectWith(before);
                g.Quests.Add(new Quest { GiverZone = g.Zone.Id, TurnedIn = true });
            }
        }
        Assert.InRange(kinds.Count(k => k == QuestKind.Site), 42, 78);
    }

    [Fact]
    public void 接下標出地標不標目的地_聽說不算_到了才算_存讀檔後照樣做得完()
    {
        var g = SiteGame();
        var home = (g.Zone.WX, g.Zone.WY);
        var c = new Conversation(g, Giver(g));
        c.Options.Single(o => o.Label == You("you.help")).Do();
        var q = g.OfferQuest()!;
        Assert.Contains(q.TargetName, c.Text);
        Assert.EndsWith($"回開局村告訴{Person.Of(Giver(g)).Name}（{Giver(g).Name}）。", q.Text);
        c.Options.Single(o => o.Label == You("you.site.why")).Do();
        c.Options.Single(o => o.Label == You("you.accept")).Do();
        Assert.Same(q, g.CurrentQuest);
        Assert.DoesNotContain(q, g.Offers);
        Assert.True(g.Knows(q.Route!.Mark));
        var site = Site.Parse(q.SiteId);
        Assert.False(g.Knows(site));
        g.RefreshWorldMap();
        var (tx, ty) = ZoneOf(q.Target);
        Assert.NotEqual("!", g.World.WorldMap.ObjectsAt(tx / 3, ty / 3).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!.RenderString);
        Assert.Equal("還沒找到", q.Status);

        // 聽說在哪裡還不算
        (site.Kind switch { Site.Village => g.KnownVillages, Site.Lair => g.KnownLairs, _ => g.KnownRuins }).Add($"{tx}.{ty}");
        TestData.Travel(g, home.WX + 1, home.WY);
        Assert.False(q.Ready);

        var path = Path.Combine(Path.GetTempPath(), $"fe-site-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var again = back.Quests.Single();
            Assert.Equal((q.Title, q.Text, q.Target, q.SiteId, q.Route, q.Story), (again.Title, again.Text, again.Target, again.SiteId, again.Route, again.Story));
            back.GoTo(tx, ty);
            Assert.True(again.Ready);
            Assert.Contains(back.Log, l => l == $"你找到了{q.TargetName}。任務「{q.Title}」：可以回報。");
            back.GoTo(home.WX, home.WY);
            var talk = new Conversation(back, Giver(back));
            var done = talk.Options.Single(o => o.Act == TalkAct.Reward);
            Assert.Equal(You("you.done.site", ("place", q.TargetName)), done.Label);
            done.Do();
            Assert.Equal(3, back.RewardsOf(again).Count);
            Assert.NotEqual("", back.TurnInQuest(talk.Finishing!, 1));
            var deed = Assert.Single(back.Deeds, d => d.Kind == DeedKind.Site);
            Assert.Equal(q.TargetName, deed.Place);
            Assert.Contains(back.Chronicle(), e => e.Text.EndsWith($"找到了{q.TargetName}。"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 開過口還沒接的跟著存檔_之後知道在哪就直接講_不用跑一趟()
    {
        var g = SiteGame(1);
        var q = g.OfferQuest()!;
        var path = Path.Combine(Path.GetTempPath(), $"fe-offer-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var (tx, ty) = ZoneOf(q.Target);
            back.KnownVillages.Add($"{tx}.{ty}");
            back.KnownLairs.Add($"{tx}.{ty}");
            back.KnownRuins.Add($"{tx}.{ty}");
            Assert.Equal(q.SiteId, back.OfferQuest()!.SiteId);
            var c = new Conversation(back, Giver(back));
            c.Options.Single(o => o.Label == You("you.help")).Do();
            Assert.DoesNotContain(c.Options, o => o.Label == You("you.accept"));
            var known = c.Options.Single(o => o.Label == You("you.site.known"));
            Assert.Equal(TalkAct.Reward, known.Act);
            known.Do();
            Assert.True(back.CurrentQuest!.Ready);
            Assert.Same(back.CurrentQuest, c.Finishing);
        }
        finally { File.Delete(path); }
    }

    // 第 41 版的存檔：沒有 SiteOffers，任務也沒有找地點的欄位，讀進來照樣做得完、給得出新的
    [Fact]
    public void 舊存檔讀得進來()
    {
        var g = SiteGame();
        g.Offers.Clear();
        g.Quests.Add(new Quest { Id = 1, GiverZone = g.Zone.Id, Kind = QuestKind.Slay, Target = "Wolf", TargetName = "狼", Title = "打倒狼", Need = 2, Progress = 1 });
        var path = Path.Combine(Path.GetTempPath(), $"fe-v41-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 41;
            root.Remove("Offers");
            foreach (var name in new[] { "SiteId", "Route", "Story" }) root["Quests"]![0]!.AsObject().Remove(name);
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!;
            Assert.Equal((1, "打倒狼", ""), (back.CurrentQuest!.Progress, back.CurrentQuest.Title, back.CurrentQuest.SiteId));
            Assert.Empty(back.Offers);
            back.Quests.Clear();
            Assert.Equal(QuestKind.Site, back.OfferQuest()!.Kind);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 找過的不再叫人找()
    {
        var tested = 0;
        for (var i = 0; i < 2; i++)
        {
            var g = SiteGame(i);
            for (var n = 0; n < 30; n++)
            {
                var q = TestData.AnyQuest(g);
                Assert.Equal(g.Quests.Count + 1, q.Id);
                if (q.Kind == QuestKind.Site)
                {
                    Assert.DoesNotContain(g.Quests, o => o.Target == q.Target);
                    tested++;
                }
                g.Quests.Add(q);
                g.Offers.Remove(q);
                (q.Progress, q.TurnedIn) = (q.Need, true);
            }
        }
        Assert.True(tested > 10);
    }

    // 每一種指路、每一種來由，託的人都說得出來，沒有漏代入的字
    [Fact]
    public void 說得出每一種指路()
    {
        var g = SiteGame();
        var q = g.OfferQuest()!;
        var texts = new HashSet<string>();
        foreach (var kind in Enum.GetValues<WayKind>())
            foreach (var story in new[] { "travelers", "records" })
            {
                (q.Route, q.Story) = (q.Route! with { Kind = kind, Dir = "東", Min = 1, Max = 3 }, story);
                var c = new Conversation(g, Giver(g));
                c.Options.Single(o => o.Label == You("you.help")).Do();
                Assert.DoesNotMatch(@"[{}]", c.Text);
                texts.Add(c.Text);
            }
        Assert.Equal(10, texts.Count);
    }
}
