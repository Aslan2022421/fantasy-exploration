namespace FantasyExploration.Engine;

// 命中結果的圖示（照 Qud）：沒中是空心圓、中了沒穿透是實心圓（被盾擋下是綠色）、穿透是心形照穿透次數變色，畫在被打的那一格上方
public enum HitKind { Miss, NoPenetration, Penetrated }
public readonly record struct HitMark(int X, int Y, HitKind Kind, int Penetrations = 0, bool Blocked = false)
{
    public static HitMark FromMelee(int x, int y, MeleeResult hit) =>
        new(x, y, !hit.Hit ? HitKind.Miss : hit.Penetrations == 0 ? HitKind.NoPenetration : HitKind.Penetrated,
            hit.Penetrations, hit.BlockedByShield);
}

// 冒險者射擊：遠程武器裝在右手遠程，空著才取左手遠程；箭放在背包；射一發花一個動作、用掉一支箭
public sealed partial class GameState
{
    // 這個動作裡誰被打、結果如何；畫面畫完就清掉
    public List<HitMark> Marks { get; } = new();

    public GameObject? MissileWeaponObject => Body.In(Body.RightMissileSlot) ?? Body.In(Body.LeftMissileSlot);

    // 這把弓現在會射的箭（T3）：有指定就用指定那一種，沒指定或背包裡用完了就用背包裡第一種
    public GameObject? AmmoFor(MissileWeapon w)
    {
        var arrows = Bag.Objects.Where(o => o.GetPart<Ammo>()?.Kind == w.AmmoKind).ToList();
        return w.LoadedAmmo.Length > 0
            ? arrows.FirstOrDefault(o => o.Blueprint == w.LoadedAmmo) ?? arrows.FirstOrDefault()
            : arrows.FirstOrDefault();
    }

    // 背包裡能裝進這把弓的箭（一種一項）：藍圖名、顯示名稱、幾支
    public List<(string Blueprint, string Name, int Count)> AmmoChoices(GameObject bowObject)
    {
        if (bowObject.GetPart<MissileWeapon>() is not { } w) return new();
        return Bag.Objects.Where(o => o.GetPart<Ammo>()?.Kind == w.AmmoKind)
            .GroupBy(o => o.Blueprint)
            .Select(g => (g.Key, GameObjectFactory.NameOf(g.Key), g.Sum(o => o.Count)))
            .ToList();
    }

    // 指定這把弓裝上哪一種箭（T3）：要背包裡有這一種，花一個動作
    public bool LoadAmmo(GameObject bowObject, string blueprint)
    {
        if (PlayerDead || bowObject.GetPart<MissileWeapon>() is not { } bow) return false;
        var arrow = Bag.Objects.FirstOrDefault(o => o.Blueprint == blueprint && o.GetPart<Ammo>()?.Kind == bow.AmmoKind);
        if (arrow == null)
        {
            Log.Add("背包裡沒有那一種箭。");
            return false;
        }
        bow.LoadedAmmo = blueprint;
        Log.Add($"你把{bowObject.BaseName}裝上{arrow.GetPart<Render>()?.DisplayName ?? blueprint}。");
        Spend(ActionManager.ActionCost);
        return true;
    }

    // 卸下箭就是清掉指定，不花時間（T3）
    public void UnloadAmmo(GameObject bowObject)
    {
        if (bowObject.GetPart<MissileWeapon>() is not { LoadedAmmo.Length: > 0 } bow) return;
        bow.LoadedAmmo = "";
        Log.Add($"你卸下了{bowObject.BaseName}上的箭。");
    }

    // 不能射的原因；可以射就是 null
    public string? CannotFire()
    {
        if (PlayerDead) return "你倒下了。";
        if (OnWorldMap) return "在世界地圖上不能射擊。";
        if (MissileWeaponObject is not { } bowObject || bowObject.GetPart<MissileWeapon>() is not { } w) return "你沒有裝備遠程武器。";
        if (bowObject.IsBusted) return $"{bowObject.BaseName}，不能射擊。";
        return AmmoFor(w) == null ? $"你沒有{w.AmmoName}了。" : null;
    }

