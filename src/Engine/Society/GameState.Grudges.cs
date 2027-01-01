namespace FantasyExploration.Engine;

// 為了什麼求援（照 Qud 的 HelpCause）：被打、死前被激怒過、一下就死了、闖入（動別人的東西）、偷竊
public enum HelpCause { Assault, Murder, Killed, Trespass, Theft }

// 記恨與求援（照 Qud 的 Brain.Attacked、AIHelpBroadcastEvent、FriendlyFireIncident）
public sealed partial class GameState
{
    // 求援傳多遠；聽到的人離攻擊者這麼近才會馬上動手
    internal const int HelpRadius = 20;

    // target 被 attacker 打了：還沒敵對才記恨並求援，已經敵對就不再累加；敵對就去打他，正在打別人的話排進等候名單。
    // 近戰不管打沒打中都算，射箭與投擲要真的受傷
    internal void Attacked(GameObject target, GameObject attacker)
    {
        // 打人的可能已經被彈回來的傷害弄死了
        if (target == attacker || !attacker.IsCreature || target.IsDead || attacker.IsDead || SameParty(target, attacker)) return;
        if (target == Player)
        {
            CallForHelp(Player, attacker, HelpCause.Assault);
            return;
        }
        if (target.GetPart<Brain>() is not { } brain) return;
        if (AttitudeOf(target, attacker) != Attitude.Hostile)
        {
            brain.AddOpinion(attacker, OpinionKind.Attack, TurnNow);
            if (attacker == Player && IsHostile(target)) Log.Add($"{target.Name}被激怒了。");
            CallForHelp(target, attacker, HelpCause.Assault);
        }
        if (AttitudeOf(target, attacker) == Attitude.Hostile) WantToKill(target, attacker);
        // 冒險者叫同伴去打的，算冒險者打的（使用者定，Qud 不算）
        if (WasOrdered(attacker, TargetIdOf(target)) && !IsHostile(target)) Attacked(target, Player);
    }

    // caller（被打、死掉的生物，或被動了的東西）向周圍求援：20 格內看得到那裡的生物各自判斷。at 是牠已經不在地圖上時原本的位置。
    // 冒險者惹到的，有人翻臉就寫一行
    internal void CallForHelp(GameObject caller, GameObject attacker, HelpCause cause, (Zone zone, int x, int y)? at = null, double magnitude = 1)
    {
        if ((at ?? caller.GroundSpot()) is not var (zone, x, y)) return;
        var near = zone.Creatures.Where(o => o != caller && o != attacker && o != Player && !o.IsDead && o.HasPart<Brain>()
            && Math.Max(Math.Abs(o.X - x), Math.Abs(o.Y - y)) <= HelpRadius).ToList();
        if (near.Count == 0) return;
        // 方形範圍的角落離得比 20 格遠
        var sight = Fov.Compute(zone, x, y, HelpRadius * 3 / 2);
        var turned = false;
        foreach (var o in near.Where(o => sight[o.X, o.Y]))
        {
            var before = AttitudeOf(o, attacker);
            Hear(o, caller, attacker, cause, magnitude);
            turned |= attacker == Player && before != Attitude.Hostile && IsHostile(o);
        }
        if (!turned) return;
        Log.Add(cause is HelpCause.Trespass or HelpCause.Theft ? "看到的人把你當成敵人了。" : $"{caller.BaseName}的同伴也把你當成敵人了。");
    }

    // 聽到求援的人怎麼做。正在打別人的不理；睡著的先醒來，這次不幫；跟攻擊者同派的不幫
    private void Hear(GameObject o, GameObject caller, GameObject attacker, HelpCause cause, double magnitude)
    {
        var brain = o.GetPart<Brain>()!;
        if (HasTarget(brain)) return;
        if (o.GetEffect<AsleepEffect>() is { } sleep)
        {
            o.RemoveEffect(sleep);
            return;
        }
        if (SameFaction(o, attacker) || SameParty(o, attacker)) return;
        OpinionKind kind;
        if (cause is HelpCause.Trespass or HelpCause.Theft)
        {
            if (caller.Owner.Length == 0 || brain.Faction != caller.Owner) return;
            kind = cause == HelpCause.Theft ? OpinionKind.Theft : OpinionKind.Trespass;
            brain.AddOpinion(attacker, kind, TurnNow, magnitude);
        }
        else
        {
            // 要喜歡求援的那一個，而且不輸給攻擊者；死前沒被激怒過的，只有同派來報仇
            var feeling = FeelingOf(o, caller);
            if (feeling < FriendlyFrom || !(cause != HelpCause.Killed && feeling >= FeelingOf(o, attacker) || cause != HelpCause.Assault && SameFaction(o, caller))) return;
            kind = cause == HelpCause.Assault ? OpinionKind.AttackAlly : OpinionKind.KilledAlly;
            if (AttitudeOf(o, attacker) != Attitude.Hostile) brain.AddOpinion(attacker, kind, TurnNow, magnitude);
        }
        if (AttitudeOf(o, attacker) == Attitude.Hostile && !Shuns(o, attacker) && attacker.Zone == o.Zone
            && Math.Max(Math.Abs(o.X - attacker.X), Math.Abs(o.Y - attacker.Y)) <= MaxSpotRadius) WantToKill(o, attacker);
    }

