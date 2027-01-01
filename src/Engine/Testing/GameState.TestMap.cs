namespace FantasyExploration.Engine;

// 測試模式的「地圖」（現在這一區）與聲望
public sealed partial class GameState
{
    // 整張地圖都看得見：遊戲也當成真的看得到，所以看到敵人照樣不能休息
    public static readonly TestSwitch TestSeeAll = new(TestTags.SeeAll, "整張地圖看得見", "光線、牆、失明都不管");

    public void TestToggleSight()
    {
        Toggle(TestSeeAll);
        UpdateFov();
    }

    // 這一區敵對的全部倒下，東西照樣掉在地上；不是冒險者打的，沒有經驗
    public void TestClearFoes()
    {
        var count = 0;
        // 有的死了會分裂，多清幾次
        for (var pass = 0; pass < 5 && Zone.Creatures.Where(o => !o.IsDead && IsHostile(o)).ToList() is { Count: > 0 } foes; pass++)
            foreach (var o in foes)
            {
                Damage.Deal(o, Math.Max(1, o.Stat(Stats.Hitpoints)), null, new[] { DamageTags.Unavoidable, DamageTags.IgnoreResist });
                if (o.IsDead) count++;
            }
        UpdateFov();
        DropUnseenTarget();
        Log.Add(count == 0 ? "測試：這一區沒有敵人。" : $"測試：清掉了 {count} 個敵人。");
    }

    public void TestRipen()
    {
        var plants = Zone.AllObjects().Select(o => o.GetPart<Harvestable>()).OfType<Harvestable>().Where(h => !h.Ripe).ToList();
        foreach (var h in plants) h.SetRipe(true);
        Log.Add(plants.Count == 0 ? "測試：這一區沒有還沒熟的植物。" : $"測試：{plants.Count} 株植物都熟了。");
    }

    // 這一區重新擲一次：地形種類、路、樓梯的位置不變，樹、生物、植物、礦坑、地上的東西換一批，原本的都沒了。
    // 聚落不行：人換掉了，手上的委託與日誌會對不上
    public bool TestRegenerate()
    {
        if (PlayerDead || OnWorldMap || Zone.Z < Zone.SurfaceZ || World.SettlementAt(Zone.WX, Zone.WY) != null)
        {
            Log.Add(OnWorldMap ? "測試：世界地圖不能重新生成。" : "測試：聚落不能重新生成。");
            return false;
        }
        var (old, x, y) = (Zone, Player.X, Player.Y);
        Player.RemoveEffects(e => e is InsideEnclosureEffect or SittingEffect or ProneEffect || e.BlocksMoving);
        old.Remove(Player);
        var next = World.Regenerate(old.WX, old.WY, old.Z, rng.Next(1, int.MaxValue));
        var spot = old.Z == Zone.SurfaceZ ? Around(x, y).First(p => next.CanEnter(Player, p.x, p.y) && !next.IsDeep(p.x, p.y)) : WayIn(next);
        Arrive(next, spot.x, spot.y);
        // 沒跟過來的同伴還留在換掉的那一區裡，接過來
        foreach (var o in old.Creatures.Where(o => o.IsCompanion).ToList())
        {
            var at = Around(spot.x, spot.y).First(p => next.CanEnter(o, p.x, p.y));
            old.Remove(o);
            ForgetPlaces(o);
            next.Add(o, at.x, at.y);
        }
        UpdateFov();
        DropUnseenTarget();
        Log.Add("測試：這一區重新生成了。");
        return true;
    }

    // ---- 聲望 ----

    // 每一級挑一個中間的數字
    public static readonly int[] TestReputations = { -1000, -400, 0, 400, 1000 };

    public void TestSetReputation(string faction, int value) => ChangeReputation(faction, value - ReputationWith(faction));
}
