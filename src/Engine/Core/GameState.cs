namespace FantasyExploration.Engine;

// 一局遊戲：世界（ZoneManager）、時間（ActionManager）、冒險者、訊息。
// 冒險者每做一個動作就花能量，接著時間往前跑到冒險者再能動，途中在跑的區（這一區和剛離開的區）輪到的生物各自行動
public sealed partial class GameState
{
    internal readonly Random rng;
    // 撞上去（T9）：連續撞同一個東西只寫一次，做了別的事再撞才重寫；自動走路與探索不寫
    private GameObject? lastBumped;
    private bool hasBumped;

    public ZoneManager World { get; }
    public ActionManager Actions { get; } = new();
    public Zone Zone { get; private set; }
    public GameObject Player { get; }
    public GameObject? Target { get; private set; }
    public List<string> Log { get; } = new();
    public bool[,] Visible { get; private set; } = new bool[Zone.Width, Zone.Height];
    // 遊戲選項；畫面那一側換成玩家的設定
    public GameOptions Options { get; set; } = new();
    public bool[,] Seen => Zone.Seen;
    public bool PlayerDead => Player.IsDead;

    // 存檔路徑；冒險者死掉時這一局另存到 deaths 資料夾，再刪掉這個檔案（畫面那一側設定，測試用暫存路徑）
    public string? SavePath { get; set; }

    // 死因：照最後一次傷害的標記與攻擊者（Damage.DeathCause）。活了幾個回合照時間算
    public string DeathCause => Damage.DeathCause(Player.LastDamageTags, Player.LastDamageAttacker);
    public long TurnsSurvived => Actions.Segments / ActionManager.SegmentsPerTurn;

    // 現在的日期與時刻
    public Calendar Now => Calendar.At(World.WorldSeed, TurnsSurvived);

    // 冒險者和其他生物共用行走速度，騎乘另計。
    public int PlayerMoveSpeed
    {
        get
        {
            var speed = Gait.WalkSpeed(Player);
            // 騎馬（G14）：Ground 移動速度 ×2.25；世界地圖上馬不在，走一格的快慢由 GameState.WorldStep 另算（R25）
            return Player.HasEffect<RidingEffect>() && !OnWorldMap ? speed * 225 / 100 : speed;
        }
    }

    // 腳下的樓梯物件（沒有就是 null）
    public GameObject? StairsHere => Zone.ObjectsAt(Player.X, Player.Y).FirstOrDefault(o => o.HasTag("Stairs"));

    // 新的冒險者是哪個藍圖；多數測試用沒有盾牌與補給的 Adventurer，數字才不受影響
    public static string StartsAs { get; set; } = "NewAdventurer";

    // 開新的一局：冒險者站在開局村的街上。
    // openField 是同一個地方只鋪地面，沒有村子、沒有人（測試用：不用生成整個村莊再清掉，快好幾倍）
    public GameState(int seed, bool openField = false)
    {
        rng = new Random(seed);
        World = new ZoneManager(seed) { Game = this };
        Actions.Rng = rng;
        Actions.EachTurn = TurnPassed;
        Actions.ForcedPlayerTurn = ForcedPlayerTurn;
        Actions.ReturnEachTurn = () => VoluntarySleep != null;
        var (wx, wy) = World.Villages[0];
        Zone = openField ? ZoneBuilder.OpenField(World, wx, wy) : World.GetZone(wx, wy, Zone.SurfaceZ);
        Player = GameObjectFactory.Create(StartsAs, rng);
        Player.GetStat(Stats.Energy)!.BaseValue = ActionManager.ActionCost;
        // 從廣場中央開始
        var square = openField ? (x: Zone.Width / 2, y: Zone.Height / 2) : VillagePlan.Of(World, wx, wy).Square.Center;
        var spot = Around(square.x, square.y).First(p => Zone.CanEnter(Player, p.x, p.y));
        Zone.Add(Player, spot.x, spot.y);
        Signboards.Hang(World, Zone);
        UpdateFov();
        SyncLowHpState();
    }

