using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class VillageTests
{
    public VillageTests() => TestData.Load();

    private static GameObject Find(GameState g, string blueprint) => g.Zone.AllObjects().First(o => o.Blueprint == blueprint);

    private static void Teleport(GameState g, Zone zone, int x, int y)
    {
        g.Zone.Remove(g.Player);
        zone.Add(g.Player, x, y);
        typeof(GameState).GetProperty("Zone")!.SetValue(g, zone);
    }

    // 站到某樣東西旁邊走得進去的格子
    private static void StandBeside(GameState g, GameObject o)
    {
        var spot = (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
            where g.Zone.CanEnter(g.Player, o.X + dx, o.Y + dy) select (x: o.X + dx, y: o.Y + dy)).First();
        Teleport(g, g.Zone, spot.x, spot.y);
    }

    private static void ShowAll(Zone z)
    {
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) z.Seen[x, y] = true;
    }

    [Fact]
    public void 每個世界開局都在村莊_有村長村民和箱子_沒有敵人_每間房子都走得進去()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var g = new GameState(seed);
            Assert.Equal("村莊，地表", g.Zone.Location);
            Assert.Single(g.Zone.AllObjects(), o => o.Blueprint == "VillageElder");
            Assert.Single(g.Zone.AllObjects(), o => o.HasPart<Container>());
            Assert.InRange(g.Zone.AllObjects().Count(o => o.Blueprint == "Villager"), 3, 5);
            Assert.DoesNotContain(g.Zone.AllObjects(), o => o.GetPart<Brain>()?.Hostile == true);
            ShowAll(g.Zone);
            foreach (var o in g.Zone.AllObjects().Where(o => o.HasTag("Place") || o.HasTag("Stairs") || o.Blueprint is "Villager" or "Bed").ToList())
                Assert.True(Math.Max(Math.Abs(o.X - g.Player.X), Math.Abs(o.Y - g.Player.Y)) <= 1 || Pathfinder.FirstStep(g.Zone, g.Player, o.X, o.Y) != null,
                    $"種子 {seed}：走不到{o.Name}");
        }
    }

    [Fact]
    public void 關著的門擋視線_走進去打開_再用一次關上()
    {
        var g = new GameState(3);
        var door = Find(g, "Door");
        Assert.True(g.Zone.BlocksSight(door.X, door.Y));
        var dy = g.Zone.ObjectsAt(door.X, door.Y + 1).Any(o => o.Blueprint == "WoodFloor") ? 1 : -1;
        Teleport(g, g.Zone, door.X, door.Y - dy);
        g.PlayerStep(0, dy);
        Assert.True(door.GetPart<Door>()!.Open);
        Assert.Equal((door.X, door.Y - dy), (g.Player.X, g.Player.Y));
        Assert.False(g.Zone.BlocksSight(door.X, door.Y));
        Assert.Contains(door, g.UsableNearby);
        g.UseDoor(door);
        Assert.False(door.GetPart<Door>()!.Open);
    }

    [Fact]
    public void 撞到不敵對的生物是換位置_花一步的時間_都不能換時寫動不了不花時間()
    {
        var g = new GameState(3);
        var elder = Find(g, "VillageElder");
        StandBeside(g, elder);
        var (px, py) = (g.Player.X, g.Player.Y);
        var (ex, ey) = (elder.X, elder.Y);
        g.PlayerStep(ex - px, ey - py);
        Assert.Equal((ex, ey), (g.Player.X, g.Player.Y));
        Assert.Equal((px, py), (elder.X, elder.Y));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Equal(0, elder.GetStat(Stats.Hitpoints)!.Penalty);
        var goat = Find(g, "Goat");
        StandBeside(g, goat);
        var (gx, gy) = (goat.X, goat.Y);
        var (mx, my) = (g.Player.X, g.Player.Y);
        var seg = g.Actions.Segments;
        g.PlayerStep(gx - mx, gy - my);
        Assert.Equal((gx, gy), (g.Player.X, g.Player.Y));
        Assert.Equal((mx, my), (goat.X, goat.Y));
        Assert.True(g.Actions.Segments > seg);
        // 不能換位（NoSwap 標籤）：寫動不了、不花時間
        goat.Tags["NoSwap"] = "";
        var (g2x, g2y) = (goat.X, goat.Y);
        var seg2 = g.Actions.Segments;
        g.PlayerStep(g2x - g.Player.X, g2y - g.Player.Y);
        Assert.Equal("山羊動不了。", g.Log[^1]);
        Assert.Equal((g2x, g2y), (goat.X, goat.Y));
        Assert.Equal(seg2, g.Actions.Segments);
    }

    [Fact]
    public void 強制攻擊村民_全村翻臉_打山羊只激怒那一隻()
    {
        var g = new GameState(3);
        var goats = g.Zone.AllObjects().Where(o => o.Blueprint == "Goat").ToList();
        StandBeside(g, goats[0]);
        g.ForceAttack(goats[0].X - g.Player.X, goats[0].Y - g.Player.Y);
        Assert.Equal(1, goats.Count(o => o.GetPart<Brain>()!.Hostile));
        var elder = Find(g, "VillageElder");
        StandBeside(g, elder);
        g.ForceAttack(elder.X - g.Player.X, elder.Y - g.Player.Y);
        Assert.All(g.Zone.AllObjects().Where(o => o.HasPart<Talker>()), o => Assert.True(o.GetPart<Brain>()!.Hostile));
        Assert.False(GameState.CanTalk(elder));
    }

    [Fact]
    public void 箱子拿得出來也放得進去()
    {
        var g = new GameState(3);
        var chest = Find(g, "Chest");
        StandBeside(g, chest);
        var item = Assert.Single(chest.GetPart<Inventory>()!.Objects);
        g.TakeFrom(chest, item);
        Assert.Contains(item, g.Bag.Objects);
        g.PutInto(chest, item);
        Assert.DoesNotContain(item, g.Bag.Objects);
        Assert.Contains(item, chest.GetPart<Inventory>()!.Objects);
    }

    [Fact]
    public void 打倒的任務_算數量_回報拿到東西_再給下一個()
    {
        var g = Enumerable.Range(0, 50).Select(s => new GameState(s)).First(x => x.OfferQuest().Kind == QuestKind.Slay);
        var q = g.OfferQuest();
        g.AcceptQuest(q);
        Assert.Same(q, g.CurrentQuest);
        var (dx, dy) = TestData.FreeDir(g);
        for (var i = 0; i < q.Need; i++)
        {
            Assert.False(q.Ready);
            var foe = GameObjectFactory.Create(q.Target);
            foe.GetStat(Stats.Hitpoints)!.BaseValue = 1;
            foe.RemovePart(foe.GetPart<MeleeWeapon>()!);
            g.Zone.Add(foe, g.Player.X + dx, g.Player.Y + dy);
            for (var n = 0; n < 200 && !foe.IsDead; n++) g.ForceAttack(dx, dy);
        }
        Assert.True(q.Ready);
        // 箭會和背包裡的木箭併成一疊，先拿掉才驗物件數
        g.Bag.Objects.RemoveAll(o => o.HasPart<Ammo>());
        var before = g.Bag.Objects.Count;
        g.TurnInQuest(q);
        Assert.Equal(before + 1, g.Bag.Objects.Count);
        Assert.Null(g.CurrentQuest);
        Assert.NotEqual(q.Id, g.OfferQuest().Id);
    }

    [Fact]
    public void 找東西的任務_東西在說好的那一層_走得到_撿到就能回報()
    {
        var tested = 0;
        for (var seed = 0; seed < 60 && tested < 12; seed++)
        {
            var g = new GameState(seed);
            var village = g.Zone;
            var q = g.OfferQuest();
            if (q.Kind != QuestKind.Fetch) continue;
            tested++;
            g.AcceptQuest(q);
            var cave = g.World.Zones[q.Target];
            var item = cave.AllObjects().Single(o => o.Tags.GetValueOrDefault("Quest") == q.Id.ToString());
            Assert.Equal(q.TargetName, item.Name);
            ShowAll(cave);
            var up = cave.AllObjects().Single(o => o.HasPart<StairsUp>());
            foreach (var c in cave.AllObjects().Where(o => o.IsCreature).ToList()) cave.Remove(c);
            Teleport(g, cave, up.X, up.Y);
            Assert.NotNull(Pathfinder.FirstStep(cave, g.Player, item.X, item.Y));
            Teleport(g, cave, item.X, item.Y);
            g.PickUp(item);
            Assert.True(q.Ready);
            g.Drop(item);
            Assert.False(q.Ready);
            g.PickUp(item);
            Teleport(g, village, g.Zone == village ? g.Player.X : 40, 12);
            g.TurnInQuest(q);
            Assert.True(q.TurnedIn);
            Assert.DoesNotContain(item, g.Bag.Objects);
        }
        Assert.True(tested >= 5);
    }

    [Fact]
    public void 自動走路會走到_包含開門進屋找村長()
    {
        var g = new GameState(3);
        ShowAll(g.Zone);
        var elder = Find(g, "VillageElder");
        for (var i = 0; i < 300 && g.WalkToward(elder.X, elder.Y); i++) { }
        Assert.True(Math.Max(Math.Abs(elder.X - g.Player.X), Math.Abs(elder.Y - g.Player.Y)) <= 1);
        var stairs = Find(g, "StairsDown");
        for (var i = 0; i < 400 && g.WalkToward(stairs.X, stairs.Y); i++) { }
        Assert.Equal((stairs.X, stairs.Y), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 沒看過的地方不能自動走過去()
    {
        var g = new GameState(3);
        var chest = Find(g, "Chest");
        Assert.False(g.Seen[chest.X, chest.Y]);
        Assert.False(g.WalkToward(chest.X, chest.Y));
    }

    [Fact]
    public void 世界地圖移動_到那一區_過一段時間_會回復_附近有敵人不能走()
    {
        var g = new GameState(3);
        var (wx, wy) = (g.Zone.WX, g.Zone.WY);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 10;
        Assert.True(g.TravelTo(wx + 2, wy));
        Assert.Equal((wx + 2, wy), (g.Zone.WX, g.Zone.WY));
        Assert.Equal(2000, g.Actions.Segments);
        Assert.True(g.VisitedZone(wx + 2, wy));
        Assert.True(g.Player.Stat(Stats.Hitpoints) > 10);
        var wolf = GameObjectFactory.Create("Wolf");
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(wolf, g.Player.X + dx, g.Player.Y + dy);
        Assert.True(g.ThreatNear);
        Assert.False(g.TravelTo(wx, wy));
        Assert.False(g.TravelTo(99, 0));
    }

    [Fact]
    public void 從世界地圖過去_不會落在敵人旁邊()
    {
        var g = new GameState(21);
        for (var x = 0; x < ZoneManager.WorldWidth; x++)
            for (var y = 0; y < ZoneManager.WorldHeight; y++)
            {
                if (x == g.Zone.WX && y == g.Zone.WY) continue;
                Assert.True(g.TravelTo(x, y));
                Assert.False(g.ThreatNear, $"{x}.{y}");
            }
    }

    [Fact]
    public void 打聽會說出別的村莊_方位對得上_問完為止()
    {
        var g = new GameState(3);
        var total = Enumerable.Range(0, 9).SelectMany(x => Enumerable.Range(0, 9).Select(y => (x, y))).Count(p => g.World.IsVillage(p.x, p.y));
        for (var i = 0; i < total - 1; i++) Assert.Contains("有另一個村莊", g.AskAround());
        Assert.Equal("別的村子你都知道了。", g.AskAround());
        Assert.Equal(total - 1, g.KnownVillages.Count);
        Assert.Equal(("東", "北", "西南"), (GameState.Compass(3, 0), GameState.Compass(0, -2), GameState.Compass(-1, 1)));
    }

    [Fact]
    public void 存檔留住任務_打聽到的村莊_門和箱子()
    {
        var g = new GameState(3);
        var q = g.OfferQuest();
        g.AcceptQuest(q);
        g.AskAround();
        var door = Find(g, "Door");
        door.GetPart<Door>()!.Set(true);
        var path = Path.Combine(Path.GetTempPath(), $"fe-village-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal((q.Title, q.Target, q.Need), (back.CurrentQuest!.Title, back.CurrentQuest.Target, back.CurrentQuest.Need));
            Assert.Equal(g.KnownVillages, back.KnownVillages);
            Assert.True(back.Zone.ObjectsAt(door.X, door.Y).Single(o => o.HasPart<Door>()).GetPart<Door>()!.Open);
            Assert.False(back.Zone.BlocksSight(door.X, door.Y));
            Assert.Single(Find(back, "Chest").GetPart<Inventory>()!.Objects);
        }
        finally { File.Delete(path); }
    }

    // 空地上整圈都看得到；一根柱子後面看不到，旁邊不受影響
    [Fact]
    public void 視野沒有破洞()
    {
        var z = new Zone();
        var open = Fov.Compute(z, 40, 12, 80);
        foreach (var seen in open) Assert.True(seen);
        z.Add(GameObjectFactory.Create("Rock"), 45, 12);
        var v = Fov.Compute(z, 40, 12, 80);
        Assert.True(v[45, 12]);
        Assert.False(v[50, 12]);
        Assert.True(v[50, 15] && v[50, 9] && v[35, 12]);
    }
}
