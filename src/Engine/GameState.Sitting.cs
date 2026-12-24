namespace FantasyExploration.Engine;

// 冒險者坐椅子（照 Qud 的 Chair.SitDown、StandUp）：坐下、站起來各花一個動作
public sealed partial class GameState
{
    // 不能坐這張椅子的原因；可以坐是 null
    public string? CannotSit(GameObject chair)
    {
        if (PlayerDead || !Beside(chair) || !chair.HasPart<Chair>()) return "你從這裡做不到。";
        if (chair.IsBroken) return $"{chair.PlainName}壞了，不能坐。";
        if (Player.HasEffect<SittingEffect>()) return "你已經坐著了。";
        if (InsideEnclosure is { } inside) return $"你在{inside.BaseName}裡面，不能坐下。";
        return Zone.ObjectsAt(chair.X, chair.Y).Any(o => o != Player && o.IsCreature && !o.IsDead) ? $"{chair.BaseName}上有別人。" : null;
    }

    // 在旁邊就先走過去（花走一步的時間）；走不上去就算了
    public void Sit(GameObject chair)
    {
        if (CannotSit(chair) is { } why) { Log.Add(why); return; }
        if ((chair.X, chair.Y) != (Player.X, Player.Y))
        {
            PlayerStep(chair.X - Player.X, chair.Y - Player.Y);
            if (PlayerDead || (chair.X, chair.Y) != (Player.X, Player.Y)) return;
            if (CannotSit(chair) is { } now) { Log.Add(now); return; }
        }
        // 躺著的先站起來，多花一個動作
        Player.GetEffect<ProneEffect>()?.StandUpToWalk();
        if (!Player.ApplyEffect(new SittingEffect { ChairX = chair.X, ChairY = chair.Y })) return;
        Log.Add($"你坐在{chair.BaseName}上。");
        Spend(ActionManager.ActionCost);
    }

    public void StandFromChair()
    {
        if (PlayerDead || Player.GetEffect<SittingEffect>() is not { } sitting) return;
        Player.RemoveEffect(sitting);
        Spend(ActionManager.ActionCost);
    }

    // 椅子被搬走或打掉：坐在上面的人倒地（Qud 的 Chair.DetachEffects）
    internal static void ChairGone(GameObject chair)
    {
        if (!chair.HasPart<Chair>() || chair.Zone is not { } zone) return;
        foreach (var o in zone.ObjectsAt(chair.X, chair.Y).ToList())
        {
            if (o.GetEffect<SittingEffect>() is not { } sitting || sitting.Seat != chair) continue;
            o.RemoveEffect(sitting);
            o.ApplyEffect(new ProneEffect());
        }
    }
}
