namespace FantasyExploration.Engine;

// 一局遊戲：世界（ZoneManager）、時間（ActionManager）、冒險者、訊息。
// 冒險者每做一個動作就花能量，接著時間往前跑到冒險者再能動，途中在跑的區（這一區和剛離開的區）輪到的生物各自行動
public sealed partial class GameState
{
    private readonly Random rng;
    private (int dx, int dy) lastDir;
    private int straightSteps;
    // 撞上去（T9）：連續撞同一個東西只寫一次，做了別的事再撞才重寫；自動走路與探索不寫
    private GameObject? lastBumped;
    private bool hasBumped;

    public ZoneManager World { get; }
    public ActionManager Actions { get; } = new();
    public Zone Zone { get; private set; }
    public GameObject Player { get; }
    public GameObject? Target { get; private set; }
    public List<string> Log { get; } = new();
    public Gait Gait { get; private set; } = Gait.Walk;
    public bool[,] Visible { get; private set; } = new bool[Zone.Width, Zone.Height];
    // 遊戲選項（先只有預設值，沒有設定畫面）
    public GameOptions Options { get; } = new();
    public bool[,] Seen => Zone.Seen;
    public bool PlayerDead => Player.IsDead;

    // 存檔路徑；冒險者死掉時這一局另存到 deaths 資料夾，再刪掉這個檔案（畫面那一側設定，測試用暫存路徑）
    public string? SavePath { get; set; }

    // 死因：照最後一次傷害的標記與攻擊者（Damage.DeathCause）。活了幾個回合照時間算
    public string DeathCause => Damage.DeathCause(Player.LastDamageTags, Player.LastDamageAttacker);
    public long TurnsSurvived => Actions.Segments / ActionManager.SegmentsPerTurn;

