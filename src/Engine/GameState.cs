namespace FantasyExploration.Engine;

// 一局遊戲：世界（ZoneManager）、時間（ActionManager）、冒險者、訊息。
// 冒險者每做一個動作就花能量，接著時間往前跑到冒險者再能動，途中這一區輪到的生物各自行動
public sealed class GameState
{
    private readonly Random rng;
    private (int dx, int dy) lastDir;
    private int straightSteps;

    public ZoneManager World { get; }
    public ActionManager Actions { get; } = new();
    public Zone Zone { get; private set; }
    public GameObject Player { get; }
    public GameObject? Target { get; private set; }
    public List<string> Log { get; } = new();
    public Gait Gait { get; private set; } = Gait.Walk;
    public bool[,] Visible { get; private set; } = new bool[Zone.Width, Zone.Height];
    public bool[,] Seen => Zone.Seen;
    public bool PlayerDead => Player.IsDead;

    // 冒險者現在的移動速度（100 為一般人）：移動速度數值 × 步態；會加速的步態朝同一方向連走時逐步提高
    public int PlayerMoveSpeed
    {
        get
        {
            var gait = Gait.Accelerates
                ? Gait.Start + (Gait.Max - Gait.Start) * Math.Min(straightSteps, Gait.StepsToMax) / Gait.StepsToMax
                : Gait.Start;
            return Player.Stat(Stats.MoveSpeed, 100) * gait / 100;
        }
    }

    // 腳下的樓梯物件（沒有就是 null）
    public GameObject? StairsHere => Zone.ObjectsAt(Player.X, Player.Y).FirstOrDefault(o => o.HasTag("Stairs"));

    // 開新的一局：冒險者站在世界中央那區、往下樓梯的旁邊
    public GameState(int seed)
    {
        rng = new Random(seed);
        World = new ZoneManager(seed);
        int wx = ZoneManager.WorldWidth / 2, wy = ZoneManager.WorldHeight / 2;
        Zone = World.GetZone(wx, wy, Zone.SurfaceZ);
        Player = GameObjectFactory.Create("Adventurer", rng);
        Player.GetStat(Stats.Energy)!.BaseValue = ActionManager.ActionCost;
        var (sx, sy) = World.StairsDownPosition(wx, wy, Zone.SurfaceZ);
        var spot = Around(sx, sy).First(p => Zone.CanEnter(Player, p.x, p.y));
        Zone.Add(Player, spot.x, spot.y);
        Log.Add(Zone.Location);
        UpdateFov();
    }

    // 讀檔用：世界、時間、冒險者都已經從存檔放回去
    internal GameState(ZoneManager world, Zone zone, GameObject player, long segments, Gait gait, IEnumerable<string> log)
    {
        rng = new Random(world.WorldSeed ^ (int)segments);
        World = world;
        Zone = zone;
        Player = player;
        Actions.Segments = segments;
        Gait = gait;
        Log.AddRange(log);
        UpdateFov();
    }

    public void SetGait(Gait gait)
    {
        if (gait == Gait) return;
        Gait = gait;
        straightSteps = 0;
    }