    // 讀檔用：世界、時間、冒險者都已經從存檔放回去
    internal GameState(ZoneManager world, Zone zone, GameObject player, long segments, IEnumerable<string> log,
        IEnumerable<Quest> quests, IEnumerable<string> knownVillages, IEnumerable<KeyValuePair<string, bool>>? autoPickOverrides = null,
        IEnumerable<Loadout>? loadouts = null)
    {
        rng = new Random(world.WorldSeed ^ (int)segments);
        World = world;
        World.PlayedBy(this);
        Actions.Rng = rng;
        Actions.EachTurn = TurnPassed;
        Actions.ForcedPlayerTurn = ForcedPlayerTurn;
        Actions.ReturnEachTurn = () => VoluntarySleep != null;
        Zone = zone;
        Player = player;
        Actions.Segments = segments;
        Log.AddRange(log);
        RestoreQuests(quests);
        foreach (var v in knownVillages) MarkVillage(v);
        RestoreAutoPicks(autoPickOverrides ?? Enumerable.Empty<KeyValuePair<string, bool>>());
        RestoreLoadouts(loadouts ?? Enumerable.Empty<Loadout>());
        Signboards.Hang(World, Zone);
        UpdateFov();
        SyncLowHpState();
        // 睡到一半存的檔：接著睡
        if (VoluntarySleep is { } sleep) BeginAuto(AutoKind.Sleep, sleep.Duration);
    }

    // 每過一回合
    private void TurnPassed()
    {
        QuestsEachTurn();
        FloorsEachTurn();
        CarryTorches(Zone);
        WatchSky();
    }

    // 等一回合：花一個動作。自動等待、休息、睡覺也呼叫這裡，不會拍火
    public void Wait()
    {
        if (PlayerDead) return;
        ClearBump();
        Spend(ActionManager.ActionCost);
    }

    // 冒險者按「等一回合」：平常就是等待；著火時改成拍火（倒地時打滾），花一個動作，體溫 −100（倒地 −200），不低於 25
    public void WaitOrBeatFire()
    {
        if (PlayerDead) return;
        if (!Player.HasEffect<BurningEffect>()) { Wait(); return; }
        var rolling = Player.HasEffect<ProneEffect>();
        Player.Say(rolling ? "你在地上打滾！" : "你用手拍打身上的火！", goodFor: true);
        Thermal.Cool(Player, rolling ? 2 * BurningEffect.BeatAmount : BurningEffect.BeatAmount);
        ClearBump();
        Spend(ActionManager.ActionCost);
    }

    // 冒險者往 (dx, dy)：那格有敵人就攻擊；有不敵對的生物就跟牠換位置（照 C18）；
    // 有關著的門就打開並走進去（照 C21）；走出地圖邊緣就到隔壁區；撞牆不花時間
    public void PlayerStep(int dx, int dy)
    {
        ForgetDigQuestion();
        ForgetJumpQuestion();
        KeepSwimQuestion(dx, dy);
        if (PlayerDead) return;
        if (OnWorldMap) { WorldStep(dx, dy); return; }
        int tx = Player.X + dx, ty = Player.Y + dy;
        if (!Zone.Inside(tx, ty)) { if (!BlockedByEnclosure()) CrossEdge(dx, dy, tx, ty); return; }
        if (AsksBeforeJump(dx, dy)) return;
        if (Zone.CreatureAt(tx, ty) is { } target)
        {
            if (!IsHostile(target))
            {
                if (!BlockedByEnclosure() && !TooHeavyToMove() && !AsksBeforeSwim(Zone, tx, ty, dx, dy)) Bump(target, tx, ty);
                return;
            }
            PlayerAttack(target);
            return;
        }
        if (BlockedByEnclosure() || TooHeavyToMove() || AsksBeforeSwim(Zone, tx, ty, dx, dy)) return;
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
        var (oldX, oldY) = (Player.X, Player.Y);
        if (!Zone.TryMove(Player, tx, ty))
        {
            if (TryDig(dx, dy)) return;
            var blocker = Zone.ObjectsAt(tx, ty).FirstOrDefault(o => o != Player &&
                (o.GetPart<Physics>()?.Solid == true || (o.IsCreature && !o.IsDead)));
            BumpInto(blocker);
            return;
        }
        CarryMount(oldX, oldY);
        AutoPickHere();
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
        AutoHarvestHere();
    }