    // 現在的日期與時刻：開局是某一天的早上 6 點半，哪一天由世界種子決定
    public Calendar Now => new((long)new Random(World.WorldSeed ^ 0x5EED).Next(Calendar.DaysPerYear) * Calendar.TurnsPerDay
        + Calendar.StartTurnOfDay + TurnsSurvived);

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
        World = new ZoneManager(seed) { Game = this };
        Actions.Rng = rng;
        Actions.ForcedPlayerTurn = ForcedPlayerTurn;
        Actions.ReturnEachTurn = () => VoluntarySleep != null;
        var (wx, wy) = World.Villages[0];
        Zone = World.GetZone(wx, wy, Zone.SurfaceZ);
        Player = GameObjectFactory.Create("Adventurer", rng);
        Player.GetStat(Stats.Energy)!.BaseValue = ActionManager.ActionCost;
        var spot = Around(Zone.Width / 2, Zone.Height / 2).First(p => Zone.CanEnter(Player, p.x, p.y));
        Zone.Add(Player, spot.x, spot.y);
        UpdateFov();
        SyncLowHpState();
    }

    // 讀檔用：世界、時間、冒險者都已經從存檔放回去
    internal GameState(ZoneManager world, Zone zone, GameObject player, long segments, Gait gait, IEnumerable<string> log,
        IEnumerable<Quest> quests, IEnumerable<string> knownVillages, IEnumerable<KeyValuePair<string, bool>>? autoPickOverrides = null,
        IEnumerable<Loadout>? loadouts = null)
    {
        rng = new Random(world.WorldSeed ^ (int)segments);
        World = world;
        World.Game = this;
        Actions.Rng = rng;
        Actions.ForcedPlayerTurn = ForcedPlayerTurn;
        Actions.ReturnEachTurn = () => VoluntarySleep != null;
        Zone = zone;
        Player = player;
        Actions.Segments = segments;
        Gait = gait;
        Log.AddRange(log);
        Quests.AddRange(quests);
        KnownVillages.UnionWith(knownVillages);
        foreach (var kv in autoPickOverrides ?? Enumerable.Empty<KeyValuePair<string, bool>>()) AutoPickOverrides[kv.Key] = kv.Value;
        Loadouts.AddRange(loadouts ?? Enumerable.Empty<Loadout>());
        UpdateFov();
        SyncLowHpState();
        // 睡到一半存的檔：接著睡
        if (VoluntarySleep is { } sleep) BeginAuto(AutoKind.Sleep, sleep.Duration);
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
        ClearBump();
        Spend(ActionManager.ActionCost);
    }

    // 冒險者往 (dx, dy)：那格有敵人就攻擊；有不敵對的生物就跟牠換位置（照 C18）；
    // 有關著的門就打開並走進去（照 C21）；走出地圖邊緣就到隔壁區；撞牆不花時間
    public void PlayerStep(int dx, int dy)
    {
        if (PlayerDead) return;
        if (OnWorldMap) { WorldStep(dx, dy); return; }
        int tx = Player.X + dx, ty = Player.Y + dy;
        if (!Zone.Inside(tx, ty)) { if (!BlockedByEnclosure()) CrossEdge(dx, dy, tx, ty); return; }
        if (Zone.CreatureAt(tx, ty) is { } target)
        {
            if (target.GetPart<Brain>() is not { Hostile: true })
            {
                if (!BlockedByEnclosure() && !TooHeavyToMove()) Bump(target, tx, ty);
                return;
            }
            PlayerAttack(target);
            return;
        }
        if (BlockedByEnclosure() || TooHeavyToMove()) return;
        // 走進關著的門（照 Qud 的 Door）：打開並走進去，只花走一步的時間；鎖著的要有鑰匙才開得了（T7）
        if (Zone.ObjectsAt(tx, ty).FirstOrDefault(o => o.GetPart<Door>() is { Open: false }) is { } doorObject)
        {
            var door = doorObject.GetPart<Door>()!;
            if (door.Locked && !TryUnlock(Player, doorObject, door)) return;
            if (!PlayerCanLeave()) return;
            door.Set(true);
            Log.Add("你打開了門。");
        }
        else if (Zone.CanEnter(Player, tx, ty) && !PlayerCanLeave()) return;
        if (!Zone.TryMove(Player, tx, ty))
        {
            var blocker = Zone.ObjectsAt(tx, ty).FirstOrDefault(o => o != Player &&
                (o.GetPart<Physics>()?.Solid == true || (o.IsCreature && !o.IsDead)));
            BumpInto(blocker);
            return;
        }
        straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (dx, dy);
        if (StairsHere is { } s) Log.Add($"你經過了{s.Name}。");
        AutoPickHere();
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 撞到不敵對的生物（照 Qud 的 GameObject.Move、CanBePositionSwapped）：跟牠換位置，花一步的時間；
    // 牠換不了（CanSwap）或走不進冒險者原本那一格，就寫動不了、不花時間
    private void Bump(GameObject target, int tx, int ty)
    {
        if (!CanSwap(target) || !Zone.CanEnter(target, Player.X, Player.Y, Player))
        {
            Log.Add($"{target.Name}動不了。");
            return;
        }
        if (!PlayerCanLeave()) return;
        int ox = Player.X, oy = Player.Y;
        Zone.Remove(Player);
        Zone.Remove(target);
        Zone.Add(target, ox, oy);
        Zone.Add(Player, tx, ty);
        straightSteps = (tx - ox, ty - oy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (tx - ox, ty - oy);
        if (StairsHere is { } s) Log.Add($"你經過了{s.Name}。");
        AutoPickHere();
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
                PlayerAttack(target);
                return;
            }
            if (TooHeavyToMove()) return;
            if (!CanSwap(target) || !Zone.CanEnter(target, Player.X, Player.Y, Player) || !next.CanEnter(Player, nx, ny, target))
            {
                Log.Add($"{target.Name}動不了。");
                return;
            }
            if (!PlayerCanLeave()) return;
            int ox = Player.X, oy = Player.Y;
            KeepRunning(Zone);
            Zone.Remove(Player);
            next.Remove(target);
            ForgetPlaces(target);
            Zone.Add(target, ox, oy);
            Arrive(next, nx, ny);
            straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
            lastDir = (dx, dy);
            AutoPickHere();
            Spend(ActionManager.MoveCost(PlayerMoveSpeed));
            return;
        }
        if (TooHeavyToMove()) return;
        // 關著的門打得開，再走過去（照 C21）；鎖著的要有鑰匙才開得了（T7）
        if (next.ObjectsAt(nx, ny).FirstOrDefault(o => o.GetPart<Door>() is { Open: false }) is { } doorObject)
        {
            var door = doorObject.GetPart<Door>()!;
            if (door.Locked && !TryUnlock(Player, doorObject, door)) return;
            if (!PlayerCanLeave()) return;
            door.Set(true);
            Log.Add("你打開了門。");
        }
        else if (next.CanEnter(Player, nx, ny) && !PlayerCanLeave()) return;
        if (!next.CanEnter(Player, nx, ny))
        {
            var blocker = next.ObjectsAt(nx, ny).FirstOrDefault(o => o != Player &&
                (o.GetPart<Physics>()?.Solid == true || (o.IsCreature && !o.IsDead)));
            BumpInto(blocker);
            return;
        }
        straightSteps = (dx, dy) == lastDir ? straightSteps + 1 : 0;
        lastDir = (dx, dy);
        MoveTo(next, nx, ny);
        AutoPickHere();
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 站在樓梯上才能上下樓：到下一層（或上一層）的同一格。回傳有沒有換層
    public bool Climb(bool down)
    {
        if (PlayerDead || StairsHere is not { } s) return false;
        if (down ? !s.HasPart<StairsDown>() : !s.HasPart<StairsUp>()) return false;
        var z = Zone.Z + (down ? 1 : -1);
        if (!ZoneManager.Exists(Zone.WX, Zone.WY, z) || BlockedByEnclosure() || TooHeavyToMove() || !PlayerCanLeave()) return false;
        MoveTo(World.GetZone(Zone.WX, Zone.WY, z), Player.X, Player.Y);
        straightSteps = 0;
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
        return true;
    }

    private void MoveTo(Zone next, int x, int y)
    {
        KeepRunning(Zone);
        Zone.Remove(Player);
        Arrive(next, x, y);
    }

    // 冒險者到了另一區（已經從原本那一區拿掉）
    private void Arrive(Zone next, int x, int y)
    {
        var visitedBefore = next.Seen.Cast<bool>().Any(seen => seen);
        var discovered = IsNewVillage(next);
        next.Add(Player, x, y);
        LeftZone(Player);
        Zone = next;
        Target = null;
        Log.Add(Zone.Location);
        if (discovered) AwardXp(VillageXp * next.Tier);
        TryRegainBearings(next, visitedBefore);
    }

    // 撞到走不過去的東西：寫「被{名字}擋住了。」不花時間；同一樣東西連續撞只寫一次；自動動作撞到的不寫（T9）
    private void BumpInto(GameObject? blocker)
    {
        if (AutoRunning) return;
        if (hasBumped && ReferenceEquals(lastBumped, blocker)) return;
        hasBumped = true;
        lastBumped = blocker;
        Log.Add($"被{blocker?.Name ?? "東西"}擋住了。");
    }

    private void ClearBump()
    {
        hasBumped = false;
        lastBumped = null;
    }

    // 冒險者花掉能量，時間往前跑到冒險者再能動
    private void Spend(int energy)
    {
        ClearBump();
        InterruptCell = null;
        Player.GetStat(Stats.Energy)!.BaseValue -= Actions.Vary(energy);
        UpdateFov();
        Actions.RunUntilReady(RunningZones, Player, CreatureAct);
        if (Target is { Zone: null }) Target = null;
        UpdateFov();
        CheckLowHpWarning();
        if (PlayerDead) RecordDeath();
    }

    private void RecordDeath()
    {
        if (SavePath is { } path) SaveGame.ArchiveDeath(this, path, DateTime.Now);
    }

    // 看不看得清要不要看亮度。還沒有火把、日光（D3-2、D3-3），打開的話晚上和地下什麼都看不到，所以先關著
    public bool UseLight { get; set; }
    public LightLevel AmbientLight { get; set; } = LightLevel.None;

    // 看得到的範圍變了（失明、恢復）
    internal void SightChanged(GameObject who)
    {
        if (who == Player) UpdateFov();
    }

    // 失明時跟完全沒有光一樣：只看得到自己那一格，身邊摸得到的 3 格照樣記成看過
    private void UpdateFov()
    {
        Visible = Fov.Compute(Zone, Player.X, Player.Y, UseLight ? 80 : Zone.SightRadius);
        var blind = Player.HasEffect<BlindEffect>();
        var light = UseLight && !Zone.IsWorldMap ? Lighting.Compute(Zone, Player, AmbientLight) : null;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (!Visible[x, y]) continue;
                int dx = x - Player.X, dy = y - Player.Y;
                var lit = !blind && (light == null || light[x, y] > LightLevel.None);
                if (lit || dx * dx + dy * dy <= Lighting.FeelRadius * Lighting.FeelRadius) Seen[x, y] = true;
                Visible[x, y] = lit || (dx, dy) == (0, 0);
            }
    }

    internal static IEnumerable<(int x, int y)> Neighbors(int x, int y)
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
