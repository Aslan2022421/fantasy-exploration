namespace FantasyExploration.Engine;

// 躲進東西裡（D8-2、T8，照 Qud 的 Enclosing、Enclosed）：進去時站到它那一格，進去、出來各花一個動作；
// 在裡面不能走、不能上下樓，旁邊的敵人照樣打得到；照 Enclosing 的加減算護甲與閃避；
// 東西被打壞或搬走就自動出來（不花時間）
public sealed partial class GameState
{
    // 冒險者現在躲進去的東西；沒有是 null
    public GameObject? InsideEnclosure => Player.GetEffect<InsideEnclosureEffect>()?.Find(this);

    public bool NearbyEnclosure(GameObject o) =>
        o.Zone == Zone && Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)) <= 1;

    public void EnterEnclosure(GameObject enclosure)
    {
        if (PlayerDead || InsideEnclosure != null || !NearbyEnclosure(enclosure) || enclosure.GetPart<Enclosing>() is not { } enc
            || enclosure.IsBroken || OnWorldMap) return;
        if ((enclosure.X, enclosure.Y) != (Player.X, Player.Y))
        {
            if (TooHeavyToMove()) return;
            if (!Zone.CanEnter(Player, enclosure.X, enclosure.Y))
            {
                Log.Add($"{enclosure.BaseName}那裡有東西擋著，進不去。");
                return;
            }
            if (!PlayerCanLeave()) return;
            Zone.TryMove(Player, enclosure.X, enclosure.Y);
        }
        var effect = new InsideEnclosureEffect
        {
            Duration = Effect.Indefinite, EnclosingBlueprint = enclosure.Blueprint, EnclosingX = enclosure.X, EnclosingY = enclosure.Y,
            AV = enc.AV, DV = enc.DV,
        };
        if (!Player.ApplyEffect(effect)) return;
        Log.Add($"你躲進了{enclosure.BaseName}裡。");
        Spend(ActionManager.ActionCost);
    }

    // 自己選「出來」：花一個動作
    public void LeaveEnclosure()
    {
        if (PlayerDead || Player.GetEffect<InsideEnclosureEffect>() is not { } effect) return;
        var name = effect.Find(this)?.BaseName ?? "裡面";
        Player.RemoveEffect(effect);
        Log.Add($"你從{name}裡出來了。");
        Spend(ActionManager.ActionCost);
    }

    // 東西被打壞或搬走：裡面的人自動出來，不花時間
    public void EnclosureGone(GameObject enclosure)
    {
        if (Player.GetEffect<InsideEnclosureEffect>() is not { } effect || !effect.Matches(enclosure)) return;
        Player.RemoveEffect(effect);
        Log.Add($"你從{enclosure.BaseName}裡出來了。");
    }

    // 在裡面想走路：寫「你在{名字}裡面。」，不花時間；東西已經不在了就自動出來
    internal bool BlockedByEnclosure()
    {
        if (Player.GetEffect<InsideEnclosureEffect>() is not { } effect) return false;
        if (effect.Find(this) is { } enclosure)
        {
            Log.Add($"你在{enclosure.BaseName}裡面。");
            return true;
        }
        Player.RemoveEffect(effect);
        Log.Add("你從裡面出來了。");
        return false;
    }
}
