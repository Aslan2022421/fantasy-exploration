using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// F1 村莊的洞口移到村外：村莊底下沒有樓梯，相鄰 8 區裡固定一區有洞口；任務去那一區的地下第 1 層；
// 舊存檔去過的村莊維持原樣
public class VillageCaveTests
{
    public VillageCaveTests() => TestData.Load();

    private static void Teleport(GameState g, Zone zone, int x, int y)
    {
        g.Zone.Remove(g.Player);
        zone.Add(g.Player, x, y);
        typeof(GameState).GetProperty("Zone")!.SetValue(g, zone);
    }

    private static void ShowAll(Zone z)
    {
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) z.Seen[x, y] = true;
    }

    [Fact]
    public void 沒有村莊有往下的樓梯_每個村莊的洞口在村外而且走得到()
    {
        for (var seed = 0; seed < 8; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var (vx, vy) in zm.Villages)
            {
                Assert.False(zm.HasStairsDown(vx, vy, Zone.SurfaceZ), $"種子 {seed} 村莊 {vx}.{vy} 底下有樓梯");
                Assert.DoesNotContain(zm.GetZone(vx, vy, Zone.SurfaceZ).AllObjects(), o => o.HasPart<StairsDown>());
                var cave = zm.VillageCave(vx, vy);
                // R21：9 區的大聚落沒有郊外，也就沒有洞口（村長改給打倒怪物的任務）
                if (zm.SettlementAt(vx, vy) is { Zones.Count: 9 }) { Assert.Null(cave); continue; }
                Assert.NotNull(cave);
                var (cx, cy) = cave!.Value;
                Assert.True(ZoneManager.Exists(cx, cy, Zone.SurfaceZ));
                Assert.False(zm.IsVillage(cx, cy));
                Assert.Null(zm.Lairs.At(cx, cy));
                Assert.Null(zm.Ruins.At(cx, cy));
                Assert.True(Math.Max(Math.Abs(cx - vx), Math.Abs(cy - vy)) <= 2, $"種子 {seed} 洞口 {cx}.{cy} 離村莊太遠");
                var zone = zm.GetZone(cx, cy, Zone.SurfaceZ);
                var stairs = Assert.Single(zone.AllObjects(), o => o.HasPart<StairsDown>());
                var reach = ZoneBuilder.Reachable(zone, stairs.X, stairs.Y);
                var edge = Enumerable.Range(0, Zone.Width).Any(x => reach[x, 0] || reach[x, Zone.Height - 1])
                    || Enumerable.Range(0, Zone.Height).Any(y => reach[0, y] || reach[Zone.Width - 1, y]);
                Assert.True(edge, $"種子 {seed} 村莊 {vx}.{vy} 的洞口走不到邊緣");
            }
        }
    }

    [Fact]
    public void 同一個種子洞口每次都一樣()
    {
        for (var seed = 0; seed < 5; seed++)
        {
            var a = new ZoneManager(seed);
            var b = new ZoneManager(seed);
            Assert.All(a.Villages, v => Assert.Equal(a.VillageCave(v.x, v.y), b.VillageCave(v.x, v.y)));
        }
    }

    // 舊版接下的「找回東西」：東西在 target 那一層，沒有 HuntZone、Thieves
    private static (Quest q, GameObject item) OldFetch(GameState g, string target)
    {
        var q = new Quest { Id = g.Quests.Count + 1, GiverZone = g.Zone.Id, Kind = QuestKind.Fetch, Target = target, TargetName = "銅鈴", Title = "找回銅鈴", Text = "哥布林摸進村子，偷走了銅鈴。" };
        g.Quests.Add(q);
        var at = target.Split('.').Select(int.Parse).ToArray();
        var cave = g.World.GetZone(at[0], at[1], at[2]);
        var up = cave.AllObjects().Single(o => o.HasPart<StairsUp>());
        var item = GameObjectFactory.Create("QuestItem");
        item.GetPart<Render>()!.DisplayName = q.TargetName;
        item.Tags["Quest"] = q.Id.ToString();
        cave.Add(item, up.X, up.Y);
        return (q, item);
    }

    // 第 51 版以前接下、東西在村外洞裡的任務：讀檔後地圖還標在那裡，撿得到、交得了
    [Fact]
    public void 舊存檔東西在洞裡的任務_讀檔後做得完()
    {
        var g = new GameState(3);
        var village = g.Zone;
        var (cx, cy) = g.World.VillageCave(village.WX, village.WY)!.Value;
        OldFetch(g, ZoneManager.MakeId(cx, cy, Zone.SurfaceZ + 1));
        var path = Path.Combine(Path.GetTempPath(), $"fe-oldfetch-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 51;
            foreach (var name in new[] { "Thieves", "HuntZone" }) root["Quests"]![0]!.AsObject().Remove(name);
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!;
            var q = back.CurrentQuest!;
            back.RefreshWorldMap();
            var mark = back.World.WorldMap.ObjectsAt(cx / ZoneManager.ZonesPerCell, cy / ZoneManager.ZonesPerCell).Single(o => o.HasPart<TerrainTravel>());
            Assert.Equal("!", mark.GetPart<Render>()!.RenderString);
            var cave = back.World.Zones[q.Target];
            var item = cave.AllObjects().Single(o => o.Tags.GetValueOrDefault("Quest") == q.Id.ToString());
            Teleport(back, cave, item.X, item.Y);
            back.PickUp(item);
            Assert.True(q.Ready);
            Teleport(back, back.World.GetZone(village.WX, village.WY, Zone.SurfaceZ), 40, 12);
            Assert.NotEqual("", back.TurnInQuest(q));
        }
        finally { File.Delete(path); }
    }

    private static void DowngradeTo33(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        root["FormatVersion"] = 33;
        root.Remove("OldVillages");
        File.WriteAllText(path, root.ToJsonString());
    }

    // 舊存檔：村莊還沒去過，但挑中的洞口區已經去過而且沒有樓梯，樓梯就照舊在村子底下，不會變成沒有洞口
    [Fact]
    public void 舊存檔洞口區已經去過的村莊_樓梯留在村子底下()
    {
        var g = new GameState(4242);
        var (vx, vy) = g.World.Villages[^1];
        var (cx, cy) = g.World.VillageCave(vx, vy)!.Value;
        // 開局村去過，升級後不挑洞口，後面的村莊可能換區，所以周圍 8 區都當成去過
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
            {
                if ((dx, dy) == (0, 0) || !ZoneManager.Exists(vx + dx, vy + dy, Zone.SurfaceZ)) continue;
                var near = g.World.GetZone(vx + dx, vy + dy, Zone.SurfaceZ);
                foreach (var s in near.AllObjects().Where(o => o.HasPart<StairsDown>()).ToList()) near.Remove(s);
            }
        Assert.True(Math.Max(Math.Abs(cx - vx), Math.Abs(cy - vy)) == 1);
        var path = Path.Combine(Path.GetTempPath(), $"fe-visitedcave-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            DowngradeTo33(path);
            var back = SaveGame.Load(path)!;
            Assert.True(back.World.IsOldVillage(vx, vy));
            Assert.Contains(back.World.GetZone(vx, vy, Zone.SurfaceZ).AllObjects(), o => o.HasPart<StairsDown>());
            foreach (var v in back.World.Villages)
                if (back.World.VillageCave(v.x, v.y) is { } cave)
                    Assert.Contains(back.World.GetZone(cave.x, cave.y, Zone.SurfaceZ).AllObjects(), o => o.HasPart<StairsDown>());
        }
        finally { File.Delete(path); }
    }

    // 舊存檔（第 33 版）：地表已經去過的村莊樓梯還在村子底下、已經接下的任務做得完；其他村莊用村外的洞口
    [Fact]
    public void 舊存檔去過的村莊維持原樣_其他村莊用村外的洞口()
    {
        var g = Enumerable.Range(0, 90).Select(s => new GameState(s)).First();
        var village = g.Zone;
        var (vx, vy) = (village.WX, village.WY);
        // 舊版生成的村莊地表有往下的樓梯
        var (sx, sy) = g.World.StairsDownPosition(vx, vy, Zone.SurfaceZ);
        if (!village.ObjectsAt(sx, sy).Any(o => o.HasPart<StairsDown>())) village.Add(GameObjectFactory.Create("StairsDown"), sx, sy);
        var path = Path.Combine(Path.GetTempPath(), $"fe-oldvillage-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            DowngradeTo33(path);
            var back = SaveGame.Load(path)!;
            Assert.True(back.World.IsOldVillage(vx, vy));
            Assert.True(back.World.HasStairsDown(vx, vy, Zone.SurfaceZ));
            Assert.Contains(back.World.GetZone(vx, vy, Zone.SurfaceZ).AllObjects(), o => o.HasPart<StairsDown>());
            // 以前接下、東西在村子底下的任務
            var (q, _) = OldFetch(back, ZoneManager.MakeId(vx, vy, Zone.SurfaceZ + 1));
            // 其他村莊沒有舊樓梯，洞口在村外
            var (wx, wy) = back.World.Villages[1];
            Assert.False(back.World.IsOldVillage(wx, wy));
            Assert.False(back.World.HasStairsDown(wx, wy, Zone.SurfaceZ));
            var cave = back.World.VillageCave(wx, wy);
            Assert.NotNull(cave);
            Assert.NotEqual((wx, wy), cave!.Value);
            Assert.True(back.World.HasStairsDown(cave.Value.x, cave.Value.y, Zone.SurfaceZ));
            // 接著存檔再當成舊存檔讀一次：已經接下的任務照樣做得完
            SaveGame.Save(back, path);
            DowngradeTo33(path);
            var again = SaveGame.Load(path)!;
            Assert.True(again.World.IsOldVillage(vx, vy));
            Assert.False(again.World.IsOldVillage(wx, wy));
            Assert.Null(again.World.VillageCave(vx, vy));
            var kept = again.CurrentQuest!;
            Assert.Equal(q.Target, kept.Target);
            var zone = again.World.Zones[kept.Target];
            var item = zone.AllObjects().Single(o => o.Tags.GetValueOrDefault("Quest") == kept.Id.ToString());
            ShowAll(zone);
            foreach (var c in zone.AllObjects().Where(o => o.IsCreature).ToList()) zone.Remove(c);
            Teleport(again, zone, item.X, item.Y);
            again.PickUp(item);
            Assert.True(kept.Ready);
            Teleport(again, again.World.GetZone(vx, vy, Zone.SurfaceZ), 40, 12);
            again.TurnInQuest(kept);
            Assert.True(kept.TurnedIn);
            // 再存一次（第 34 版）留住哪些是舊村莊
            SaveGame.Save(again, path);
            var final = SaveGame.Load(path)!;
            Assert.True(final.World.IsOldVillage(vx, vy));
            Assert.False(final.World.IsOldVillage(wx, wy));
            Assert.Null(final.World.VillageCave(vx, vy));
        }
        finally { File.Delete(path); }
    }
}
