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
            Assert.Single(g.Zone.AllObjects(), o => o.Blueprint == "Chest");
            Assert.InRange(g.Zone.AllObjects().Count(o => o.Blueprint == "Villager"), VillageBuilder.FewestFolk, VillageBuilder.MostFolk);
            Assert.DoesNotContain(g.Zone.AllObjects(), o => g.IsHostile(o));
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
        g.Actions.VaryEnergy = false;
        var door = Find(g, "Door");
        Assert.True(g.Zone.BlocksSight(door.X, door.Y));
        // 門外往門裡的方向；裡外都清空，不會撞到人
        var (dx, dy) = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.First(d => g.Zone.ObjectsAt(door.X + d.Item1, door.Y + d.Item2) is var inside && inside.Any(o => o.Blueprint == "WoodFloor") && !inside.Any(o => o.HasTag("Wall")));
        foreach (var c in g.Zone.Creatures.Where(c => c != g.Player)) g.Zone.Remove(c);
        Teleport(g, g.Zone, door.X - dx, door.Y - dy);
        g.PlayerStep(dx, dy);
        Assert.True(door.GetPart<Door>()!.Open);
        Assert.Equal((door.X, door.Y), (g.Player.X, g.Player.Y));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.False(g.Zone.BlocksSight(door.X, door.Y));
        Assert.Contains(door, g.UsableNearby);
        // 站在門口時關不上（門口有生物）；退出來才關得上，用空白鍵開關門花一個動作
        g.UseDoor(door);
        Assert.True(door.GetPart<Door>()!.Open);
        Assert.Contains("門口有東西擋著，關不上。", g.Log);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        g.PlayerStep(-dx, -dy);
        Assert.Equal((door.X - dx, door.Y - dy), (g.Player.X, g.Player.Y));
        g.UseDoor(door);
        Assert.False(door.GetPart<Door>()!.Open);
        Assert.Equal(ActionManager.SegmentsPerTurn * 3, g.Actions.Segments);
    }

    [Fact]
    public void 撞到不敵對的生物是換位置_花一步的時間_都不能換時寫動不了不花時間()
    {
        var g = new GameState(3);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        var (dx, dy) = TestData.FreeDir(g);
        var (px, py) = (g.Player.X, g.Player.Y);
        var goat = GameObjectFactory.Create("Goat");
        goat.RemovePart(goat.GetPart<Brain>()!);
        g.Zone.Add(goat, px + dx, py + dy);
        g.PlayerStep(dx, dy);
        Assert.Equal((px + dx, py + dy), (g.Player.X, g.Player.Y));
        Assert.Equal((px, py), (goat.X, goat.Y));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Equal(0, goat.GetStat(Stats.Hitpoints)!.Penalty);
        // 不能換位（NoSwap 標籤）：寫動不了、不花時間
        goat.Tags["NoSwap"] = "";
        var seg = g.Actions.Segments;
        g.PlayerStep(-dx, -dy);
        Assert.Equal("山羊動不了。", g.Log[^1]);
        Assert.Equal((px, py), (goat.X, goat.Y));
        Assert.Equal((px + dx, py + dy), (g.Player.X, g.Player.Y));
        Assert.Equal(seg, g.Actions.Segments);
        // 超重時走不動，也不能換位
        goat.Tags.Remove("NoSwap");
        var heavy = GameObjectFactory.Create("Club");
        heavy.GetPart<Physics>()!.Weight = 500;
        g.Bag.Objects.Add(heavy);
        g.PlayerStep(-dx, -dy);
        Assert.Equal((px, py), (goat.X, goat.Y));
        Assert.Equal(seg, g.Actions.Segments);
    }

    [Fact]
    public void 攻擊不敵對的生物_牠和同一派的同伴翻臉_其他人不變()
    {
        var g = new GameState(3);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        var (dx, dy) = TestData.FreeDir(g);
        var target = GameObjectFactory.Create("Villager");
        var friend = GameObjectFactory.Create("VillageElder");
        var goat = GameObjectFactory.Create("Goat");
        g.Zone.Add(target, g.Player.X + dx, g.Player.Y + dy);
        g.Zone.Add(friend, g.Player.X - dx, g.Player.Y - dy);
        g.Zone.Add(goat, g.Player.X + dx, g.Player.Y - dy);
        foreach (var o in new[] { target, friend }) o.GetPart<Brain>()!.Faction = "Village:1.1";
        foreach (var o in new[] { target, friend, goat }) o.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.ForceAttack(dx, dy);
        Assert.True(g.IsHostile(target));
        Assert.True(g.IsHostile(friend));
        Assert.False(g.IsHostile(goat));
        Assert.Contains("村民被激怒了。", g.Log);
        Assert.Contains("村民的同伴也把你當成敵人了。", g.Log);
        Assert.False(g.CanTalk(friend));
        // 距離超過 20 格或看不到的同群生物不會跟著翻臉
        var far = GameObjectFactory.Create("Villager");
        var g2 = new GameState(3);
        foreach (var o in g2.Zone.AllObjects().Where(o => o.IsCreature && o != g2.Player).ToList()) g2.Zone.Remove(o);
        var (dx2, dy2) = TestData.FreeDir(g2);
        var near = GameObjectFactory.Create("Villager");
        g2.Zone.Add(near, g2.Player.X + dx2, g2.Player.Y + dy2);
        g2.Zone.Add(far, g2.Zone.WX == 4 ? 1 : 70, 12);
        foreach (var o in new[] { near, far }) o.GetPart<Brain>()!.Faction = "Village:1.1";
        foreach (var o in new[] { near, far }) o.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g2.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g2.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        Assert.True(Math.Max(Math.Abs(far.X - near.X), Math.Abs(far.Y - near.Y)) > 20);
        g2.ForceAttack(dx2, dy2);
        Assert.True(g2.IsHostile(near));
        Assert.False(g2.IsHostile(far));
    }

    [Fact]
    public void 箱子可以走上去_拿得出來也放得進去_都不花時間()
    {
        var g = new GameState(3);
        var chest = Find(g, "Chest");
        Assert.False(chest.GetPart<Physics>()!.Solid);
        Assert.True(g.Zone.CanEnter(g.Player, chest.X, chest.Y));
        StandBeside(g, chest);
        // 不跟背包裡的東西併成一疊的
        var item = GameObjectFactory.Create("Pickaxe");
        chest.GetPart<Inventory>()!.Objects.Add(item);
        var seg = g.Actions.Segments;
        g.TakeFrom(chest, item);
        Assert.Contains(item, g.Bag.Objects);
        Assert.Equal(seg, g.Actions.Segments);
        g.PutInto(chest, item);
        Assert.DoesNotContain(item, g.Bag.Objects);
        Assert.Contains(item, chest.GetPart<Inventory>()!.Objects);
        Assert.Equal(seg, g.Actions.Segments);
    }

    [Fact]
    public void 打倒的任務_算數量_回報拿到東西_再給下一個()
    {
        var g = Enumerable.Range(0, 50).Select(s => new GameState(s)).First(x => x.OfferQuest()!.Kind == QuestKind.Slay);
        var q = g.OfferQuest()!;
        g.AcceptQuest(q);
        Assert.Same(q, g.CurrentQuest);
        // 村民會幫忙打，搶走的不算冒險者的
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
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
        Assert.NotEqual(q.Id, g.OfferQuest()!.Id);
    }

    [Fact]
    public void 找東西的任務_東西在說好的那一層_走得到_撿到就能回報()
    {
        var tested = 0;
        for (var seed = 0; seed < 60 && tested < 12; seed++)
        {
            var g = new GameState(seed);
            var village = g.Zone;
            var q = g.OfferQuest()!;
            if (q.Kind != QuestKind.Fetch) continue;
            tested++;
            g.AcceptQuest(q);
            var (cx, cy) = g.World.VillageCave(village.WX, village.WY)!.Value;
            Assert.Equal(ZoneManager.MakeId(cx, cy, Zone.SurfaceZ + 1), q.Target);
            Assert.Equal($"村子{GameState.Compass(cx - village.WX, cy - village.WY)}邊的洞裡", q.Place);
            Assert.Contains(q.Place, q.Text);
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
        // 村莊底下沒有樓梯，洞口在村外的另一區
        Assert.DoesNotContain(g.Zone.AllObjects(), o => o.HasPart<StairsDown>());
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
        TestData.Travel(g, wx + 2, wy, 200);
        Assert.Equal((wx + 2, wy), (g.Zone.WX, g.Zone.WY));
        Assert.Equal(2000, g.Actions.Segments);
        Assert.True(g.VisitedZone(wx + 2, wy));
        Assert.True(g.Player.Stat(Stats.Hitpoints) > 10);
        var wolf = GameObjectFactory.Create("Wolf");
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(wolf, g.Player.X + dx, g.Player.Y + dy);
        Assert.True(g.ThreatNear);
        Assert.False(g.EnterWorldMap());
    }

    // 照 Qud 的 AreHostilesNearby：從冒險者那一格只經過不擋路的格子走 7 步以內碰得到敵人就擋出發，不管看不看得到
    [Fact]
    public void 附近有敵人_看七步內走不走得到_不看視線_出發訊息照規格()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        Teleport(g, g.Zone, 40, 12);
        // 隔一道牆（留一格缺口），看不到但走得到（5 步）還是算有敵人
        for (var y = 0; y < Zone.Height; y++)
            if (y != 13) g.Zone.Add(GameObjectFactory.Create("Rock"), 42, y);
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetPart<Brain>()!.Wanders = false;
        g.Zone.Add(wolf, 45, 12);
        g.Wait();
        Assert.False(g.Visible[45, 12]);
        Assert.True(g.ThreatNear);
        // 自動走路只看看得到的敵人
        Assert.False(g.FoeInSight);
        Assert.False(g.EnterWorldMap());
        Assert.Equal("附近有敵人！", g.Log[^1]);
        // 走到 8 步以外、中間沒牆就不算有敵人
        g.Zone.Remove(wolf);
        foreach (var o in g.Zone.AllObjects().Where(o => o.Blueprint == "Rock").ToList()) g.Zone.Remove(o);
        g.Zone.Add(wolf, 47, 12);
        Assert.True(g.ThreatNear);
        g.Zone.Remove(wolf);
        g.Zone.Add(wolf, 48, 12);
        Assert.False(g.ThreatNear);
        // 超重也不能出發，訊息照規格
        var heavy = GameObjectFactory.Create("Club");
        heavy.GetPart<Physics>()!.Weight = 500;
        g.Bag.Objects.Add(heavy);
        Assert.False(g.EnterWorldMap());
        Assert.Equal("你帶的東西太重，走不動！", g.Log[^1]);
        g.Bag.Objects.Remove(heavy);
        Assert.True(g.EnterWorldMap());
    }

    [Fact]
    public void 從世界地圖過去_不會落在敵人旁邊()
    {
        var g = new GameState(21);
        for (var x = 100; x < 109; x++)
            for (var y = 30; y < 39; y++)
            {
                if (x == g.Zone.WX && y == g.Zone.WY) continue;
                g.GoTo(x, y);
                Assert.False(g.ThreatNear, $"{x}.{y}");
                foreach (var f in g.Zone.AllObjects().Where(o => g.IsHostile(o)))
                    Assert.True(Math.Max(Math.Abs(f.X - g.Player.X), Math.Abs(f.Y - g.Player.Y)) > 15, $"{x}.{y} 離{f.Name}太近");
            }
    }

    [Fact]
    public void 打聽會說出別的村莊_方位對得上_問完為止()
    {
        var g = new GameState(3);
        var total = g.World.Villages.Count;
        for (var i = 0; i < total - 1; i++) Assert.NotNull(g.HearOfVillage());
        Assert.Null(g.HearOfVillage());
        Assert.Equal(total - 1, g.KnownVillages.Count);
        Assert.Equal(("東", "北", "西南"), (GameState.Compass(3, 0), GameState.Compass(0, -2), GameState.Compass(-1, 1)));
    }

    [Fact]
    public void 存檔留住任務_打聽到的村莊_門和箱子()
    {
        var g = new GameState(3);
        var q = g.OfferQuest()!;
        g.AcceptQuest(q);
        g.HearOfVillage();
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
            Assert.Equal(Find(g, "Chest").GetPart<Inventory>()!.Objects.Select(o => o.Name), Find(back, "Chest").GetPart<Inventory>()!.Objects.Select(o => o.Name));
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
