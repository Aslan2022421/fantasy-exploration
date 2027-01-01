namespace FantasyExploration.Engine;

// 自動走路（S3）：走到某一格、某一側邊緣、中央，或走到一樣東西旁邊再用它。
// 一次走一格（TickAuto 呼叫 WalkStep）；走過的格子沿路重算路徑，
// 點沒看過的格子當成走得過去，撞到了記下來重找，找不到就停。
// 走到旁邊要用的東西放在 AutoUseTarget，畫面那邊拿去做（開箱、說話要開視窗）
public sealed partial class GameState
{
    private const int CenterX = Zone.Width / 2, CenterY = Zone.Height / 2;
    private int walkX, walkY;
    private GameObject? walkUseTarget;
    // 正要走過去打的那一個（Ctrl＋左鍵）：看到牠不算中斷
    private GameObject? walkTowardFoe;
    internal void StopWalkingToFoe() => walkTowardFoe = null;
    private readonly HashSet<(int x, int y)> walkBlocked = new();

    // 走到旁邊要用的東西（畫面在這裡取走）
    public GameObject? AutoUseTarget { get; private set; }

    public GameObject? TakeAutoUseTarget()
    {
        var t = AutoUseTarget;
        AutoUseTarget = null;
        return t;
    }

    // 走到 (tx, ty)；useTarget 不是 null 時，走到它旁邊就停，並把 AutoUseTarget 設成它。
    // 敵人在警戒範圍內就不讓開始（foe 是正要走過去打的那一個，不算）；已經沒路就寫沒有路可以走過去，不花時間
    public bool StartWalkTo(int tx, int ty, GameObject? useTarget = null, GameObject? foe = null)
    {
        if (PlayerDead || !Zone.Inside(tx, ty) || NoAutoOnWorldMap()) return false;
        if (BlockedByEnclosure()) return false;
        walkTowardFoe = foe;
        AutoUseTarget = null;
        if (useTarget != null && Beside(useTarget))
        {
            AutoUseTarget = useTarget;
            return false;
        }
        if ((tx, ty) == (Player.X, Player.Y) || VisibleFoesBlock("走過去", resting: false, moving: true)) return false;
        walkBlocked.Clear();
        if (Pathfinder.FirstStep(Zone, Player, tx, ty, walkBlocked, unseenPassable: true) == null
            && Math.Max(Math.Abs(tx - Player.X), Math.Abs(ty - Player.Y)) > 1)
        {
            Log.Add("沒有路可以走過去。");
            return false;
        }
        walkX = tx;
        walkY = ty;
        walkUseTarget = useTarget;
        BeginAuto(AutoKind.Walk);
        return true;
    }

    // 滑鼠點遠處（V5，自訂）：平常就是自動走過去；敵人在警戒範圍內時改成往那裡走一步就停，不自動走。
    // 走不到照樣寫原因、不花時間。回傳有沒有開始自動走
    public bool WalkOrStep(int tx, int ty, GameObject? useTarget = null)
    {
        if (PlayerDead || !Zone.Inside(tx, ty) || (tx, ty) == (Player.X, Player.Y)) return false;
        walkTowardFoe = null;
        if (OnWorldMap || InterruptingFoes(resting: false, moving: true).Count == 0 || (useTarget != null && Beside(useTarget)))
            return StartWalkTo(tx, ty, useTarget);
        if (BlockedByEnclosure()) return false;
        if (Pathfinder.FirstStep(Zone, Player, tx, ty, null, unseenPassable: true) is not { } step)
        {
            Log.Add("沒有路可以走過去。");
            return false;
        }
        PlayerStep(step.dx, step.dy);
        return false;
    }

    // 走到那一側邊緣（dx、dy 是指的方向；斜向走到那個角落）；走不到寫走不到那裡
    public bool StartWalkEdge(int dx, int dy)
    {
        walkTowardFoe = null;
        if (PlayerDead || (dx == 0 && dy == 0) || NoAutoOnWorldMap() || BlockedByEnclosure() || VisibleFoesBlock("走過去", resting: false, moving: true)) return false;
        var candidates = new List<(int x, int y)>();
        if (dx != 0 && dy != 0)
        {
            // 斜向：先試那個角落，再試兩邊靠角落的格子
            var corner = (x: dx < 0 ? 0 : Zone.Width - 1, y: dy < 0 ? 0 : Zone.Height - 1);
            candidates.Add(corner);
            for (var i = 1; i < Zone.Width; i++) candidates.Add((corner.x - dx * i, corner.y));
            for (var i = 1; i < Zone.Height; i++) candidates.Add((corner.x, corner.y - dy * i));
        }
        else if (dx != 0)
        {
            var x = dx < 0 ? 0 : Zone.Width - 1;
            candidates.AddRange(Enumerable.Range(0, Zone.Height).OrderBy(y => Math.Abs(y - Player.Y)).Select(y => (x, y)));
        }
        else
        {
            var y = dy < 0 ? 0 : Zone.Height - 1;
            candidates.AddRange(Enumerable.Range(0, Zone.Width).OrderBy(x => Math.Abs(x - Player.X)).Select(x => (x, y)));
        }
        foreach (var c in candidates)
        {
            if (c == (Player.X, Player.Y)) continue;
            if (Math.Max(Math.Abs(c.x - Player.X), Math.Abs(c.y - Player.Y)) > 1
                && Pathfinder.FirstStep(Zone, Player, c.x, c.y, null, unseenPassable: true) == null) continue;
            walkBlocked.Clear();
            walkX = c.x;
            walkY = c.y;
            walkUseTarget = null;
            AutoUseTarget = null;
            BeginAuto(AutoKind.Walk);
            return true;
        }
        Log.Add("走不到那裡。");
        return false;
    }

