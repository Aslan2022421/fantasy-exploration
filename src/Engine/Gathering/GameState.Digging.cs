namespace FantasyExploration.Engine;

// 挖牆（照 Qud 的 Drill、Digging、GameObject.Move）：手上拿著挖掘工具走向牆就挖，一次一個動作；
// 或選一格，沿直線一路挖過去（AutoKind.Dig），跟自動走路一樣可以打斷
public sealed partial class GameState
{
    // 手上能用的挖掘工具；沒有是 null
    public GameObject? DigTool => new[] { Body.In("RightHand"), Body.In("LeftHand") }.FirstOrDefault(o => o is { IsBusted: false } && o.HasPart<DiggingTool>());

    // 走向別人的牆：先不挖，畫面問過才挖（DigThrough）；問完清掉
    public (int dx, int dy)? AskDig { get; private set; }
    internal void ForgetDigQuestion() => AskDig = null;

    internal static bool IsDiggable(GameObject o) => o.HasTag("Wall") && !o.HasTag("NoDig") && o.GetPart<Physics>()?.Solid == true && o.GetStat(Stats.Hitpoints) != null;

    // 往那個方向是牆、手上有挖掘工具、選項開著：挖一下。回傳是不是用掉了這一步（別人的牆只記下來等著問）
    internal bool TryDig(int dx, int dy)
    {
        if (!Options.DigOnMove || AutoRunning && autoKind != AutoKind.Dig || DigTool == null
            || Zone.ObjectsAt(Player.X + dx, Player.Y + dy).FirstOrDefault(IsDiggable) is not { } wall) return false;
        if (WouldOffend(wall))
        {
            if (AutoRunning) InterruptAuto("那是別人的牆");
            else AskDig = (dx, dy);
            return true;
        }
        PlayerAttack(wall);
        return true;
    }

    public void AnswerDig(bool dig)
    {
        var way = AskDig;
        AskDig = null;
        if (dig && way is { } d && DigTool != null && Zone.ObjectsAt(Player.X + d.dx, Player.Y + d.dy).FirstOrDefault(IsDiggable) is { } wall) PlayerAttack(wall);
    }

    // ---- 挖到指定的格子 ----

    internal readonly List<(int x, int y)> digLine = new();

    public bool StartDigTo(int x, int y)
    {
        StopWalkingToFoe();
        if (PlayerDead || !Zone.Inside(x, y) || (x, y) == (Player.X, Player.Y) || NoAutoOnWorldMap() || BlockedByEnclosure()) return false;
        if (DigTool == null) { Log.Add("你手上沒有挖掘工具。"); return false; }
        if (VisibleFoesBlock("挖掘", resting: false)) return false;
        digLine.Clear();
        foreach (var c in MissileCombat.Path(Player.X, Player.Y, x, y, 0))
        {
            digLine.Add(c);
            if (c == (x, y)) break;
        }
        BeginAuto(AutoKind.Dig);
        return true;
    }

    // 沿著那條線挖一下或走一步；離開了那條線、前面是別的東西就停
    internal bool DigStep()
    {
        if (digLine.Count > 0 && digLine[0] == (Player.X, Player.Y)) digLine.RemoveAt(0);
        if (digLine.Count == 0)
        {
            FinishAuto("挖通了。");
            return false;
        }
        if (DigTool == null) { InterruptAuto("手上沒有挖掘工具"); return false; }
        var (x, y) = digLine[0];
        int dx = x - Player.X, dy = y - Player.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1) { InterruptAuto("你不在那條線上"); return false; }
        if (TryDig(dx, dy)) return AutoRunning;
        if (Zone.PitAt(x, y) != null) { InterruptAuto("前面是坑洞"); return false; }
        if (!AutoMayEnter(x, y)) { InterruptAuto($"前面是{(Zone.IsDeep(x, y) ? "深水" : Zone.PoolAt(x, y)?.Parent.Name)}"); return false; }
        // 路上掉的礦讓他走不動了
        if (Player.IsOverburdened) { InterruptAuto("你帶的東西太重"); return false; }
        // 牆以外的東西不挖，門也不開
        if (!Zone.CanEnter(Player, x, y))
        {
            var what = Zone.CreatureAt(x, y) ?? Zone.ObjectsAt(x, y).FirstOrDefault(o => o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>());
            InterruptAuto($"{what?.BaseName ?? "東西"}擋在前面");
            return false;
        }
        PlayerStep(dx, dy);
        return true;
    }

    // 牆沒了，底下沒有地面就補上
    internal static void ExposeFloor(Zone zone, int x, int y)
    {
        if (zone.ObjectsAt(x, y).All(o => !o.HasTag("Floor"))) zone.Add(GameObjectFactory.Create(zone.Z > Zone.SurfaceZ ? "CaveFloor" : "Dirt"), x, y);
    }
}
