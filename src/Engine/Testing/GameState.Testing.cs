namespace FantasyExploration.Engine;

// 測試視窗要列的：一種地形（這個世界有沒有）、一個地點、一種生物或物品、一個作弊開關
public sealed record TestLand(string Land, string Name, bool Exists);
public sealed record TestPlace(string Name, string Detail, int WX, int WY);
public sealed record TestKind(string Blueprint, string Name, string Detail, Render Icon);
public sealed record TestSwitch(string Tag, string Name, string Help);

// 測試模式（規格見 design/plan/test-mode.md）：直接去任何地方、叫出生物與物品、作弊開關。都不花時間
public sealed partial class GameState
{
    public bool IsTest => Player.HasTag(TestTags.Mode);

    // 這一局變成測試用的；一開始開著無敵
    public void StartTesting()
    {
        if (IsTest) return;
        Player.Tags[TestTags.Mode] = "";
        Player.Tags[TestTags.NoDeath] = "";
    }

    // ---- 作弊開關 ----

    public static readonly IReadOnlyList<TestSwitch> TestSwitches = new TestSwitch[]
    {
        new(TestTags.NoDeath, "無敵", "不會死，生命最少留 1"),
        new(TestTags.NoFatigue, "不會疲勞", "疲勞不再增加"),
        new(TestTags.NoWeight, "無視負重", "背多重都走得動"),
    };

    public bool IsOn(TestSwitch s) => Player.HasTag(s.Tag);

    public void Toggle(TestSwitch s)
    {
        if (Player.Tags.Remove(s.Tag)) return;
        Player.Tags[s.Tag] = "";
        if (s.Tag == TestTags.NoFatigue) Player.GetPart<Fatigue>()?.Recover(Fatigue.Max);
    }

    // ---- 去哪裡 ----

    // 現在在哪一區；在世界地圖上是那一格正中央的
    private (int x, int y) TestHere => OnWorldMap ? (Player.X * ZoneManager.ZonesPerCell + 1, Player.Y * ZoneManager.ZonesPerCell + 1) : (Zone.WX, Zone.WY);

    private int TestAway(int wx, int wy) => Math.Max(Math.Abs(wx - TestHere.x), Math.Abs(wy - TestHere.y));

    // 每一種地形。深海整區都是深水，站不了人，不列
    public List<TestLand> TestLands()
    {
        var here = Geography.Cells.Select(p => World.Terrains.At(p.x, p.y)).ToHashSet();
        return GameObjectFactory.Names
            .Where(n => n.StartsWith("World") && n is not (Terrains.ColdMountains or TerrainFeatures.DeepSea) && GameObjectFactory.Get(n).Tags.ContainsKey("Tier"))
            .Select(n => new TestLand(n, GameObjectFactory.NameOf(n), here.Contains(n))).ToList();
    }

    // 到最近一區沒去過的那種地形，所以一直選同一種，每次都是新的；避開聚落、據點與遺跡。這個世界沒有是 false
    public bool TestGoToLand(string land)
    {
        const int size = ZoneManager.ZonesPerCell;
        var found = (from c in Geography.Cells where World.Terrains.At(c.x, c.y) == land
            from dx in Enumerable.Range(0, size) from dy in Enumerable.Range(0, size) select (x: c.x * size + dx, y: c.y * size + dy))
            .Where(p => p != TestHere && World.SettlementAt(p.x, p.y) == null && World.Lairs.At(p.x, p.y) == null && World.Ruins.At(p.x, p.y) == null)
            .OrderBy(p => VisitedZone(p.x, p.y)).ThenBy(p => TestAway(p.x, p.y)).ThenBy(p => p).Cast<(int x, int y)?>().FirstOrDefault();
        if (found is not { } to) return false;
        TestGoTo(to.x, to.y);
        return true;
    }

    public TestPlace TestHome => new("開局村", "", World.Villages[0].x, World.Villages[0].y);

    public List<TestPlace> TestTowns() => ByDistance(World.Villages.Select(v => new TestPlace(World.TownName(v.x, v.y), LandName(v.x, v.y), v.x, v.y)));

    public List<TestPlace> TestLairs() => ByDistance(World.Lairs.All.Select(l =>
        new TestPlace(LairName(l), $"{LandName(l.WX, l.WY)}，{(l.Solitary ? "獨居" : l.Strength)}，地下 {l.Below.Count} 層", l.WX, l.WY)));

    public List<TestPlace> TestRuins() => ByDistance(World.Ruins.All.Select(r =>
        new TestPlace(r.Name, $"{LandName(r.WX, r.WY)}，地下 {r.Bottom - Zone.SurfaceZ} 層", r.WX, r.WY)));

    private List<TestPlace> ByDistance(IEnumerable<TestPlace> places) => places.OrderBy(p => TestAway(p.WX, p.WY)).ToList();
    private string LandName(int wx, int wy) => GameObjectFactory.NameOf(World.TerrainAt(wx, wy));

    // 現在這一區往下 depth 層；0 是回到地表
    public void TestGoToDepth(int depth) => TestGoTo(TestHere.x, TestHere.y, Zone.SurfaceZ + depth);

