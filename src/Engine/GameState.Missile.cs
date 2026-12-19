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

    private GameObject? AmmoFor(MissileWeapon w) => Bag.Objects.FirstOrDefault(o => o.GetPart<Ammo>()?.Kind == w.AmmoKind);

    // 不能射的原因；可以射就是 null
    public string? CannotFire()
    {
        if (PlayerDead) return "你倒下了。";
        if (MissileWeaponObject?.GetPart<MissileWeapon>() is not { } w) return "你沒有裝備遠程武器。";
        return AmmoFor(w) == null ? $"你沒有{w.AmmoName}了。" : null;
    }

    // 身邊有兩個以上敵人（照 Qud：這時射擊有一半機率再偏 ±23 度）
    public bool Engaged => Neighbors(Player.X, Player.Y).Count(p => Zone.CreatureAt(p.x, p.y)?.GetPart<Brain>()?.Hostile == true) >= 2;

    // 瞄準時先對著誰（照 Qud 的 MissileWeapon.ShowPicker）：目前的目標還活著、在這一區就是它；
    // 沒有的話是看得到的敵人裡最近的
    public GameObject? DefaultAimTarget => Target is { IsDead: false } t && t.Zone == Zone ? t : NearestVisibleFoe;

    public GameObject? NearestVisibleFoe => Zone.AllObjects()
        .Where(o => o.IsCreature && !o.IsDead && o.GetPart<Brain>()?.Hostile == true && Visible[o.X, o.Y])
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
        if (--arrow.Count <= 0) Bag.Objects.Remove(arrowObject);
        if (aimed.Target != null) Target = aimed.Target;

        var angle = MissileCombat.RollAngle(Player.StatMod(bow.AimStat), bow.WeaponAccuracy, Engaged, rng);
        var shot = MissileCombat.Fly(Zone, Player, bow, arrow, MissileCombat.Path(Player.X, Player.Y, x, y, angle), rng);
        var name = arrowObject.GetPart<Render>()?.DisplayName ?? bow.AmmoName;
        var aimNote = aimed.Target != null ? $"[命中率 {aimed.Percent}%]" : "";
        if (shot.Victim is not { } victim)
            Log.Add($"{name}沒有射中任何東西。{aimNote}");
        else
        {
            if (shot.Hit && Target == null && victim.GetPart<Brain>()?.Hostile == true && Visible[victim.X, victim.Y]) Target = victim;
            Provoke(victim);
            if (!shot.Hit)
            {
                Marks.Add(new HitMark(victim.X, victim.Y, HitKind.Miss));
                Log.Add($"{name}從{victim.Name}身邊飛過。{aimNote}");
            }
            else ShotHits(bowObject, bow, victim, shot, aimed.Target == victim ? aimed.Percent : -1);
        }
        Spend(ActionManager.ActionCost);
    }

    private void ShotHits(GameObject bowObject, MissileWeapon bow, GameObject victim, MissileResult shot, int aimPercent)
    {
        var check = aimPercent >= 0 ? $"[命中率 {aimPercent}%，穿透率 {shot.PenetrationPercent}%]" : $"[穿透率 {shot.PenetrationPercent}%]";
        var blow = $"你用{bowObject.Name}{bow.Verb}中{victim.Name}{(shot.Critical ? "要害" : "")}";
        if (shot.Penetrations == 0)
        {
            Marks.Add(new HitMark(victim.X, victim.Y, HitKind.NoPenetration));
            Log.Add($"{blow}，沒有穿透護甲。{check}");
            return;
        }
        Marks.Add(new HitMark(victim.X, victim.Y, HitKind.Penetrated, shot.Penetrations));
        var e = TakeDamageEvent.FromPool();
        e.Attacker = Player;
        e.Damage = shot.Damage;
        victim.FireEvent(e);
        Log.Add($"{blow}，穿透 {shot.Penetrations} 次，造成 {e.Damage} 點傷害。{check}");
        e.Return();
        if (!victim.IsDead) return;
        Log.Add($"{victim.Name}死了。");
        CountKill(victim);
    }
}