    // 同伴離開了原本的派系
    internal static bool SameFaction(GameObject a, GameObject b) => !a.IsCompanion && !b.IsCompanion &&
        a.GetPart<Brain>() is { Faction.Length: > 0 } brain && b.GetPart<Brain>()?.Faction == brain.Faction;

    // 有生物死了：看到的人來報仇（Brain.HandleEvent(BeforeDeathRemovalEvent)）
    internal void Avenge(GameObject dead, GameObject killer, Zone where)
    {
        if (dead.GetPart<Brain>() is not { } brain || !killer.IsCreature || killer == dead || SameParty(dead, killer)) return;
        CallForHelp(dead, killer, brain.HasOpinion(killer, OpinionKind.Attack) ? HelpCause.Murder : HelpCause.Killed, (where, dead.X, dead.Y));
    }

    // ---- 意外打到 ----

    // attacker 意外打到 o（不是瞄準牠），o 會不會翻臉。已經敵對、智力不到 7 的直接翻臉；其他的看被傷過幾次：
    // 冒險者傷友好的 5 次、中立的 3 次必翻，生物之間是 20 次、5 次；還沒到的，每次有（次數＋1）÷ 401（中立 201；生物之間 1001、401）的機率
    public bool Mishap(GameObject o, GameObject attacker, bool hurt)
    {
        if (o.GetPart<Brain>() is not { } brain || SameParty(o, attacker)) return false;
        var attitude = AttitudeOf(o, attacker);
        if (attitude == Attitude.Hostile || o.Stat(Stats.Intelligence) < 7) return true;
        var times = brain.CountMishap(attacker, hurt);
        var (sure, sides) = (attitude == Attitude.Friendly, attacker == Player) switch
        {
            (true, true) => (5, 401),
            (false, true) => (3, 201),
            (true, false) => (20, 1001),
            _ => (5, 401),
        };
        return times >= sure || rng.Next(sides) <= times;
    }

    // 射箭時：瞄準的那一個還沒敵對，或是箭會先經過別人，各記一筆「意外打到」（MissileWeapon.FireEvent）。
    // 回傳這一箭算是瞄準誰：那一格的生物，沒有的話是路上第一個
    internal GameObject? AimAnnoys(GameObject shooter, int x, int y)
    {
        var aimed = Zone.CreatureAt(x, y);
        if (aimed != null && !SameParty(aimed, shooter) && AttitudeOf(aimed, shooter) != Attitude.Hostile) aimed.GetPart<Brain>()?.AddOpinion(shooter, OpinionKind.FriendlyFire, TurnNow);
        foreach (var c in MissileCombat.Path(shooter.X, shooter.Y, x, y, 0))
        {
            if (MissileCombat.Blocks(Zone, c.x, c.y)) break;
            if (Zone.CreatureAt(c.x, c.y) is { } first && first != shooter)
            {
                if (first != aimed && AttitudeOf(first, shooter) != Attitude.Hostile && Mishap(first, shooter, hurt: false))
                    first.GetPart<Brain>()!.AddOpinion(shooter, OpinionKind.FriendlyFire, TurnNow);
                return aimed ?? first;
            }
            if (c == (x, y)) break;
        }
        return aimed;
    }

    // 箭或投擲物讓 victim 受了傷：瞄準牠的就是被打；意外的照 Mishap 看會不會翻臉
    internal void HurtFromAfar(GameObject victim, GameObject attacker, GameObject? aimed)
    {
        if (victim.IsDead || attacker.IsDead || victim == attacker) return;
        if (victim == aimed || victim == Player || Mishap(victim, attacker, hurt: true)) Attacked(victim, attacker);
    }
}
