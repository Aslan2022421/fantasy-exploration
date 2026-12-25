namespace FantasyExploration.Engine;

// 地上的液體：多深、多難走、灑在一格
public sealed partial class Zone
{
    // 那一格的一灘（水也是）；一格只有一灘，後來灑的混進去
    public LiquidVolume? PoolAt(int x, int y)
    {
        foreach (var o in ObjectsAt(x, y))
            if (o.GetPart<LiquidVolume>() is { IsPool: true, Empty: false } v) return v;
        return null;
    }

    // 那一格的液體有多深（LiquidVolume 的份數，沒有是 0）；到了 WadingDepth 要涉水，SwimmingDepth 要游泳
    public int WaterDepth(int x, int y)
    {
        var depth = 0;
        foreach (var o in ObjectsAt(x, y))
            if (o.GetPart<LiquidVolume>() is { IsPool: true } v) depth = Math.Max(depth, v.Volume);
        return depth;
    }

    public bool IsDeep(int x, int y) => WaterDepth(x, y) >= LiquidVolume.SwimmingDepth;

    // 自動走路不走進去的（樹液）、走進去之前要先問的
    public bool StopsAutoWalk(int x, int y) => PoolAt(x, y)?.Parts.Any(p => p.Liquid.StopsAutoWalk) == true;
    public LiquidVolume? DangerousPoolAt(int x, int y) => PoolAt(x, y) is { } v && v.Parts.Any(p => p.Liquid.DangerousToTouch) ? v : null;

    // 尋路時多難走（照 Qud 的 LiquidVolume 的 GetNavigationWeightEvent）：液體本身的，再加深水 5、會游泳的 2，淺水 1
    public int WaterWeight(GameObject mover, int x, int y)
    {
        if (PoolAt(x, y) is not { } pool) return 0;
        var weight = pool.NavigationWeight(mover, mover.HasTag("Player") || mover.Stat(Stats.Intelligence) >= 7);
        return WaterDepth(x, y) switch
        {
            >= LiquidVolume.SwimmingDepth => weight + (mover.Swims ? 2 : 5),
            >= LiquidVolume.WadingDepth => weight + 1,
            _ => weight,
        };
    }

    // 從 from 灑 amount 份在一格：有一灘就混進去，沒有就多一灘；河水、世界地圖上灑了就沒了。回傳灑了幾份
    public int Spill(LiquidVolume from, int amount, int x, int y)
    {
        amount = Math.Min(amount, from.Volume);
        if (amount <= 0) return 0;
        var pool = PoolAt(x, y);
        if (IsWorldMap || pool?.Endless == true)
        {
            from.Use(amount);
            return amount;
        }
        if (pool == null)
        {
            var made = GameObjectFactory.Create("Pool");
            pool = made.GetPart<LiquidVolume>()!;
            Add(made, x, y);
        }
        return pool.Take(from, amount);
    }

    // 放一灘現成的（血跡、黏怪濺出來的）：已經有一灘就混進去；那一格的東西馬上沾到
    public void PutPool(GameObject made, int x, int y, Random rng)
    {
        var fresh = made.GetPart<LiquidVolume>()!;
        if (PoolAt(x, y) is { } old) Spill(fresh, fresh.Volume, x, y);
        else
        {
            Add(made, x, y);
            old = fresh;
        }
        foreach (var o in ObjectsAt(x, y).Where(LiquidVolume.Wets).ToList()) old.Contact(o, rng);
    }
}
