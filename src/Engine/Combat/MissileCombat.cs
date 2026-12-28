namespace FantasyExploration.Engine;

// 一發的結果：Victim 是被箭碰到的東西（生物，或被掩護擋下時的那樣東西；沒碰到是 null），Hit 是有沒有被打中（碰到但閃過是 false），End 是箭停下的格子（Cover 是真的擋在掩護上）
public readonly record struct MissileResult(
    GameObject? Victim, (int x, int y) End, bool Hit, bool Critical, int Penetrations, int Damage, int PenetrationPercent, bool Cover = false);

// 遠程判定：數值與算式照 Qud 2.0.213 的 MissileWeapon.FireEvent、MissileHit、GetMissileWeaponPerformanceEvent。
// 箭先照偏移角度飛，碰到的第一個生物再判定閃避；擋路的東西（牆、樹、關著的門）會把箭擋下
public static class MissileCombat
{
    // 身邊有兩個以上敵人時，這個機率再偏 ±EngagedSpread 度
    public const int EngagedPercent = 50;
    public const int EngagedSpread = 23;

    // 閃避判定：1d20＋命中加值 大於 閃避值−5（Qud 對沒有 Acrobatics_SwiftReflexes 的目標減 5）
    public const int DodgePenalty = 5;

    // 暴擊時穿透加值與上限多多少（Qud 的 Rifle.GetWeaponCriticalModifier，弓也算這一類）
    public const int CriticalPenetration = 2;

    private const int Reach = 200;

    // 2d20 擲出 roll 時的偏移角度（度）：|roll−21|−瞄準屬性修正，最小 0；roll 小於 25 往一邊偏，其餘往另一邊
    public static int Variance(int roll, int aimMod)
    {
        var v = Math.Max(0, Math.Abs(roll - 21) - aimMod);
        return roll < 25 ? -v : v;
    }

    // 擲一次總偏移角度：2d20 的偏移，加上武器的 ±WeaponAccuracy，身邊有兩個以上敵人時一半機率再加 ±23
    public static int RollAngle(int aimMod, int accuracy, bool engaged, Random rng)
    {
        var angle = Variance(rng.Next(1, 21) + rng.Next(1, 21), aimMod) + rng.Next(-accuracy, accuracy + 1);
        if (engaged && rng.Next(100) < EngagedPercent) angle += rng.Next(-EngagedSpread, EngagedSpread + 1);
        return angle;
    }

    // 總偏移角度的機率分布（跟 RollAngle 擲出來的一樣），算命中率用
    public static Dictionary<int, double> AngleOdds(int aimMod, int accuracy, bool engaged)
    {
        var odds = new Dictionary<int, double>();
        for (var a = 1; a <= 20; a++)
            for (var b = 1; b <= 20; b++)
                Add(odds, Variance(a + b, aimMod), 1.0 / 400);
        odds = Spread(odds, accuracy, 1);
        if (!engaged) return odds;
        var spread = Spread(odds, EngagedSpread, EngagedPercent / 100.0);
        foreach (var (k, p) in odds) Add(spread, k, p * (1 - EngagedPercent / 100.0));
        return spread;
    }

    private static Dictionary<int, double> Spread(Dictionary<int, double> odds, int width, double share)
    {
        var result = new Dictionary<int, double>();
        foreach (var (k, p) in odds)
            for (var d = -width; d <= width; d++)
                Add(result, k + d, p * share / (2 * width + 1));
        return result;
    }

    private static void Add(Dictionary<int, double> d, int k, double p) => d[k] = d.GetValueOrDefault(k) + p;

