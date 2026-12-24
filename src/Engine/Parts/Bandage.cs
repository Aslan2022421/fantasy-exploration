namespace FantasyExploration.Engine;

// 繃帶（照 Qud 的 BandageMedication）：包一個還沒包過的傷口，難度降 Performance，當場再擲一次堅韌
public sealed class Bandage : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Apply = "ApplyBandage", ApplyTo = "ApplyBandageTo";

    public string Performance { get; set; } = "1d4+4";

    // 包別人要選方向，由畫面選好再呼叫 GameState.BandageAt；世界地圖上旁邊沒有人
    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Apply, 'U', "包紮自己") { Default = !e.Held ? 0 : Parent.IsImportant ? -1 : 100, Consumes = true, TouchesOwned = true });
        if (!e.Game.OnWorldMap) e.Add(new ObjectAction(ApplyTo, 'O', "幫別人包紮") { Consumes = true, TouchesOwned = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Apply) e.Energy = e.Game.ApplyBandage(Parent, e.Game.Player);
        return true;
    }
}

public sealed partial class GameState
{
    // 包紮 subject 最重的一個還沒包過的傷口，用掉一條，回傳花多少能量；沒有傷口可以包就寫原因，不花時間也不用掉
    internal int ApplyBandage(GameObject bandageObject, GameObject subject)
    {
        if (bandageObject.GetPart<Bandage>() is not { } bandage) return 0;
        var wounds = subject.Effects.OfType<BleedingEffect>().ToList();
        if (wounds.Where(w => !w.Bandaged).MaxBy(w => w.Severity) is not { } wound)
        {
            Log.Add(wounds.Count == 0 ? $"{subject.Name}沒有在流血。" : $"{subject.Name}的傷口已經包紮過了。");
            return 0;
        }
        Log.Add(subject == Player ? "你包紮了自己的傷口。" : $"你包紮了{subject.Name}的傷口。");
        RemoveOne(bandageObject);
        wound.Staunch(Dice.Roll(bandage.Performance, rng), rng);
        return ActionManager.ActionCost;
    }

    // 包紮 (x, y) 的人：自己或旁邊的人；敵對而且能動的不讓人包
    public void BandageAt(GameObject bandage, int x, int y)
    {
        if (PlayerDead || OnWorldMap) return;
        var subject = Zone.Inside(x, y) && Visible[x, y] ? Zone.CreatureAt(x, y) : null;
        if (Math.Max(Math.Abs(x - Player.X), Math.Abs(y - Player.Y)) > 1) { Log.Add("只能包紮旁邊的人。"); return; }
        if (subject == null) { Log.Add("那裡沒有人。"); return; }
        if (subject != Player && IsHostile(subject) && !subject.CannotAct) { Log.Add($"{subject.Name}不讓你包紮。"); return; }
        if (bandage.Zone != null) Trespass(bandage);
        if (ApplyBandage(bandage, subject) is > 0 and var energy) Spend(energy);
    }
}
