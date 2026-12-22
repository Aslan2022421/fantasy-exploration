namespace FantasyExploration.Engine;

// 自動攻擊（S6，Ctrl＋A）：對目前的目標一直走近並打。
// 沒有目標、目標不是敵人、看不到、走不到就停並寫原因；按鍵與不能行動照樣會停（S2 共用）。
// 打鬥中目標和被打都不算「看到敵人／受傷」中斷，不然一打就停
public sealed partial class GameState
{
    public bool StartAutoAttack()
    {
        if (PlayerDead) return false;
        if (Target is { } far && !Beside(far) && BlockedByEnclosure()) return false;
        var why = AttackBlocked(out _);
        if (why != "")
        {
            Log.Add(why);
            return false;
        }
        walkBlocked.Clear();
        BeginAuto(AutoKind.AutoAttack);
        return true;
    }

    // 不能開始自動攻擊的原因（可以攻擊時是空字串）；target 是目前的目標
    private string AttackBlocked(out GameObject? target)
    {
        target = Target;
        if (target is not { IsDead: false } t || t.Zone != Zone) return "你沒有目標。";
        if (t.GetPart<Brain>() is not { Hostile: true }) return $"你不想攻擊{t.Name}。";
        if (!Visible[t.X, t.Y]) return $"你看不到{t.Name}。";
        if (Math.Max(Math.Abs(t.X - Player.X), Math.Abs(t.Y - Player.Y)) > 1
            && Pathfinder.FirstStep(Zone, Player, t.X, t.Y, walkBlocked, unseenPassable: false) == null)
            return $"走不到{t.Name}。";
        return "";
    }

    // 攻擊一步；回傳是否還在繼續
    private bool AttackStep()
    {
        if (Target is not { IsDead: false } t || t.Zone != Zone)
        {
            InterruptAuto("沒有目標");
            return false;
        }
        if (t.GetPart<Brain>() is not { Hostile: true })
        {
            InterruptAuto("目標不是敵人");
            return false;
        }
        if (!Visible[t.X, t.Y])
        {
            InterruptAuto($"看不到{t.Name}");
            return false;
        }
        int dx = t.X - Player.X, dy = t.Y - Player.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) <= 1)
        {
            // 旁邊了：打一下（PlayerStep 打敵對生物）
            PlayerStep(Math.Sign(dx), Math.Sign(dy));
            return true;
        }
        if (InsideEnclosure != null)
        {
            InterruptAuto($"你在{InsideEnclosure.BaseName}裡面");
            return false;
        }
        var r = MoveToward(t.X, t.Y);
        if (r is AutoMove.Moved or AutoMove.Arrived) return true;
        InterruptAuto($"走不到{t.Name}");
        return false;
    }
}
