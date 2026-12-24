using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 遺跡與史事（Ruins、RuinHistory、GameState.Ruins）：擺在哪、年份、句子、村民、世界地圖、日誌、存檔
public class RuinTests
{
    public RuinTests() => TestData.Load();

    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "fe-ruin-tests");

    private static int Cells(Ruin r, int wx, int wy) => Math.Max(Math.Abs(r.WX / 3 - wx / 3), Math.Abs(r.WY / 3 - wy / 3));

    [Fact]
    public void 第一到八階各一座_在那一階的地形_第一階離開局村三到八格_不跟別的地方撞在一起()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var zm = new ZoneManager(seed);
            var all = zm.Ruins.All.ToList();
            Assert.Equal(Enumerable.Range(1, 8), all.Select(r => r.Tier).Order());
            Assert.All(all, r =>
            {
                Assert.Equal(r.Tier, zm.SurfaceTierAt(r.WX, r.WY));
                Assert.Null(zm.Lairs.At(r.WX, r.WY));
                Assert.False(zm.IsVillage(r.WX, r.WY) || zm.Roads.HasRoad(r.WX, r.WY));
                Assert.InRange(r.Below.Count, 4, 7);
                Assert.All(r.Below, level => Assert.InRange(level.Sum(), 0, Ruins.MostOccupants));
                Assert.Contains(r.Enemy, Ruins.Enemies(r.Fate, r.Tier, zm.TerrainAt(r.WX, r.WY)));
                // 遺物的底：同階，第 6 階起用精金
                Assert.Equal(Math.Min(r.Tier, 5).ToString(), GameObjectFactory.Get(r.Relic).Tags["Tier"]);
            });
            Assert.InRange(Cells(all.Single(r => r.Tier == 1), zm.Villages[0].x, zm.Villages[0].y), 3, 8);
            Assert.Equal(8, all.Select(r => r.Name).Distinct().Count());
            Assert.InRange(zm.Ruins.Kingdoms.Count, 2, 3);
            Assert.Equal(zm.Ruins.Kingdoms.Select(k => k.Name).Order(), all.Select(r => r.Kingdom.Name).Distinct().Order());
            // 六種地方、四種毀法都盡量用到
            Assert.InRange(all.Select(r => r.Kind).Distinct().Count(), 5, 6);
            Assert.InRange(all.Select(r => r.Fate).Distinct().Count(), 3, 4);
            Assert.Equal(all.Select(r => (r.Id, r.Name, r.Relic)), new ZoneManager(seed).Ruins.All.Select(r => (r.Id, r.Name, r.Relic)));
        }
    }

    [Fact]
    public void 年份前後合理_首都跟古國同一年建立與滅亡_句子不用他她_人名不重複()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var ruins = new ZoneManager(seed).Ruins;
            Assert.All(ruins.All, r =>
            {
                var k = r.Kingdom;
                Assert.True(k.Founded < k.Peak && k.Peak < k.Fallen && k.Fallen < Calendar.FirstYear);
                Assert.True(k.Founded <= r.Founded && r.Founded < r.Famed && r.Famed < r.Destroyed && r.Destroyed < Calendar.FirstYear);
                Assert.Equal(4, r.Facts.Count);
                Assert.Contains(r.RelicName, r.Facts[Ruin.FamedFact].Text);
                Assert.Contains(r.EnemyName, r.Facts[r.Fate == RuinFate.Abandoned ? Ruin.NowFact : Ruin.DestroyedFact].Text);
                if (r.Capital)
                {
                    Assert.Equal((k.Founded, k.Fallen), (r.Founded, r.Destroyed));
                    Assert.Contains(r.Name, k.Facts[2].Text);
                }
            });
            Assert.All(ruins.All.Where(r => r.Fate == RuinFate.Abandoned), r => Assert.True(r.Destroyed > r.Kingdom.Fallen));
            Assert.All(ruins.Facts, f => Assert.DoesNotContain(f.Text, c => c is '他' or '她'));
            Assert.Equal(ruins.Facts.Count, ruins.Facts.Select(f => f.Id).Distinct().Count());
        }
    }

    [Fact]
    public void 往下一路有樓梯_每一層都是遺跡的階級與名字()
    {
        var zm = new ZoneManager(3);
        foreach (var r in zm.Ruins.All)
            for (var z = Zone.SurfaceZ; z <= r.Bottom; z++)
            {
                if (z < r.Bottom) Assert.True(zm.HasStairsDown(r.WX, r.WY, z));
                var level = zm.GetZone(r.WX, r.WY, z);
                Assert.Equal((r.Tier, r.Name), (level.Tier, level.Name));
            }
    }

    // ---- 村民、日誌 ----

    [Fact]
    public void 開局村的人一定講得出一座遺跡_只講一段_同一村問幾次都一樣_記進日誌與地圖()
    {
        var destroyed = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var g = new GameState(seed);
            var says = g.RuinGossip();
            var ruin = g.World.Ruins.All.Single(r => g.KnownRuins.Contains(r.Id));
            Assert.Contains(ruin.Name, says);
            var fact = Assert.Single(ruin.Facts, f => g.KnownFacts.Contains(f.Id));
            Assert.Contains(fact.Text, says);
            Assert.Contains($"你在日誌的「史事」記下{ruin.Name}的一段往事。", g.Log);
            Assert.Equal(says, g.RuinGossip());
            Assert.Single(g.KnownFacts);
            if (fact == ruin.Facts[Ruin.DestroyedFact]) destroyed++;
            else Assert.Same(ruin.Facts[Ruin.FoundedFact], fact);
        }
        Assert.InRange(destroyed, 10, 19);
    }

    [Fact]
    public void 太遠的村子沒聽說過()
    {
        var g = new GameState(1);
        var far = g.World.Villages.First(v => g.World.Ruins.All.All(r => Cells(r, v.x, v.y) > GameState.RuinGossipCells));
        g.GoTo(far.x, far.y);
        Assert.Equal("這附近沒聽說過什麼古老的地方。", g.RuinGossip());
        Assert.Empty(g.KnownRuins);
    }

    [Fact]
    public void 史事照遺跡分組_照先後_只列知道的()
    {
        var g = new GameState(1);
        var (a, b) = (g.World.Ruins.All.First(), g.World.Ruins.All.Last());
        Assert.Empty(g.KnownHistory);
        foreach (var f in new[] { a.Facts[3], b.Facts[1], a.Facts[0], a.Kingdom.Facts[2] }) Assert.True(g.Learn(f));
        Assert.False(g.Learn(a.Facts[0]));
        var pages = g.KnownHistory.ToDictionary(p => p.Group, p => p.Facts);
        Assert.Equal(new[] { a.Facts[0], a.Facts[3] }, pages[a.Name]);
        Assert.Equal(new[] { b.Facts[1] }, pages[b.Name]);
        Assert.Equal(new[] { a.Kingdom.Facts[2] }, pages[a.Kingdom.Name]);
    }

    // ---- 世界地圖 ----

    [Fact]
    public void 知道的標在世界地圖上_路過會發現_走進去就知道()
    {
        var g = new GameState(5) { CanGetLost = false };
        TestData.NeverThirsty(g);
        var ruin = g.World.Ruins.All.First(r => r.WX / 3 > 0 && !g.World.Lairs.All.Any(l => (l.WX / 3, l.WY / 3) == (r.WX / 3, r.WY / 3)));
        Assert.True(g.EnterWorldMap());
        Render At() => g.World.WorldMap.ObjectsAt(ruin.WX / 3, ruin.WY / 3).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!;
        Assert.NotEqual("☼", At().RenderString);
        g.KnownRuins.Add(ruin.Id);
        g.RefreshWorldMap();
        Assert.Equal(("☼", DfColor.LightMagenta, ruin.Name), (At().RenderString, At().Color, At().DisplayName));
        g.KnownRuins.Clear();
        while (g.Discovery == null)
        {
            g.Zone.Remove(g.Player);
            g.Zone.Add(g.Player, ruin.WX / 3 - 1, ruin.WY / 3);
            g.PlayerStep(1, 0);
        }
        Assert.Equal((ruin.WX, ruin.WY), g.Discovery);
        g.AnswerDiscovery(true);
        Assert.True(g.KnowsRuin(ruin.WX, ruin.WY));
        Assert.Contains($"你發現了{ruin.Name}的遺跡。", g.Log);
        g.RefreshWorldMap();
        Assert.Equal(("☼", DfColor.White, ruin.Name), (At().RenderString, At().Color, At().DisplayName));
    }

    // ---- 存檔 ----

    [Fact]
    public void 存檔讀回來_知道的遺跡與史事還在()
    {
        Directory.CreateDirectory(Dir);
        var path = Path.Combine(Dir, "facts.json");
        var g = new GameState(2);
        g.RuinGossip();
        var ruin = g.World.Ruins.All.Last();
        g.Learn(ruin.Facts[1]);
        g.World.GetZone(ruin.WX, ruin.WY, ruin.Bottom);
        SaveGame.Save(g, path);
        var back = SaveGame.Load(path)!;
        Assert.Equal(g.KnownRuins, back.KnownRuins);
        Assert.Equal(g.KnownFacts.Order(), back.KnownFacts.Order());
        Assert.Equal(8, back.World.Ruins.All.Count);
        Assert.Equal(ruin.Tier, back.World.GetZone(ruin.WX, ruin.WY, ruin.Bottom).Tier);
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(2, 30)]
    [InlineData(1, 32)]
    public void 舊存檔_去過的區保持原樣_那裡沒有遺跡_其他照放_據點的位置不變(int levelsDown, int version)
    {
        Directory.CreateDirectory(Dir);
        var path = Path.Combine(Dir, $"old{levelsDown}.json");
        var g = new GameState(4);
        var ruin = g.World.Ruins.All.First();
        var zone = new Zone { WX = ruin.WX, WY = ruin.WY, Z = Zone.SurfaceZ + levelsDown, Name = "以前去過" };
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) zone.Add(GameObjectFactory.Create("Dirt"), x, y);
        g.World.Restore(zone);
        // 也有一處拿掉的據點：拿掉之後遺跡還是排在同樣的地方
        var lair = g.World.Lairs.All.First();
        g.World.GetZone(lair.WX, lair.WY, Zone.SurfaceZ);
        SaveGame.Save(g, path);
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json["FormatVersion"] = version;
        foreach (var name in new[] { "LostRuins", "KnownRuins", "KnownFacts", "LostLairs", "KnownLairs" }) json.Remove(name);
        File.WriteAllText(path, json.ToJsonString());

        void Check(GameState back)
        {
            Assert.Null(back.World.Ruins.At(ruin.WX, ruin.WY));
            Assert.Null(back.World.Lairs.At(lair.WX, lair.WY));
            Assert.Equal(g.World.Ruins.All.Skip(1).Select(r => (r.Id, r.Name)), back.World.Ruins.All.Select(r => (r.Id, r.Name)));
            Assert.All(back.World.Zones[zone.Id].AllObjects(), o => Assert.Equal("Dirt", o.Blueprint));
            Assert.Null(back.World.Zones[zone.Id].TierOverride);
        }
        var back = SaveGame.Load(path)!;
        Check(back);
        SaveGame.Save(back, path);
        Check(SaveGame.Load(path)!);
    }
}
