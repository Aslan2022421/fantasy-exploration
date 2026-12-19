namespace FantasyExploration.Engine;

// 一局遊戲：世界（ZoneManager）、時間（ActionManager）、冒險者、訊息。
// 冒險者每做一個動作就花能量，接著時間往前跑到冒險者再能動，途中這一區輪到的生物各自行動
public sealed partial class GameState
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

    // 存檔路徑；冒險者死掉時這一局另存到 deaths 資料夾，再刪掉這個檔案（畫面那一側設定，測試用暫存路徑）
    public string? SavePath { get; set; }

    // 死因：最後一次傷害的攻擊者；沒有攻擊者就寫「你死了」。活了幾個回合照時間算
    public string DeathCause => Player.LastDamageAttacker is { } killer ? $"被{killer.Name}殺死" : "你死了";
    public long TurnsSurvived => Actions.Segments / ActionManager.SegmentsPerTurn;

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

    // 開新的一局：冒險者站在世界中央那個村莊的街上
    public GameState(int seed)
    {
        rng = new Random(seed);
        World = new ZoneManager(seed);
        int wx = ZoneManager.WorldWidth / 2, wy = ZoneManager.WorldHeight / 2;
        Zone = World.GetZone(wx, wy, Zone.SurfaceZ);
        Player = GameObjectFactory.Create("Adventurer", rng);
        Player.GetStat(Stats.Energy)!.BaseValue = ActionManager.ActionCost;
        var spot = Around(Zone.Width / 2, Zone.Height / 2).First(p => Zone.CanEnter(Player, p.x, p.y));
        Zone.Add(Player, spot.x, spot.y);
        Log.Add(Zone.Location);
        UpdateFov();
    }

    // 讀檔用：世界、時間、冒險者都已經從存檔放回去
    internal GameState(ZoneManager world, Zone zone, GameObject player, long segments, Gait gait, IEnumerable<string> log,
        IEnumerable<Quest> quests, IEnumerable<string> knownVillages)
    {
        rng = new Random(world.WorldSeed ^ (int)segments);
        World = world;
        Zone = zone;
        Player = player;
        Actions.Segments = segments;
        Gait = gait;
        Log.AddRange(log);
        Quests.AddRange(quests);
        KnownVillages.UnionWith(knownVillages);
        UpdateFov();
    }

    public void SetGait(Gait gait)
    {
        if (gait == Gait) return;
        Gait = gait;
        straightSteps = 0;
    }

    // 等一回合：花一個動作
    public void Wait()
    {
        if (PlayerDead) return;
        straightSteps = 0;
        Spend(ActionManager.ActionCost);
    }

    // 冒險者往 (dx, dy)：那格有敵人就攻擊；有不敵對的生物就跟牠換位置（照 C18）；
    // 有關著的門就打開並走進去（照 C21）；走出地圖邊緣就到隔壁區；撞牆不花時間
    public void PlayerStep(int dx, int dy)
    {
        if (PlayerDead) return;
        int tx = Player.X + dx, ty = Player.Y + dy;
        if (!Zone.Inside(tx, ty)) { if (!TooHeavyToMove()) CrossEdge(dx, dy, tx, ty); return; }
        if (Zone.CreatureAt(tx, ty) is { } target)
        {
            if (target.GetPart<Brain>() is not { Hostile: true })
            {
                Bump(target, tx, ty);
                return;
            }
            Attack(Player, target);
            straightSteps = 0;
            Spend(ActionManager.ActionCost);
            return;
        }
        if (TooHeavyToMove()) return;
        // 走進關著的門（照 Qud 的 Door）：打開並走進去，只花走一步的時間
        if (Zone.ObjectsAt(tx, ty).FirstOrDefault(o => o.GetPart<Door>() is { Open: false }) is { } door)
        {
            door.GetPart<Door>()!.Set(true);
            Log.Add("你打開了門。");
        }
        if (!Zone.TryMove(Player, tx, ty)) return;
        straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (dx, dy);
        if (StairsHere is { } s) Log.Add($"你經過了{s.Name}。");
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 撞到不敵對的生物（照 Qud 的 GameObject.Move、CanBePositionSwapped）：跟牠換位置，花一步的時間；
    // 牠有 NoSwap 標籤或走不進冒險者原本那一格，就寫動不了、不花時間
    private void Bump(GameObject target, int tx, int ty)
    {
        if (target.HasTag("NoSwap") || !Zone.CanEnter(target, Player.X, Player.Y, Player))
        {
            Log.Add($"{target.Name}動不了。");
            return;
        }
        int ox = Player.X, oy = Player.Y;
        Zone.Remove(Player);
        Zone.Remove(target);
        Zone.Add(target, ox, oy);
        Zone.Add(Player, tx, ty);
        straightSteps = (tx - ox, ty - oy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (tx - ox, ty - oy);
        if (StairsHere is { } s) Log.Add($"你經過了{s.Name}。");
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 走出地圖邊緣（照 C23）：到隔壁區的對面那一格。那格有敵人就攻擊（花一個動作）；
    // 有不敵對的生物就照 C18 換位；被東西擋住寫被誰擋住、不花時間；世界盡頭寫不能往那裡走
    private void CrossEdge(int dx, int dy, int tx, int ty)
    {
        int wx = Zone.WX + (tx < 0 ? -1 : tx >= Zone.Width ? 1 : 0);
        int wy = Zone.WY + (ty < 0 ? -1 : ty >= Zone.Height ? 1 : 0);
        if (!ZoneManager.Exists(wx, wy, Zone.Z)) { Log.Add("不能往那裡走。"); return; }
        var next = World.GetZone(wx, wy, Zone.Z);
        int nx = (tx + Zone.Width) % Zone.Width, ny = (ty + Zone.Height) % Zone.Height;
        if (next.CreatureAt(nx, ny) is { } target)
        {
            if (target.GetPart<Brain>() is { Hostile: true })
            {
                Attack(Player, target);
                straightSteps = 0;
                Spend(ActionManager.ActionCost);
                return;
            }
            if (target.HasTag("NoSwap") || !Zone.CanEnter(target, Player.X, Player.Y, Player) || !next.CanEnter(Player, nx, ny, target))
            {
                Log.Add($"{target.Name}動不了。");
                return;
            }
            int ox = Player.X, oy = Player.Y;
            Zone.Remove(Player);
            next.Remove(target);
            Zone.Add(target, ox, oy);
            next.Add(Player, nx, ny);
            Zone = next;
            Target = null;
            Log.Add(Zone.Location);
            straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
            lastDir = (dx, dy);
            Spend(ActionManager.MoveCost(PlayerMoveSpeed));
            return;
        }
        // 關著的門打得開，再走過去（照 C21）
        if (next.ObjectsAt(nx, ny).FirstOrDefault(o => o.GetPart<Door>() is { Open: false }) is { } door)
        {
            door.GetPart<Door>()!.Set(true);
            Log.Add("你打開了門。");
        }
        if (!next.CanEnter(Player, nx, ny))
        {
            var blocker = next.ObjectsAt(nx, ny).FirstOrDefault(o => o != Player &&
                (o.GetPart<Physics>()?.Solid == true || (o.IsCreature && !o.IsDead)));
            Log.Add($"被{blocker?.Name ?? "東西"}擋住了。");
            return;
        }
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
        if (!ZoneManager.Exists(Zone.WX, Zone.WY, z) || TooHeavyToMove()) return false;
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
        if (!PlayerDead || SavePath is not { } path) return;
        SaveGame.ArchiveDeath(this, path, DateTime.Now);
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
            if (TryEnemyShot(c)) return ActionManager.ActionCost;
            if (Pathfinder.Chase(Zone, c, Player) is { } step)
            {
                Zone.TryMove(c, c.X + step.dx, c.Y + step.dy);
                return moveCost;
            }
            // 路全被擋住（例如窄路上前面有同伴）：盡量靠近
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
