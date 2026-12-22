namespace FantasyExploration.Engine;

// 說話的條件（D8-12、T11）：先看是不是會說話的人、敵不敵對，再送 CanTalkEvent 給對方與冒險者，
// 零件或效果可以拒絕並給一句原因；對方或冒險者現在不能行動時預設拒絕。
// 這裡只問能不能行動（BeginTakeActionEvent 的 DryRun），不會觸發回血或其他副作用
public sealed partial class GameState
{
    public bool CanTalk(GameObject other, out string reason)
    {
        reason = "";
        if (other == Player || !other.HasPart<Talker>())
        {
            reason = $"{other.Name}不會說話。";
            return false;
        }
        if (other.IsDead)
        {
            reason = $"{other.Name}不能說話。";
            return false;
        }
        if (other.GetPart<Brain>()?.Hostile == true)
        {
            reason = $"{other.Name}不想跟你說話。";
            return false;
        }
        var e = CanTalkEvent.FromPool();
        e.Talker = other;
        e.Speaker = Player;
        var otherOk = other.FireEvent(e);
        var selfOk = Player.FireEvent(e);
        reason = e.Reason;
        e.Return();
        if (!otherOk || !selfOk)
        {
            if (reason.Length == 0) reason = $"{other.Name}不想跟你說話。";
            return false;
        }
        if (!CanActNow(other))
        {
            reason = $"{other.Name}現在不能說話。";
            return false;
        }
        if (!CanActNow(Player))
        {
            reason = "你現在不能說話。";
            return false;
        }
        return true;
    }

    // 只問現在能不能行動：送 DryRun 的 BeginTakeActionEvent，不會讓回血累積或重置格擋
    private static bool CanActNow(GameObject o)
    {
        var e = BeginTakeActionEvent.FromPool();
        e.DryRun = true;
        var ok = o.FireEvent(e);
        e.Return();
        return ok && !o.CannotAct;
    }
}