    // 世界地圖上不能自動走（照 Qud）
    internal bool NoAutoOnWorldMap()
    {
        if (OnWorldMap) Log.Add("在世界地圖上不能自動走。");
        return OnWorldMap;
    }

    // 走到這一區的中央
    public bool StartWalkCenter() => StartWalkTo(CenterX, CenterY);

    private enum AutoMove { Arrived, Moved, Stuck, LeftZone }

    // 往 (tx, ty) 走一步。撞到東西（照樣走不過去的格子）先記下來，馬上看下一條路；
    // 找不到路就是 Stuck。目的地本身走不進去時，走到它旁邊算 Arrived
    private AutoMove MoveToward(int tx, int ty)
    {
        for (var tries = 0; tries < 200; tries++)
        {
            if ((Player.X, Player.Y) == (tx, ty)) return AutoMove.Arrived;
            if (Player.IsOverburdened) return AutoMove.Stuck;
            var far = Math.Max(Math.Abs(tx - Player.X), Math.Abs(ty - Player.Y));
            var step = Pathfinder.FirstStep(Zone, Player, tx, ty, walkBlocked, unseenPassable: true);
            if (step is not { } d) return far <= 1 && !walkBlocked.Contains((tx, ty)) ? AutoMove.Arrived : AutoMove.Stuck;
            int beforeX = Player.X, beforeY = Player.Y;
            var before = Actions.Segments;
            var beforeZone = Zone;
            int nx = Player.X + d.dx, ny = Player.Y + d.dy;
            // 沒看過的格子其實是坑洞、深水、蛛網：避開
            if (Zone.PitAt(nx, ny) != null || Zone.WebAt(nx, ny) || !AutoMayEnter(nx, ny)) { walkBlocked.Add((nx, ny)); continue; }
            PlayerStep(d.dx, d.dy);
            if (Zone != beforeZone) return AutoMove.LeftZone;
            if (Player.X != beforeX || Player.Y != beforeY) return AutoMove.Moved;
            // 自己走不開（卡住、動不了）：不是那一格有東西擋
            if (!AutoRunning) return AutoMove.Stuck;
            // 沒動成（撞到沒看過的東西、被擋住）：記下這一格，重找路；花了時間就先停在這一回合
            walkBlocked.Add((nx, ny));
            if (Actions.Segments != before) return AutoMove.Moved;
        }
        return AutoMove.Stuck;
    }

    // 走一格；回傳自動走路是否還在進行
    private bool WalkStep()
    {
        if (walkUseTarget != null && Beside(walkUseTarget))
        {
            var target = walkUseTarget;
            FinishWalk();
            AutoUseTarget = target;
            return false;
        }
        // R1：往生物走過去時，到牠旁邊就停，不跟牠換位後又追上去
        if (walkTowardFoe is { IsDead: false } foe && foe.Zone == Zone && Beside(foe))
        {
            FinishWalk();
            return false;
        }
        Chase();
        if ((Player.X, Player.Y) == (walkX, walkY))
        {
            SayGone();
            FinishWalk();
            return false;
        }
        switch (MoveToward(walkX, walkY))
        {
            case AutoMove.Moved:
                return true;
            case AutoMove.Arrived:
                // 走到能用東西的旁邊了；人已經不在那裡就只是走到
                var use = walkUseTarget is { } wanted && Beside(wanted) ? wanted : null;
                SayGone();
                FinishWalk();
                AutoUseTarget = use;
                return false;
            default:
                InterruptAuto(Player.IsOverburdened ? "你帶的東西太重" : "走不到那裡");
                return false;
        }
    }

    // 要找的是會走動的（說話的人、要打的敵人）：每一步前照牠現在的位置換目的地（照 v0.1.7 actions.js 的 chase）。
    // 要說話的人見過了、或委託要找他，就一直跟得到；敵人看不到就走到最後看到的地方。路上擋住的格子換了位置要重看
    private void Chase()
    {
        if ((walkUseTarget ?? walkTowardFoe) is not { IsCreature: true, IsDead: false } who || who.Zone != Zone) return;
        if (!Visible[who.X, who.Y] && (who != walkUseTarget || who.GetPart<Talker>() is not { Met: true } && !IsSought(who))) return;
        if ((who.X, who.Y) == (walkX, walkY)) return;
        (walkX, walkY) = (who.X, who.Y);
        walkBlocked.Clear();
    }

    // 要找的人在路上離開了這一區（例如上樓睡覺）：走到最後的地方時說一聲
    private void SayGone()
    {
        if (walkUseTarget is { IsCreature: true, IsDead: false } who && who.Zone != Zone) Log.Add($"{who.Name}已經離開這裡了。");
    }

    private void FinishWalk()
    {
        autoKind = AutoKind.None;
        walkUseTarget = null;
    }
}