    // 箭從 (sx, sy) 朝 (tx, ty) 再偏 degrees 度飛出去時經過的格子（不含起點），到地圖邊緣為止。
    // 不偏時一定經過 (tx, ty)
    public static List<(int x, int y)> Path(int sx, int sy, int tx, int ty, int degrees)
    {
        int dx = tx - sx, dy = ty - sy, ex, ey;
        if (degrees == 0)
        {
            var times = Reach / Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy))) + 1;
            (ex, ey) = (sx + dx * times, sy + dy * times);
        }
        else
        {
            var r = degrees * Math.PI / 180;
            var len = Math.Sqrt(dx * dx + dy * dy);
            ex = sx + (int)Math.Round((dx * Math.Cos(r) - dy * Math.Sin(r)) / len * Reach);
            ey = sy + (int)Math.Round((dx * Math.Sin(r) + dy * Math.Cos(r)) / len * Reach);
        }
        var cells = new List<(int x, int y)>();
        int ax = Math.Abs(ex - sx), ay = -Math.Abs(ey - sy), stepX = sx < ex ? 1 : -1, stepY = sy < ey ? 1 : -1;
        int err = ax + ay, x = sx, y = sy;
        while (true)
        {
            var e2 = 2 * err;
            if (e2 >= ay) { err += ay; x += stepX; }
            if (e2 <= ax) { err += ax; y += stepY; }
            if (!Zone.Inside(x, y)) return cells;
            cells.Add((x, y));
        }
    }

    // 擋箭的東西：牆、樹這類實心的（深水不擋），還有關著的門
    public static bool Blocks(Zone zone, int x, int y) =>
        zone.ObjectsAt(x, y).Any(o => !o.IsCreature && !o.IsWater && (o.GetPart<Physics>()?.Solid == true || o.GetPart<Door>() is { Open: false }));

    // 這一格擋下飛行物的機率（S10）：每個有 MissileCover 的東西各擲一次，全部沒擋到才算過去。回傳過去的機率（0～1）
    public static double CoverSurvive(Zone zone, int x, int y)
    {
        var survive = 1.0;
        foreach (var o in zone.ObjectsAt(x, y))
            if (o.GetPart<MissileCover>() is { Percent: > 0 } cover)
                survive *= 1 - Math.Clamp(cover.Percent, 0, 100) / 100.0;
        return survive;
    }

    // 飛行物進到那一格：對那格每樣有 MissileCover 的東西擲一次，擋到的回傳那一樣東西（沒有就 null）
    public static GameObject? FindCoverHit(Zone zone, int x, int y, Random rng)
    {
        foreach (var o in zone.ObjectsAt(x, y))
            if (o.GetPart<MissileCover>() is { Percent: > 0 } cover && rng.Next(100) < cover.Percent) return o;
        return null;
    }

    // 射中這個目標的機率（%）：Qud 是 1d20 大於 閃避值−5，擲出 20 必中；走不動的（睡著、昏迷、麻痺、卡住）閃不掉，當成 −100
    public static int DodgeCheckPercent(GameObject shooter, GameObject target) =>
        MeleeCombat.HitPercent(shooter.ToHitFromEffects, target.IsMobile ? target.DodgeValue - DodgePenalty : ImmobileDodge);

    private const int ImmobileDodge = -100;

    // 瞄準 target 時射中它的機率（%）：每種偏移角度的路線上，箭先要沒被擋住、前面的生物都閃過，碰到 target 再判定閃避
    public static int AimPercent(Zone zone, GameObject shooter, GameObject target, Dictionary<int, double> odds)
    {
        var reach = 0.0;
        foreach (var (angle, p) in odds)
        {
            var carry = p;
            foreach (var (x, y) in Path(shooter.X, shooter.Y, target.X, target.Y, angle))
            {
                // 掩護（S10）：這一格每個有 MissileCover 的東西沒擋到的機率
                carry *= CoverSurvive(zone, x, y);
                if (carry <= 0) break;
                if (zone.CreatureAt(x, y) is { } c && c != shooter)
                {
                    if (c == target) { reach += carry; break; }
                    carry *= 1 - DodgeCheckPercent(shooter, c) / 100.0;
                }
                if (Blocks(zone, x, y)) break;
            }
        }
        return (int)Math.Round(reach * DodgeCheckPercent(shooter, target));
    }

    // 讓箭沿路線飛，判定碰到的第一個沒閃過的生物；只算結果，不扣生命
    public static MissileResult Fly(Zone zone, GameObject shooter, MissileWeapon weapon, Ammo ammo, List<(int x, int y)> path, Random rng)
    {
        GameObject? dodger = null;
        var end = path.Count > 0 ? path[^1] : (shooter.X, shooter.Y);
        foreach (var (x, y) in path)
        {
            // 掩護（S10）：先看那格有沒有東西擋下，擋到就打在它身上
            if (FindCoverHit(zone, x, y, rng) is { } cover)
                return Strike(shooter, cover, weapon, ammo, false, (x, y), rng) with { Cover = true };
            if (zone.CreatureAt(x, y) is { } c && c != shooter)
            {
                var roll = rng.Next(100);
                if (roll < DodgeCheckPercent(shooter, c)) return Strike(shooter, c, weapon, ammo, roll < MeleeCombat.CriticalPercentOf(weapon.CritBonus), (x, y), rng);
                dodger ??= c;
            }
            if (Blocks(zone, x, y)) { end = (x, y); break; }
        }
        return new MissileResult(dodger, end, false, false, 0, 0, 0);
    }

    // 射中之後的穿透與傷害：加值＝箭的 BasePenetration（加上 PenetrationStat 的修正），最多到 BasePenetration＋StrengthPenetration
    private static MissileResult Strike(GameObject shooter, GameObject target, MissileWeapon weapon, Ammo ammo, bool critical, (int, int) at, Random rng)
    {
        var extra = target.PenetrationTaken + weapon.PenetrationBonus + (critical ? CriticalPenetration : 0);
        var bonus = ammo.BasePenetration + extra + (weapon.PenetrationStat == "" ? 0 : shooter.StatMod(weapon.PenetrationStat));
        var maxBonus = ammo.BasePenetration + extra + ammo.StrengthPenetration;
        var armor = target.ArmorValue;
        var penPercent = MeleeCombat.PenetrationPercent(bonus, maxBonus, armor);
        var penetrations = MeleeCombat.RollPenetrations(bonus, maxBonus, armor, rng);
        var damage = 0;
        for (var i = 0; i < penetrations; i++) damage += rng.Next(ammo.MinDamage + weapon.MinDamageBonus, ammo.MaxDamage + weapon.MaxDamageBonus + 1);
        return new MissileResult(target, at, true, critical, penetrations, damage, penPercent);
    }
}