    // 撞到不敵對的生物（照 Qud 的 GameObject.Move、CanBePositionSwapped）：跟牠換位置，花一步的時間；
    // 牠換不了（CanSwap），或有一邊走不進對方那一格（魚上不了岸），就寫動不了、不花時間
    private void Bump(GameObject target, int tx, int ty)
    {
        if (!CanSwap(target) || !Zone.CanEnter(target, Player.X, Player.Y, Player) || !Zone.CanEnter(Player, tx, ty, target))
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
        CarryMount(ox, oy);
        AutoPickHere();
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
        AutoHarvestHere();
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

    internal void ClearBump()
    {
        hasBumped = false;
        lastBumped = null;
    }

    // 冒險者花掉能量，時間往前跑到冒險者再能動
    internal void Spend(int energy)
    {
        TheftOnAction();
        SettleFalls();
        ClearBump();
        ForgetSwimQuestion();
        ClearInterruptCell();
        Player.GetStat(Stats.Energy)!.BaseValue -= Actions.Vary(energy);
        UpdateFov();
        Actions.RunUntilReady(RunningZones, Player, CreatureAct);
        SettleFalls();
        UpdateFov();
        DropUnseenTarget();
        // 分隔線（照 Qud 的 ActionManager，Options.LogTurnSeparator）
        if (Options.TurnSeparator && !PlayerDead && VisibleFoes.Count > 0) Log.Add("--- 新的一回合 ---");
        CheckLowHpWarning();
        if (PlayerDead) RecordDeath();
        else AutoSaveIfDue();
    }

    // 放棄這個角色：跟死掉一樣，這一局另存到 deaths 供查閱、刪掉存檔，之後由畫面開新的一局
    public void Abandon()
    {
        if (!PlayerDead) RecordDeath();
    }

    internal void RecordDeath()
    {
        // 測試的局死了，存檔與存取點留著，回得去
        if (SavePath is { } path && !(PlayerDead && Player.HasTag(TestTags.Mode))) SaveGame.ArchiveDeath(this, path, DateTime.Now);
    }

    // 看不看得清要不要看亮度（測試不管光線時關掉）
    public bool UseLight { get; set; } = true;

    // 這一區每一格多亮：光源，地表與樓上再加日光；日光比月光弱時算月光
    private LightLevel[,] LightHere()
    {
        var light = Lighting.Compute(Zone, Player);
        if (Zone.Z <= Zone.SurfaceZ) Lighting.AddDaylight(light, Player, Math.Max(Now.DaylightRadius, Lighting.MoonRadius));
        return light;
    }

    // 看不到目標就取消（照 Qud 的 XRLCore.RenderBaseToBuffer）：走遠、天黑、火把熄掉、失明、換區都算。
    // 每次輪到冒險者時看一次；死掉、消失的不寫訊息
    internal void DropUnseenTarget()
    {
        if (Target is not { } t || (t.Zone == Zone && Visible[t.X, t.Y])) return;
        Target = null;
        if (t is { Zone: not null, IsDead: false }) Log.Add($"你看不到{t.Name}了。");
    }

    // 看得到的範圍變了（失明、恢復）
    internal void SightChanged(GameObject who)
    {
        if (who == Player) UpdateFov();
    }

    // 看得清要視線通、那一格有光；緊鄰的 8 格沒有光也看得到（Zone.AddVisibility）。身邊 3 格沒有光照樣記成看過。
    // 失明時只看得到自己那一格；下雪時遠的都看不清，再亮也一樣
    internal void UpdateFov()
    {
        Visible = Fov.Compute(Zone, Player.X, Player.Y, Zone.SightRadius);
        var blind = Player.HasEffect<BlindEffect>();
        var light = UseLight && !Zone.IsWorldMap ? LightHere() : null;
        var far = SnowSightFrom(Zone, Player.X, Player.Y) ?? int.MaxValue;
        var farSquared = (long)far * far;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (!Visible[x, y]) continue;
                int dx = x - Player.X, dy = y - Player.Y;
                var lit = !blind && dx * dx + dy * dy <= farSquared && (light == null || light[x, y] > LightLevel.None || (Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1));
                if (lit || dx * dx + dy * dy <= Lighting.FeelRadius * Lighting.FeelRadius) Seen[x, y] = true;
                Visible[x, y] = lit || (dx, dy) == (0, 0);
            }
        if (Player.HasTag(TestTags.SeeAll))
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++) Visible[x, y] = Seen[x, y] = true;
        // 見過的人記下來，重要地點之後一直找得到他
        foreach (var o in Zone.Creatures)
            if (Visible[o.X, o.Y] && o.GetPart<Talker>() is { Met: false } who) who.Met = true;
    }

    // 往 (dx, dy) 是哪一個方位
    public static string Compass(int dx, int dy)
    {
        string[] names = { "東", "東北", "北", "西北", "西", "西南", "南", "東南" };
        var angle = Math.Atan2(-dy, dx) * 180 / Math.PI;
        return names[(int)Math.Round((angle + 360) % 360 / 45) % 8];
    }

    public static IEnumerable<(int x, int y)> Neighbors(int x, int y)
    {
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                if ((dx != 0 || dy != 0) && Zone.Inside(x + dx, y + dy)) yield return (x + dx, y + dy);
    }

    // (x, y) 本身，再由近而遠往外一圈一圈
    internal static IEnumerable<(int x, int y)> Around(int x, int y)
    {
        for (var r = 0; r < Zone.Width; r++)
            for (var dx = -r; dx <= r; dx++)
                for (var dy = -r; dy <= r; dy++)
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == r && Zone.Inside(x + dx, y + dy)) yield return (x + dx, y + dy);
    }
}
