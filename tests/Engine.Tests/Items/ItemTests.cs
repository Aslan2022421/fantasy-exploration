using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class ItemTests
{
    public ItemTests() => TestData.Load();

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);

    private static GameObject PutHere(GameState g, string blueprint)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, g.Player.X, g.Player.Y);
        return o;
    }

    // 把區裡的生物清掉，測物品時不會被打斷
    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var c in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(c);
        return g;
    }

    [Fact]
    public void 開局穿著銅長劍與皮甲()
    {
        var g = new GameState(1);
        Assert.Equal("銅長劍", g.Body.In("RightHand")!.Name);
        Assert.Equal("皮甲", g.Body.In("Body")!.Name);
        Assert.Equal((2, 6, 33, 240), (g.Player.ArmorValue, g.Player.DodgeValue, g.Player.CarriedWeight, g.Player.MaxCarriedWeight));
    }

    // 真的開新的一局時多帶的：盾牌、鞋子穿上，肉乾、草藥、火把與 20 枚錢幣在背包；走得動、存得起來
    [Fact]
    public void 新的冒險者帶著基礎配備()
    {
        var who = GameObjectFactory.Create("NewAdventurer", new Random(1));
        var (body, bag) = (who.GetPart<Body>()!, who.GetPart<Inventory>()!);
        Assert.Equal(("CopperLongSword", "LeatherArmor", "DeerskinShoes"), (body.In("RightHand")!.Blueprint, body.In("Body")!.Blueprint, body.In("Feet")!.Blueprint));
        Assert.Equal("WoodenShield", body.ReadyShield!.Parent.Blueprint);
        Assert.Null(body.In("LeftHand"));
        int Count(string blueprint) => bag.Objects.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);
        Assert.InRange(Count("GoatJerky"), 8, 10);
        Assert.InRange(Count("Yarrow"), 3, 4);
        Assert.Equal((2, 20, 1), (Count("Torch"), Count("WoodenArrow"), Count("HalfFullWaterskin")));
        Assert.Equal(20, GameState.CoinsOf(who));
        Assert.True(who.CarriedWeight < who.MaxCarriedWeight / 2);
    }

    [Fact]
    public void 地圖字照Qud_武器反斜線_護甲右中括號_盾右大括號()
    {
        foreach (var bp in new[] { "CopperDagger", "Club", "CopperLongSword", "BronzeBattleAxe" })
            Assert.Equal("\\", GameObjectFactory.Create(bp).GetPart<Render>()!.RenderString);
        foreach (var bp in new[] { "LeatherArmor", "LeatherCap", "LeatherGloves", "LeatherBoots" })
            Assert.Equal("]", GameObjectFactory.Create(bp).GetPart<Render>()!.RenderString);
        Assert.Equal("}", GameObjectFactory.Create("WoodenShield").GetPart<Render>()!.RenderString);
        Assert.Equal(")", GameObjectFactory.Create("ShortBow").GetPart<Render>()!.RenderString);
        Assert.Equal("/", GameObjectFactory.Create("WoodenArrow").GetPart<Render>()!.RenderString);
    }

    [Fact]
    public void 撿起與裝備各花一個動作_卸下與丟下不花()
    {
        var g = Quiet(2);
        g.Actions.VaryEnergy = false;
        var cap = PutHere(g, "LeatherCap");
        g.PickUp(cap);
        Assert.Contains(cap, g.Bag.Objects);
        Assert.DoesNotContain(cap, g.Zone.ObjectsAt(g.Player.X, g.Player.Y));
        Assert.Equal(10, g.Actions.Segments);
        Assert.True(g.Equip(cap, Slot("Head")));
        Assert.Equal(3, g.Player.ArmorValue);
        Assert.Equal(20, g.Actions.Segments);
        g.Unequip(Slot("Head"));
        Assert.Equal(2, g.Player.ArmorValue);
        g.Drop(cap);
        Assert.Equal(20, g.Actions.Segments);
        Assert.Contains(cap, g.TakeableHere);
    }

    [Fact]
    public void 部位不合不能裝備_同部位會換下原本的()
    {
        var g = Quiet(2);
        var sword = PutHere(g, "BronzeBattleAxe");
        g.PickUp(sword);
        Assert.False(g.Equip(sword, Slot("Head")));
        var old = g.Body.In("RightHand")!;
        Assert.True(g.Equip(sword, Slot("RightHand")));
        Assert.Same(sword, g.Body.In("RightHand"));
        Assert.Contains(old, g.Bag.Objects);
    }

    [Fact]
    public void 超過負重走不動_丟掉就能走()
    {
        var g = Quiet(5);
        var rock = GameObjectFactory.Create("Club");
        rock.GetPart<Physics>()!.Weight = 500;
        g.Bag.Objects.Add(rock);
        var (x, y) = (g.Player.X, g.Player.Y);
        var (dx, dy) = TestData.FreeDir(g);
        g.PlayerStep(dx, dy);
        Assert.Equal((x, y), (g.Player.X, g.Player.Y));
        Assert.Equal(0, g.Actions.Segments);
        g.Drop(rock);
        g.PlayerStep(dx, dy);
        Assert.Equal((x + dx, y + dy), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 盾的閃避值平常就扣_四次擋一次_行動前只擋一次()
    {
        var me = GameObjectFactory.Create("Adventurer");
        var goblin = GameObjectFactory.Create("Goblin");
        var shield = GameObjectFactory.Create("WoodenShield");
        me.GetPart<Body>()!.Equipped["LeftArm"] = shield;
        Assert.Equal((2, 5), (me.ArmorValue, me.DodgeValue));
        var part = shield.GetPart<Shield>()!;
        var rng = new Random(4);
        int hits = 0, blocks = 0;
        for (var i = 0; i < 40_000; i++)
        {
            var r = MeleeCombat.Resolve(goblin, me, goblin.GetPart<MeleeWeapon>()!, rng);
            Assert.Equal(r.Blocked > 0, r.BlockedByShield);
            if (r.Hit) hits++;
            if (r.Blocked == 0) continue;
            blocks++;
            Assert.True(part.Blocked);
            Assert.Null(me.GetPart<Body>()!.ReadyShield);
            var e = BeginTakeActionEvent.FromPool();
            me.FireEvent(e);
            e.Return();
            Assert.False(part.Blocked);
        }
        Assert.InRange((double)blocks / hits, 0.24, 0.26);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 兩手都有武器_大約一成五會用左手追加()
    {
        var g = Quiet(3);
        g.Body.Equipped["LeftHand"] = GameObjectFactory.Create("CopperDagger");
        var (dx, dy) = TestData.FreeDir(g);
        var dummy = GameObjectFactory.Create("Goblin");
        dummy.RemovePart(dummy.GetPart<MeleeWeapon>()!);
        dummy.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        g.Zone.Add(dummy, g.Player.X + dx, g.Player.Y + dy);
        const int n = 1200;
        for (var i = 0; i < n; i++) g.PlayerStep(dx, dy);
        Assert.InRange(g.Log.Count(l => l.StartsWith("你用左手的銅匕首")) / (double)n, 0.11, 0.19);
        Assert.Equal(n, g.Log.Count(l => l.StartsWith("你用銅長劍")));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 只拿一把劍時_空著的左手約一成五會揮拳()
    {
        var g = Quiet(3);
        var (dx, dy) = TestData.FreeDir(g);
        var dummy = GameObjectFactory.Create("Goblin");
        dummy.RemovePart(dummy.GetPart<MeleeWeapon>()!);
        dummy.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        g.Zone.Add(dummy, g.Player.X + dx, g.Player.Y + dy);
        const int n = 1200;
        for (var i = 0; i < n; i++) g.PlayerStep(dx, dy);
        Assert.InRange(g.Log.Count(l => l.StartsWith("你打") || l.StartsWith("你沒打")) / (double)n, 0.11, 0.19);
        Assert.Equal(n, g.Log.Count(l => l.StartsWith("你用銅長劍")));
    }

    [Fact]
    public void 兩隻手拿長矛_一次只刺一下()
    {
        var g = Quiet(3);
        g.Equip(g.Bag.Add(GameObjectFactory.Create("CopperSpear")), Body.Slots.Single(s => s.Id == "RightHand"));
        var (dx, dy) = TestData.FreeDir(g);
        var dummy = GameObjectFactory.Create("Goblin");
        dummy.RemovePart(dummy.GetPart<MeleeWeapon>()!);
        dummy.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        g.Zone.Add(dummy, g.Player.X + dx, g.Player.Y + dy);
        for (var i = 0; i < 300; i++) g.PlayerStep(dx, dy);
        Assert.Equal(300, g.Log.Count(l => l.StartsWith("你用") && l.Contains("銅長矛")));
        Assert.DoesNotContain(g.Log, l => l.StartsWith("你用左手的") || l.StartsWith("你打") || l.StartsWith("你沒打"));
    }

    [Fact]
    public void 沒有身體部位的生物一次只打一下()
    {
        var g = Quiet(4);
        g.Actions.VaryEnergy = false;
        var (dx, dy) = TestData.FreeDir(g);
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        wolf.GetStat(Stats.MoveSpeed)!.BaseValue = 100;
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 10_000;
        g.Zone.Add(wolf, g.Player.X + dx, g.Player.Y + dy);
        const int n = 40;
        for (var i = 0; i < n; i++) g.Wait();
        Assert.Equal(n, g.Log.Count(l => l.StartsWith("狼咬") || l.StartsWith("狼沒咬")));
    }

    [Fact]
    public void 哥布林身上帶一樣東西_死了掉在原地()
    {
        var z = new Zone();
        var goblin = GameObjectFactory.Create("Goblin", new Random(1));
        goblin.GetPart<Corpse>()!.Chance = 100;
        var item = Assert.Single(goblin.GetPart<Inventory>()!.Objects);
        z.Add(goblin, 3, 3);
        var e = TakeDamageEvent.FromPool();
        e.Attacker = goblin;
        e.Damage = 100;
        goblin.FireEvent(e);
        e.Return();
        Assert.Contains(item, z.ObjectsAt(3, 3));
        Assert.Contains(z.ObjectsAt(3, 3), o => o.Name == "哥布林的屍體");
    }

    [Fact]
    public void 每區地上有兩三樣東西_特產另外算()
    {
        // 開局村東邊那一格世界地圖，一定是草原
        var zm = new ZoneManager(12);
        var (x, y) = (zm.Villages[0].x + 2, zm.Villages[0].y - 1);
        foreach (var z in new[] { zm.GetZone(x, y, 10), zm.GetZone(x, y, 11), zm.GetZone(x + 1, y + 1, 10) })
            Assert.InRange(z.AllObjects().Count(o => o.GetPart<Physics>()?.Takeable == true && !o.IsFurniture && (z.Z > Zone.SurfaceZ || o.Blueprint != Terrains.Tag(zm.TerrainAt(z.WX, z.WY), "Special"))), 2, 3);
    }

    [Fact]
    public void 背包與裝備存檔讀檔原樣回來()
    {
        var g = Quiet(6);
        g.PickUp(PutHere(g, "BronzeBattleAxe"));
        var shield = PutHere(g, "WoodenShield");
        g.PickUp(shield);
        g.Equip(shield, Slot("LeftArm"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-items-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal("青銅戰斧", Assert.Single(back.Bag.Objects, o => !o.HasPart<Ammo>() && !o.HasPart<LiquidVolume>()).Name);
            Assert.Equal(20, Assert.Single(back.Bag.Objects, o => o.HasPart<Ammo>()).Count);
            Assert.Equal(g.Body.Equipped.Select(kv => (kv.Key, kv.Value.Name)).Order(), back.Body.Equipped.Select(kv => (kv.Key, kv.Value.Name)).Order());
            Assert.Equal((g.Player.ArmorValue, g.Player.DodgeValue, g.Player.CarriedWeight), (back.Player.ArmorValue, back.Player.DodgeValue, back.Player.CarriedWeight));
        }
        finally { File.Delete(path); }
    }
}
