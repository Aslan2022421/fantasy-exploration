using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 據點（Lairs、LairBuilder、GameState.Lairs）：數量與位置、主人、每一層、勢力、查看、村民、世界地圖、存檔
public class LairTests
{
    public LairTests() => TestData.Load();

    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "fe-lair-tests");

    private static List<GameObject> Members(Zone z, Lair l) => z.Creatures.Where(o => o.Tags.GetValueOrDefault(LairBuilder.Tag) == l.Id).ToList();

    private static Zone Level(ZoneManager zm, Lair l, int z) => zm.GetZone(l.WX, l.WY, z);

    private static void KillAll(ZoneManager zm, Lair lair)
    {
        for (var z = Zone.SurfaceZ; z <= lair.Bottom; z++)
            foreach (var o in Members(Level(zm, lair, z), lair)) o.Zone!.Remove(o);
    }

    // ---- 擺在哪、誰當主人 ----

    [Fact]
    public void 有125處_不在村莊與開局村那一格_路與河的起點優先_同一個種子一樣()
    {
        for (var seed = 0; seed < 8; seed++)
        {
            var zm = new ZoneManager(seed);
            var all = zm.Lairs.All.ToList();
            Assert.Equal(125, all.Count);
            Assert.All(all, l => Assert.False(zm.IsVillage(l.WX, l.WY) || (l.WX / 3, l.WY / 3) == (40, 12)));
            // 各國麻煩的那群怪物不看地形（CardEffectTests）
            var sites = zm.Cards!.Nations.Where(c => c.Foe != "").Select(c => c.Site).ToHashSet();
            Assert.All(all.Where(l => !sites.Contains((l.WX, l.WY))), l => Assert.Contains(l.Owner, Lairs.OwnersIn(zm.TerrainAt(l.WX, l.WY))));
            foreach (var p in zm.Roads.Ends.Concat(zm.RiverSources))
                if (!zm.IsVillage(p.x, p.y) && zm.TerrainAt(p.x, p.y) != TerrainFeatures.Lake && Lairs.OwnersIn(zm.TerrainAt(p.x, p.y)).Count > 0) Assert.NotNull(zm.Lairs.At(p.x, p.y));
            Assert.Equal(all.Select(l => (l.Id, l.Owner, l.Total)), new ZoneManager(seed).Lairs.All.Select(l => (l.Id, l.Owner, l.Total)));
        }
    }

    [Theory]
    [InlineData("WorldGrassland", "Wolf,Goblin")]
    [InlineData("WorldMountains", "BrownBear,Orc,HillGiant,Goblin")]
    [InlineData("WorldGreatLake", "Hydra")]
    [InlineData("WorldRiver", "Croc")]
    [InlineData("WorldFungalForest", "")]
    [InlineData("WorldReedMarsh", "")]
    [InlineData("WorldDeepJungle", "BlackPanther,Treant")]
    public void 主人是那個地形裡敵視人又會走動的(string land, string owners) =>
        Assert.Equal(owners.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(), Lairs.OwnersIn(land).Order());

    [Fact]
    public void 往下一到三層_每層七到十群_獨居的沒有手下也沒有勢力()
    {
        var all = Enumerable.Range(0, 6).SelectMany(s => new ZoneManager(s).Lairs.All).ToList();
        Assert.Equal(new[] { 1, 2, 3 }, all.Select(l => l.Below.Count).Distinct().Order());
        Assert.All(all, l => Assert.Equal(l.Owner is "Hydra" or "HillGiant", l.Solitary));
        Assert.All(all.Where(l => l.Solitary), l => Assert.Equal((1, ""), (l.Total, l.Strength)));
        Assert.All(all.Where(l => !l.Solitary), l =>
        {
            Assert.All(l.Below, level => { Assert.InRange(level.Count, 7, 10); Assert.All(level, n => Assert.InRange(n, 0, 7)); });
            Assert.InRange(l.Outside, 1, 7);
        });
        // 五段都有，沒有哪一段佔了一半以上
        var strengths = all.Where(l => !l.Solitary).GroupBy(l => l.Strength).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(5, strengths.Count);
        Assert.All(strengths.Values, n => Assert.InRange(n, all.Count / 20, all.Count / 2));
    }

    [Theory]
    [InlineData(17, "殘存")]
    [InlineData(5, "殘存")]
    [InlineData(35, "衰退")]
    [InlineData(60, "穩定")]
    [InlineData(80, "壯大")]
    [InlineData(95, "氾濫")]
    [InlineData(140, "氾濫")]
    public void 勢力照總隻數落在哪一段(int total, string strength) =>
        Assert.Equal(strength, new Lair(0, 0, "Orc", false, 0, new[] { new[] { total - 1 } }).Strength);

    // ---- 每一層 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地面只有洞口與外面一群_往下每層是同類_最底層有主人與一個寶箱_一路走得到()
    {
        var zm = new ZoneManager(2);
        foreach (var lair in zm.Lairs.All.Where((l, i) => i % 6 == 0 || l.Solitary).ToList())
        {
            var top = Level(zm, lair, Zone.SurfaceZ);
            var mouth = Assert.Single(top.AllObjects(), o => o.HasTag("Stairs"));
            Assert.Equal((LairBuilder.Mouth, "洞口"), (mouth.Blueprint, mouth.Name));
            Assert.Equal(zm.StairsDownPosition(lair.WX, lair.WY, Zone.SurfaceZ), (mouth.X, mouth.Y));
            Assert.DoesNotContain(top.ObjectsAt(mouth.X, mouth.Y), o => o.IsWater);
            var reach = ZoneBuilder.Reachable(top, mouth.X, mouth.Y);
            Assert.True(Enumerable.Range(0, Zone.Width).Any(x => reach[x, 0]) && Enumerable.Range(0, Zone.Height).Any(y => reach[0, y]));
            var outside = Members(top, lair);
            Assert.Equal(lair.Outside, outside.Count);
            Assert.All(outside, o => Assert.True(reach[o.X, o.Y]));

            var at = (mouth.X, mouth.Y);
            for (var z = Zone.SurfaceZ + 1; z <= lair.Bottom; z++)
            {
                var level = Level(zm, lair, z);
                var open = ZoneBuilder.Reachable(level, at.X, at.Y);
                Assert.Contains(level.ObjectsAt(at.X, at.Y), o => o.HasPart<StairsUp>());
                Assert.All(level.Creatures, o => Assert.Equal(lair.Owner, o.Blueprint));
                Assert.InRange(Members(level, lair).Count, 0, lair.Below[z - 11].Sum() + 1);
                var bottom = z == lair.Bottom;
                var chests = level.AllObjects().Where(o => o.HasTag("Chest")).ToList();
                Assert.Equal(bottom ? 1 : 0, chests.Count);
                Assert.Equal(bottom ? 1 : 0, level.Creatures.Count(o => o.HasTag(LairBuilder.OwnerTag)));
                if (bottom)
                {
                    Assert.True(open[chests[0].X, chests[0].Y]);
                    Assert.True(level.Creatures.Where(o => o.HasTag(LairBuilder.OwnerTag)).All(o => open[o.X, o.Y]));
                    continue;
                }
                var down = Assert.Single(level.AllObjects(), o => o.HasPart<StairsDown>());
                Assert.True(open[down.X, down.Y]);
                at = (down.X, down.Y);
            }
        }
    }

    [Fact]
    public void 最底層的洞穴很小時_主人與寶箱還是放得下()
    {
        // 種子 2 的舊世界這一處，上下樓梯緊鄰，走得到的只有二十幾格
        var zm = CardEffectTests.Old(2);
        var lair = zm.Lairs.At(227, 42)!;
        var bottom = Level(zm, lair, lair.Bottom);
        Assert.Single(bottom.Creatures, o => o.HasTag(LairBuilder.OwnerTag));
        Assert.Single(bottom.AllObjects(), o => o.HasTag("Chest"));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 九頭蛇的洞口在湖邊的區_是乾的()
    {
        var found = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var lair in zm.Lairs.All.Where(l => l.Owner == "Hydra"))
            {
                found++;
                Assert.Contains(Roads.Ways, w => ZoneManager.Exists(lair.WX + w.DX, lair.WY + w.DY, 10) && zm.TerrainAt(lair.WX + w.DX, lair.WY + w.DY) != TerrainFeatures.Lake);
                var zone = Level(zm, lair, Zone.SurfaceZ);
                var mouth = zone.AllObjects().Single(o => o.HasPart<LairMouth>());
                Assert.DoesNotContain(zone.ObjectsAt(mouth.X, mouth.Y), o => o.IsWater);
                Assert.Contains(zone.AllObjects(), o => o.Blueprint == SurfaceShapes.Deep);
            }
        }
        Assert.True(found > 0);
    }

    [Fact]
    public void 上下樓梯在同一格時兩個方向都走得了()
    {
        var g = new GameState(5);
        g.Zone.Add(GameObjectFactory.Create("StairsUp"), g.Player.X, g.Player.Y);
        g.Zone.Add(GameObjectFactory.Create("StairsDown"), g.Player.X, g.Player.Y);
        Assert.True(g.Climb(down: true));
        Assert.Equal(11, g.Zone.Z);
    }

    // ---- 查看、清掉 ----

    [Fact]
    public void 查看洞口寫誰的據點與勢力_獨居的不寫_清掉之後寫沒有怪物了()
    {
        var g = new GameState(2);
        var pack = g.World.Lairs.All.First(l => !l.Solitary && l.Below.Count == 1);
        var alone = g.World.Lairs.All.First(l => l.Solitary);
        string Text(Lair l) => Level(g.World, l, Zone.SurfaceZ).AllObjects().Single(o => o.HasPart<LairMouth>()).Description;
        Assert.Equal($"{GameObjectFactory.NameOf(pack.Owner)}的據點，{pack.Strength}", Text(pack));
        Assert.Equal($"{GameObjectFactory.NameOf(alone.Owner)}的據點", Text(alone));

        // 只清了外面那一群還不算
        foreach (var o in Members(Level(g.World, pack, Zone.SurfaceZ), pack)) o.Zone!.Remove(o);
        Assert.False(g.IsCleared(pack));
        KillAll(g.World, pack);
        Assert.True(g.IsCleared(pack));
        Assert.Equal($"{GameObjectFactory.NameOf(pack.Owner)}的據點，已經沒有怪物了", Text(pack));
    }

    // ---- 村民 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 村民知道附近最近的據點_講過就標在地圖上_沒有就沒有()
    {
        int told = 0, calm = 0;
        for (var seed = 0; seed < 6; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Take(8))
            {
                g.GoTo(v.x, v.y);
                var near = g.World.Lairs.All.Where(l => Math.Max(Math.Abs(l.WX - v.x), Math.Abs(l.WY - v.y)) <= 4).ToList();
                var lair = g.NearbyLair();
                if (near.Count == 0)
                {
                    calm++;
                    Assert.Null(lair);
                    continue;
                }
                told++;
                Assert.Equal(near.Min(l => Math.Max(Math.Abs(l.WX - v.x), Math.Abs(l.WY - v.y))), Math.Max(Math.Abs(lair!.WX - v.x), Math.Abs(lair.WY - v.y)));
                g.HearOf(lair);
                Assert.Contains(lair.Id, g.KnownLairs);
                KillAll(g.World, lair);
                Assert.True(g.IsCleared(lair));
            }
        }
        Assert.True(told > 0 && calm > 0);
    }

    // ---- 世界地圖 ----

    [Fact]
    public void 知道的據點標在世界地圖上_不知道的不標()
    {
        var g = new GameState(5);
        var cells = g.World.Villages.Select(v => (v.x / 3, v.y / 3)).ToHashSet();
        var lairs = g.World.Lairs.All.Where(l => !cells.Contains((l.WX / 3, l.WY / 3))).ToList();
        g.KnownLairs.Add(lairs[0].Id);
        Assert.True(g.EnterWorldMap());
        Render At(Lair l) => g.Zone.ObjectsAt(l.WX / 3, l.WY / 3).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!;
        Assert.Equal(("•", DfColor.Red, GameState.LairName(lairs[0])), (At(lairs[0]).RenderString, At(lairs[0]).Color, At(lairs[0]).DisplayName));
        Assert.All(lairs.Skip(1).Where(l => (l.WX / 3, l.WY / 3) != (lairs[0].WX / 3, lairs[0].WY / 3)), l => Assert.NotEqual("•", At(l).RenderString));
        g.World.GetZone(lairs[0].WX, lairs[0].WY, Zone.SurfaceZ);
        g.RefreshWorldMap();
        Assert.Equal(DfColor.LightRed, At(lairs[0]).Color);
    }

    [Fact]
    public void 路過據點約一成機率發現_去了就到那一區_知道的不再問()
    {
        var g = new GameState(5) { CanGetLost = false };
        TestData.NeverThirsty(g);
        var villages = g.World.Villages.Select(v => (v.x / 3, v.y / 3)).ToHashSet();
        var lair = g.World.Lairs.All.First(l => !villages.Contains((l.WX / 3, l.WY / 3)) && l.WX / 3 > 0 && g.World.Lairs.All.Count(o => (o.WX / 3, o.WY / 3) == (l.WX / 3, l.WY / 3)) == 1);
        Assert.True(g.EnterWorldMap());
        void Pass()
        {
            g.Zone.Remove(g.Player);
            g.Zone.Add(g.Player, lair.WX / 3 - 1, lair.WY / 3);
            g.PlayerStep(1, 0);
        }
        var found = 0;
        for (var i = 0; i < 600; i++)
        {
            Pass();
            if (g.Discovery == null) continue;
            found++;
            g.AnswerDiscovery(false);
        }
        Assert.InRange(found / 600.0, 0.06, 0.14);
        while (g.Discovery == null) Pass();
        g.AnswerDiscovery(true);
        Assert.Equal((lair.WX, lair.WY), (g.Zone.WX, g.Zone.WY));
        Assert.True(g.KnowsLair(lair.WX, lair.WY));
    }

    // ---- 存檔 ----

    [Fact]
    public void 存檔讀回來_清掉的還是清掉_開過的寶箱還是空的_聽說的還記得()
    {
        Directory.CreateDirectory(Dir);
        var path = Path.Combine(Dir, "cleared.json");
        var g = new GameState(2);
        var lair = g.World.Lairs.All.First(l => !l.Solitary && l.Below.Count == 1);
        var other = g.World.Lairs.All.First(l => l != lair);
        KillAll(g.World, lair);
        Level(g.World, lair, lair.Bottom).AllObjects().Single(o => o.HasTag("Chest")).GetPart<Inventory>()!.Objects.Clear();
        g.KnownLairs.Add(other.Id);
        SaveGame.Save(g, path);
        var back = SaveGame.Load(path)!;
        Assert.Equal(125, back.World.Lairs.All.Count);
        Assert.True(back.IsCleared(back.World.Lairs.At(lair.WX, lair.WY)!));
        Assert.Empty(Level(back.World, lair, lair.Bottom).AllObjects().Single(o => o.HasTag("Chest")).GetPart<Inventory>()!.Objects);
        Assert.True(back.KnowsLair(other.WX, other.WY));
        Assert.Equal(Members(Level(g.World, other, 10), other).Count, Members(Level(back.World, other, 10), other).Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void 舊存檔_去過的區保持原樣_那裡沒有據點_其他照放(int levelsDown)
    {
        Directory.CreateDirectory(Dir);
        var path = Path.Combine(Dir, $"old{levelsDown}.json");
        var g = new GameState(4);
        // 舊存檔的世界沒有開局前填的空格，據點照舊的位置
        var lair = CardEffectTests.Old(4).Lairs.All.First();
        // 那時候還沒有據點與路：把那一區換成舊版會生成的樣子（只有地面）
        var zone = new Zone { WX = lair.WX, WY = lair.WY, Z = Zone.SurfaceZ + levelsDown, Name = "以前去過" };
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) zone.Add(GameObjectFactory.Create("Dirt"), x, y);
        g.World.Restore(zone);
        SaveGame.Save(g, path);
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json["FormatVersion"] = 30;
        json.Remove("LostLairs");
        json.Remove("KnownLairs");
        File.WriteAllText(path, json.ToJsonString());

        void Check(GameState back)
        {
            Assert.Null(back.World.Lairs.At(lair.WX, lair.WY));
            Assert.Equal(124, back.World.Lairs.All.Count);
            var there = back.World.Zones[zone.Id];
            Assert.Equal("以前去過", there.Name);
            Assert.All(there.AllObjects(), o => Assert.Equal("Dirt", o.Blueprint));
        }
        var back = SaveGame.Load(path)!;
        Check(back);
        // 沒有據點的那一處，地表照平常的規則生成，不會冒出洞口
        if (levelsDown == 1) Assert.DoesNotContain(back.World.GetZone(lair.WX, lair.WY, Zone.SurfaceZ).AllObjects(), o => o.HasPart<LairMouth>());
        // 之後新去過的據點照樣在；再存一次也記得哪一處沒有
        var next = back.World.Lairs.All.First();
        back.World.GetZone(next.WX, next.WY, Zone.SurfaceZ);
        SaveGame.Save(back, path);
        var again = SaveGame.Load(path)!;
        Check(again);
        Assert.NotNull(again.World.Lairs.At(next.WX, next.WY));
    }
}