    // 直接到某一區，不花時間。身上會讓人走不開的先解除；地下落在樓梯或洞口旁邊，走得出去
    public void TestGoTo(int wx, int wy, int z = Zone.SurfaceZ)
    {
        if (PlayerDead || !World.HasLevel(wx, wy, z)) return;
        Player.RemoveEffects(e => e is LostEffect or InsideEnclosureEffect or SittingEffect or ProneEffect || e.BlocksMoving);
        if (z == Zone.SurfaceZ) { GoTo(wx, wy); return; }
        var next = World.GetZone(wx, wy, z);
        var spot = WayIn(next);
        MoveTo(next, spot.x, spot.y);
        UpdateFov();
        DropUnseenTarget();
    }

    // 地下走得出去的地方：樓梯或洞口旁邊
    private (int x, int y) WayIn(Zone next)
    {
        var (x, y) = next.AllObjects().FirstOrDefault(o => o.HasTag("Stairs")) is { } stairs ? (stairs.X, stairs.Y) : World.CaveOpenings(next.WX, next.WY, next.Z)[0];
        return Around(x, y).First(p => next.CanEnter(Player, p.x, p.y) && !next.IsDeep(p.x, p.y));
    }

    // 全部的聚落、據點、遺跡都標上世界地圖；不一處一處跳日誌的提示
    public void TestReveal()
    {
        foreach (var (x, y) in World.Villages) Reveal(new Site(Site.Village, x, y));
        foreach (var l in World.Lairs.All) Reveal(new Site(Site.Lair, l.WX, l.WY));
        foreach (var r in World.Ruins.All) Reveal(new Site(Site.Ruin, r.WX, r.WY));
        SkipJournalNews();
        RefreshWorldMap();
        Log.Add("測試：全部的聚落、據點與遺跡都標在世界地圖上了。");
    }

    // ---- 叫出東西 ----

    // 名字或藍圖名含這幾個字的生物（照等級排）或物品（照分類排）；空的就是全部。
    // 藍圖裡只拿來繼承的（沒有自己的名字）與冒險者不列
    public static List<TestKind> TestKinds(bool creatures, string search) => GameObjectFactory.Names.Select(n => GameObjectFactory.Template(n)!)
        .Where(o => o.GetPart<Render>() is { DisplayName: not ("" or "生物" or "東西") } && !o.HasTag("Player") && !o.HasTag("Legacy")
            && (creatures ? o.IsCreature : !o.IsCreature && o.GetPart<Physics>() is { Takeable: true }))
        .Select(o => (o, name: o.GetPart<Render>()!.DisplayName))
        .Where(k => k.name.Contains(search, StringComparison.OrdinalIgnoreCase) || k.o.Blueprint.Contains(search, StringComparison.OrdinalIgnoreCase))
        .OrderBy(k => creatures ? k.o.Stat(Stats.Level) : 0).ThenBy(k => creatures ? "" : k.o.Category, StringComparer.Ordinal).ThenBy(k => k.name, StringComparer.Ordinal)
        .Select(k => new TestKind(k.o.Blueprint, k.name, creatures ? $"等級 {k.o.Stat(Stats.Level)}" : k.o.Category, k.o.GetPart<Render>()!)).ToList();

    // 放幾隻在看得到、最近的空格，回傳放了幾隻。水裡的生物要附近有水
    public int TestSpawn(string blueprint, int count)
    {
        var name = GameObjectFactory.NameOf(blueprint);
        var placed = 0;
        for (; placed < count && !OnWorldMap; placed++)
        {
            var c = GameObjectFactory.Create(blueprint, rng, Zone.Tier);
            if (Around(Player.X, Player.Y).Where(p => p != (Player.X, Player.Y) && Visible[p.x, p.y] && Zone.CanEnter(c, p.x, p.y) && (c.Swims || !Zone.IsDeep(p.x, p.y)))
                .Cast<(int x, int y)?>().FirstOrDefault() is not { } at) break;
            Zone.Add(c, at.x, at.y);
            if (c.GetStat(Stats.Energy) is { } energy) energy.BaseValue = rng.Next(ActionManager.ActionCost);
        }
        UpdateFov();
        Log.Add(OnWorldMap ? "測試：世界地圖上不能放生物。" : placed == 0 ? $"測試：附近沒有放得下{name}的地方。" : $"測試：放了{name}（{placed}）。");
        return placed;
    }

    // 放進背包；能疊的一疊，不能疊的一件一件生（附加特性各自擲）
    public void TestGive(string blueprint, int count)
    {
        for (var left = count; left > 0;)
        {
            var item = GameObjectFactory.Create(blueprint, rng, Zone.Tier);
            var n = 1;
            if (item.GetPart<Stacker>() is { } pile) pile.Count = n = left;
            Stow(item);
            left -= n;
        }
        CheckQuestItems();
        Log.Add($"測試：拿到{GameObjectFactory.NameOf(blueprint)}（{count}）。");
    }
}