    // 冒險者往 (dx, dy)：那格有生物就攻擊；走出地圖邊緣就到隔壁區；撞牆不花時間
    public void PlayerStep(int dx, int dy)
    {
        if (PlayerDead) return;
        int tx = Player.X + dx, ty = Player.Y + dy;
        if (!Zone.Inside(tx, ty)) { CrossEdge(dx, dy, tx, ty); return; }
        if (Zone.CreatureAt(tx, ty) is { } target)
        {
            Attack(Player, target);
            straightSteps = 0;
            Spend(ActionManager.ActionCost);
            return;
        }
        if (!Zone.TryMove(Player, tx, ty)) return;
        straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (dx, dy);
        if (StairsHere is { } s) Log.Add($"你經過了{s.Name}。");
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 走出地圖邊緣：到隔壁區的對面那一格（那格走不進去、或世界到底了，就不動）
    private void CrossEdge(int dx, int dy, int tx, int ty)
    {
        int wx = Zone.WX + (tx < 0 ? -1 : tx >= Zone.Width ? 1 : 0);
        int wy = Zone.WY + (ty < 0 ? -1 : ty >= Zone.Height ? 1 : 0);
        if (!ZoneManager.Exists(wx, wy, Zone.Z)) return;
        var next = World.GetZone(wx, wy, Zone.Z);
        int nx = (tx + Zone.Width) % Zone.Width, ny = (ty + Zone.Height) % Zone.Height;
        if (!next.CanEnter(Player, nx, ny)) return;
        straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (dx, dy);
        MoveTo(next, nx, ny);
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 站在樓梯上才能上下樓：到下一層（或上一層）的同一格。回傳有沒有換層
    public bool Climb(bool down)
    {
        if (PlayerDead || StairsHere is not { } s) return false;
        if (down ? !s.HasPart<StairsDown>() : !s.HasPart<StairsUp>()) return false;
        var z = Zone.Z + (down ? 1 : -1);
        if (!ZoneManager.Exists(Zone.WX, Zone.WY, z)) return false;
        MoveTo(World.GetZone(Zone.WX, Zone.WY, z), Player.X, Player.Y);
        straightSteps = 0;
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
        return true;
    }

    private void MoveTo(Zone next, int x, int y)
    {
        Zone.Remove(Player);
        next.Add(Player, x, y);
        Zone = next;
        Target = null;
        Log.Add(Zone.Location);
    }

    // 冒險者花掉能量，時間往前跑到冒險者再能動
    private void Spend(int energy)
    {
        Player.GetStat(Stats.Energy)!.BaseValue -= energy;
        UpdateFov();
        Actions.RunUntilReady(Zone, Player, CreatureAct);
        if (Target is { Zone: null }) Target = null;
        UpdateFov();
        if (PlayerDead) Log.Add("你倒下了。按 R 開始新的世界。");
    }

    // 生物做一個動作，回傳花了多少能量
    private int CreatureAct(GameObject c)
    {
        var brain = c.GetPart<Brain>();
        var moveCost = ActionManager.MoveCost(c.Stat(Stats.MoveSpeed, 100));
        if (brain == null) return ActionManager.ActionCost;
        var dist = Math.Max(Math.Abs(c.X - Player.X), Math.Abs(c.Y - Player.Y));
        if (brain.Hostile && dist <= brain.SightRadius && Visible[c.X, c.Y])
        {
            if (dist == 1) { Attack(c, Player); return ActionManager.ActionCost; }
            var best = Neighbors(c.X, c.Y).Where(p => Zone.CanEnter(c, p.x, p.y))
                .OrderBy(p => Math.Max(Math.Abs(p.x - Player.X), Math.Abs(p.y - Player.Y)))
                .Cast<(int x, int y)?>().FirstOrDefault();
            if (best is { } b) Zone.TryMove(c, b.x, b.y);
            return moveCost;
        }
        if (brain.Wanders && rng.Next(2) == 0)
        {
            var options = Neighbors(c.X, c.Y).Where(p => Zone.CanEnter(c, p.x, p.y)).ToList();
            if (options.Count > 0) { var p = options[rng.Next(options.Count)]; Zone.TryMove(c, p.x, p.y); }
        }
        return moveCost;
    }

    // 攻擊一次；訊息寫出穿透次數、傷害，以及命中率與穿透率
    private void Attack(GameObject attacker, GameObject target)
    {
        var weapon = attacker.GetPart<MeleeWeapon>();
        if (weapon == null) return;
        Target = attacker == Player ? target : attacker;
        var hit = MeleeCombat.Resolve(attacker, target, weapon, rng);
        if (!hit.Hit)
        {
            Log.Add($"{attacker.Name}沒{weapon.Verb}中{target.Name}。[命中率 {hit.HitPercent}%]");
            return;
        }
        var check = $"[命中率 {hit.HitPercent}%，穿透率 {hit.PenetrationPercent}%]";
        var blow = $"{attacker.Name}{weapon.Verb}中{target.Name}{(hit.Critical ? "要害" : "")}";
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
        if (target != Player && target.IsDead) Log.Add($"{target.Name}死了。");
    }

    private void UpdateFov()
    {
        Visible = Fov.Compute(Zone, Player.X, Player.Y, Zone.SightRadius);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                if (Visible[x, y]) Seen[x, y] = true;
    }

    private static IEnumerable<(int x, int y)> Neighbors(int x, int y)
    {
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                if ((dx != 0 || dy != 0) && Zone.Inside(x + dx, y + dy)) yield return (x + dx, y + dy);
    }

    // (x, y) 本身，再由近而遠往外一圈一圈
    private static IEnumerable<(int x, int y)> Around(int x, int y)
    {
        for (var r = 0; r < Zone.Width; r++)
            for (var dx = -r; dx <= r; dx++)
                for (var dy = -r; dy <= r; dy++)
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r && Zone.Inside(x + dx, y + dy)) yield return (x + dx, y + dy);
    }
}
