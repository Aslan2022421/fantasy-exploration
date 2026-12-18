namespace FantasyExploration.Engine;

// 攻擊：用主手（右手，空著就用左手，都空就用天生武器）打一次；兩手都有武器時，有機會用左手再打一次
public sealed partial class GameState
{
    private void Attack(GameObject attacker, GameObject target)
    {
        Target = attacker == Player ? target : attacker;
        var right = attacker.GetPart<Body>()?.In("RightHand");
        var left = attacker.GetPart<Body>()?.In("LeftHand");
        Strike(attacker, target, right ?? left ?? attacker, "");
        if (right != null && left != null && !target.IsDead && rng.Next(100) < MeleeCombat.OffhandPercent)
            Strike(attacker, target, left, "左手的");
    }

    // 打一下；訊息寫出武器、格擋、穿透次數、傷害，以及命中率與穿透率
    private void Strike(GameObject attacker, GameObject target, GameObject weaponObject, string hand)
    {
        if (weaponObject.GetPart<MeleeWeapon>() is not { } weapon) return;
        var who = weaponObject == attacker ? attacker.Name : $"{attacker.Name}用{hand}{weaponObject.Name}";
        var hit = MeleeCombat.Resolve(attacker, target, weapon, rng);
        Marks.Add(new HitMark(target.X, target.Y, !hit.Hit ? HitKind.Miss : hit.Penetrations == 0 ? HitKind.NoPenetration : HitKind.Penetrated));
        if (!hit.Hit)
        {
            Log.Add($"{who}沒{weapon.Verb}中{target.Name}。[命中率 {hit.HitPercent}%]");
            return;
        }
        if (hit.Blocked > 0) Log.Add($"{target.Name}用盾擋了一下，護甲值 +{hit.Blocked}。");
        var check = $"[命中率 {hit.HitPercent}%，穿透率 {hit.PenetrationPercent}%]";
        var blow = $"{who}{weapon.Verb}中{target.Name}{(hit.Critical ? "要害" : "")}";
        if (hit.Penetrations == 0)
        {
            Log.Add($"{blow}，沒有穿透護甲。{check}");
            return;
        }
        var e = TakeDamageEvent.FromPool();
        e.Attacker = attacker;
        e.Damage = hit.Damage;
        target.FireEvent(e);
        Log.Add($"{blow}，穿透 {hit.Penetrations} 次，造成 {e.Damage} 點傷害。{check}");
        e.Return();
        if (target == Player || !target.IsDead) return;
        Log.Add($"{target.Name}死了。");
        if (attacker == Player) CountKill(target);
    }
}
