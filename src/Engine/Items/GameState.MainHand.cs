namespace FantasyExploration.Engine;

// 設主手（照 Qud 的 BodyPart.SetAsPreferredDefault）：不花時間，附近有敵人時不能換
public sealed partial class GameState
{
    public bool SetMainHand(string slotId)
    {
        if (Body.Slots.First(s => s.Id == slotId).Type != "Hand") { Log.Add("這個部位不能當主手。"); return false; }
        if (ThreatNear) { Log.Add("戰鬥中不能換主手。"); return false; }
        Body.MainHand = slotId;
        return true;
    }
}