    // 身邊有兩個以上敵人（照 Qud：這時射擊有一半機率再偏 ±23 度）
    public bool Engaged => Neighbors(Player.X, Player.Y).Count(p => IsHostile(Zone.CreatureAt(p.x, p.y))) >= 2;

    // 瞄準時先對著誰（照 Qud 的 MissileWeapon.ShowPicker）：目前的目標還活著、在這一區就是它；
    // 沒有的話是看得到的敵人裡最近的
    // 牠站在暗處看不到、或失明時，不知道牠在哪，不對著牠
    public GameObject? DefaultAimTarget => Target is { IsDead: false } t && t.Zone == Zone && Visible[t.X, t.Y] ? t : NearestVisibleFoe;

    public GameObject? NearestVisibleFoe => Zone.Creatures
        .Where(o => IsFoe(o) && Visible[o.X, o.Y])
        .MinBy(o => Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)));

    // 瞄準 (x, y)：不偏時箭飛過的格子（到目標或第一個擋住的地方為止），那格看得到的生物，以及射中它的機率（%）
    public (List<(int x, int y)> Line, GameObject? Target, int Percent) Aim(int x, int y)
    {
        var line = new List<(int x, int y)>();
        if ((x, y) == (Player.X, Player.Y)) return (line, null, 0);
        foreach (var c in MissileCombat.Path(Player.X, Player.Y, x, y, 0))
        {
            line.Add(c);
            if (c == (x, y) || MissileCombat.Blocks(Zone, c.x, c.y)) break;
        }
        var target = Visible[x, y] ? Zone.CreatureAt(x, y) : null;
        if (target == null || MissileWeaponObject?.GetPart<MissileWeapon>() is not { } w) return (line, target, 0);
        var odds = MissileCombat.AngleOdds(Player.StatMod(w.AimStat), w.WeaponAccuracy, Engaged);
        return (line, target, MissileCombat.AimPercent(Zone, Player, target, odds));
    }

    // 朝 (x, y) 射一發。目前的目標照 Qud（MissileWeapon.FireEvent、MissileHit）：瞄準的那格有看得到的生物，
    // 射出時牠就是目前的目標，射沒射中都一樣；箭打中的是別的生物時，只有原本沒有目標、牠又是看得到的敵人才換成牠
    public void Fire(int x, int y)
    {
        if (CannotFire() is { } why) { Log.Add(why); return; }
        if ((x, y) == (Player.X, Player.Y)) return;
        var bowObject = MissileWeaponObject!;
        var bow = bowObject.GetPart<MissileWeapon>()!;
        var arrowObject = AmmoFor(bow)!;
        var arrow = arrowObject.GetPart<Ammo>()!;
        var aimed = Aim(x, y);
        var apparent = AimAnnoys(Player, x, y);
        UseOne(Bag, arrowObject);
        if (aimed.Target != null) Target = aimed.Target;

        var angle = MissileCombat.RollAngle(Player.StatMod(bow.AimStat), bow.WeaponAccuracy, Engaged, rng);
        var shot = MissileCombat.Fly(Zone, Player, bow, arrow, MissileCombat.Path(Player.X, Player.Y, x, y, angle), rng);
        var name = arrowObject.GetPart<Render>()?.DisplayName ?? bow.AmmoName;
        var aimNote = aimed.Target != null ? $"[命中率 {aimed.Percent}%]" : "";
        if (shot.Victim is not { } victim)
            Log.Add($"{name}沒有射中任何東西。{aimNote}");
        else
        {
            if (shot.Hit && Target == null && IsHostile(victim) && Visible[victim.X, victim.Y]) Target = victim;
            Alert(victim);
            if (!shot.Hit)
            {
                Marks.Add(new HitMark(victim.X, victim.Y, HitKind.Miss));
                Log.Add($"{name}從{victim.Name}身邊飛過。{aimNote}");
            }
            else {
                ShotHits(bowObject, bow, victim, shot, aimed.Target == victim ? aimed.Percent : -1, Stray(victim, apparent, (x, y)));
                if (shot.Penetrations > 0) HurtFromAfar(victim, Player, apparent);
            }
        }
        Spend(ActionManager.ActionCost);
    }

    // 打到的不是瞄準的那一個、也不在瞄準的那一格：傷害標成意外（MissileWeapon.MissileHit）
    private static HashSet<string>? Stray(GameObject victim, GameObject? aimed, (int x, int y) at) =>
        victim == aimed || (victim.X, victim.Y) == at ? null : new() { DamageTags.Accidental };

    // 用掉一疊裡的一個，用光就從背包拿掉
    private static void UseOne(Inventory bag, GameObject item)
    {
        if (item.GetPart<Stacker>() is { Count: > 1 } pile) pile.Count--;
        else bag.Objects.Remove(item);
    }

    // 敵人身上的遠程武器：先找裝備在遠程武器欄的，沒有身體部位的找背包裡的
    internal static GameObject? EnemyMissileWeapon(GameObject c)
    {
        if (c.GetPart<Body>() is { } body && (body.In(Body.RightMissileSlot) ?? body.In(Body.LeftMissileSlot)) is { } equipped)
            return equipped;
        return c.GetPart<Inventory>()?.Objects.FirstOrDefault(o => o.HasPart<MissileWeapon>());
    }

    internal static GameObject? EnemyAmmo(GameObject c, MissileWeapon w) =>
        c.GetPart<Inventory>()?.Objects.FirstOrDefault(o => o.GetPart<Ammo>()?.Kind == w.AmmoKind);

    // 敵人最遠射幾格（Qud 的 Brain.MaxMissileRange）
    internal const int MissileReach = 80;

    // 敵人射一發（照 Qud 的 Kill.TakeAction、TryMissileWeapon）：用 MissileCombat 同一套判定。
    // 條件：距離 80 以內、箭的直線路線上沒有牠不敵對的生物、
    // 沒有牆、樹、關著的門擋住，背包裡要有箭；
    // 不能射就回傳 false，輪到牠時照舊走近。相鄰的近戰不走這個
    internal bool TryEnemyShot(GameObject c, GameObject target)
    {
        if (Steps(c, target) > MissileReach) return false;
        if (EnemyMissileWeapon(c) is not { } bowObject || bowObject.GetPart<MissileWeapon>() is not { } bow) return false;
        if (bowObject.IsBusted) return false;
        var arrowObject = EnemyAmmo(c, bow);
        if (arrowObject?.GetPart<Ammo>() is not { } ammo) return false;
        if (!ClearLine(c, target)) return false;
        // 瞄準還沒敵對的（狼射山羊那樣），牠先記一筆意外打到（MissileWeapon.FireEvent）
        if (AttitudeOf(target, c) != Attitude.Hostile) target.GetPart<Brain>()?.AddOpinion(c, OpinionKind.FriendlyFire, TurnNow);
        UseOne(c.GetPart<Inventory>()!, arrowObject);
        var angle = MissileCombat.RollAngle(c.StatMod(bow.AimStat), bow.WeaponAccuracy, false, rng);
        var shot = MissileCombat.Fly(c.Zone!, c, bow, ammo, MissileCombat.Path(c.X, c.Y, target.X, target.Y, angle), rng);
        var name = arrowObject.GetPart<Render>()?.DisplayName ?? bow.AmmoName;
        if (shot.Victim is not { } victim)
        {
            if (Witnessed(c, target)) Log.Add($"{c.Name}的{name}沒有射中任何東西。");
        }
        else if (!shot.Hit)
        {
            if (c.Zone == Zone) Marks.Add(new HitMark(victim.X, victim.Y, HitKind.Miss));
            if (Witnessed(c, victim)) Log.Add($"{c.Name}的{name}從{victim.Name}身邊飛過。");
        }
        else
        {
            EnemyShotHits(c, bowObject, bow, victim, shot, Stray(victim, target, (target.X, target.Y)));
            if (shot.Penetrations > 0) HurtFromAfar(victim, c, target);
        }
        return true;
    }

    // 敵人射中：訊息照冒險者射擊的寫法（「哥布林用短弓射中你……」）；沒有命中率，因為敵人沒有在瞄準
    private void EnemyShotHits(GameObject shooter, GameObject bowObject, MissileWeapon bow, GameObject victim, MissileResult shot, HashSet<string>? tags)
    {
        ReachedTarget(shooter, victim);
        void Tell(string line) { if (Witnessed(shooter, victim)) AddLine(line); }
        var check = $"[穿透率 {shot.PenetrationPercent}%]";
        var blow = shot.Cover
            ? $"{shooter.Name}用{bowObject.Name}{bow.Verb}在擋路的{victim.Name}上"
            : $"{shooter.Name}用{bowObject.Name}{bow.Verb}中{victim.Name}{(shot.Critical ? "要害" : "")}";
        if (shot.Critical && !shot.Cover) FloatCritical(victim);
        if (shot.Penetrations == 0)
        {
            if (shooter.Zone == Zone) Marks.Add(new HitMark(victim.X, victim.Y, HitKind.NoPenetration));
            Tell(LogColor.Mark(victim == Player ? 'g' : LogColor.Default, $"{blow}，沒有穿透護甲。{check}"));
            return;
        }
        if (shooter.Zone == Zone) Marks.Add(new HitMark(victim.X, victim.Y, HitKind.Penetrated, shot.Penetrations));
        Damage.Deal(victim, shot.Damage, shooter, tags, bowObject,
            dealt => Tell(LogColor.Mark(victim == Player ? 'r' : LogColor.Default, $"{blow}，穿透 {shot.Penetrations} 次，造成 {dealt} 點傷害。{check}")));
    }

    private void ShotHits(GameObject bowObject, MissileWeapon bow, GameObject victim, MissileResult shot, int aimPercent, HashSet<string>? tags)
    {
        var check = aimPercent >= 0 ? $"[命中率 {aimPercent}%，穿透率 {shot.PenetrationPercent}%]" : $"[穿透率 {shot.PenetrationPercent}%]";
        var blow = shot.Cover
            ? $"你用{bowObject.Name}{bow.Verb}在擋路的{victim.Name}上"
            : $"你用{bowObject.Name}{bow.Verb}中{victim.Name}{(shot.Critical ? "要害" : "")}";
        if (shot.Critical && !shot.Cover) FloatCritical(victim);
        if (shot.Penetrations == 0)
        {
            Marks.Add(new HitMark(victim.X, victim.Y, HitKind.NoPenetration));
            AddLine(LogColor.Mark('r', $"{blow}，沒有穿透護甲。{check}"));
            if (!shot.Cover) Behead(Player, victim);
            return;
        }
        Marks.Add(new HitMark(victim.X, victim.Y, HitKind.Penetrated, shot.Penetrations));
        var fumbled = Fatigue.Fumbles(Player, rng);
        if (fumbled) blow += "，但是失手了";
        Damage.Deal(victim, fumbled ? Fatigue.Fumbled(shot.Damage) : shot.Damage, Player, tags, bowObject,
            dealt => AddLine(LogColor.Mark(LogColor.OfPenetrations(shot.Penetrations), $"{blow}，穿透 {shot.Penetrations} 次，造成 {dealt} 點傷害。{check}")));
        if (!shot.Cover && !fumbled) Behead(Player, victim);
    }
}
