namespace FantasyExploration.Engine;

// 跟人與物互動、自動走路、世界地圖移動
public sealed partial class GameState
{
    // 身邊（含腳下）空白鍵能用的東西；能不能用由各零件的動作決定（ObjectAction.Use）
    public List<GameObject> UsableNearby =>
        (from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            from o in Zone.ObjectsAt(Player.X + dx, Player.Y + dy)
            where o != Player && !o.IsDead && UseOf(o) != null
            select o).ToList();

    public static bool CanTalk(GameObject o) => o.HasPart<Talker>() && o.GetPart<Brain>()?.Hostile != true && !o.IsDead;

    private bool Beside(GameObject o) =>
        o.Zone == Zone && Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)) <= 1;

    // 開門或關門；門口有東西就關不上
    public void UseDoor(GameObject doorObject)
    {
        if (PlayerDead || !Beside(doorObject) || doorObject.GetPart<Door>() is not { } door) return;
        if (door.Open && Zone.ObjectsAt(doorObject.X, doorObject.Y).Any(o => o.IsCreature || o.GetPart<Physics>()?.Takeable == true))
        {
            Log.Add("門口有東西擋著，關不上。");
            return;
        }
        door.Set(!door.Open);
        Log.Add(door.Open ? "你打開了門。" : "你關上了門。");
        Spend(ActionManager.ActionCost);
    }

    // 容器拿出、放進不花時間（照 Qud 的 Container、TradeScreen）
    public void TakeFrom(GameObject container, GameObject item)
    {
        if (PlayerDead || !Beside(container) || container.GetPart<Inventory>()?.Objects.Remove(item) != true) return;
        Log.Add($"你從{container.Name}拿出{item.Name}。");
        Trespass(item);
        Stow(item);
        CheckQuestItems();
    }

    // 打開容器看裡面：別人的會惹到主人（畫面先問過）；開過的記下來，自動探索不會再開一次
    public void OpenedContainer(GameObject container)
    {
        container.Tags["Opened"] = "1";
        Trespass(container);
    }

    // 一疊可以只放幾個
    public void PutInto(GameObject container, GameObject item, int count = int.MaxValue)
    {
        if (PlayerDead || !Beside(container) || container.GetPart<Inventory>() is not { } box || !Bag.Objects.Contains(item)) return;
        var part = item.Split(count);
        if (part == item) Bag.Objects.Remove(item);
        Log.Add($"你把{part.Name}放進{container.Name}。");
        box.Add(part);
        CheckQuestItems();
    }

    // 強制攻擊那個方向（撞上去不會打的中立、友好生物）
    public void ForceAttack(int dx, int dy)
    {
        if (PlayerDead) return;
        if (Zone.CreatureAt(Player.X + dx, Player.Y + dy) is not { } target)
        {
            Log.Add("那裡沒有可以攻擊的對象。");
            return;
        }
        Provoke(target);
        Attack(Player, target);
        straightSteps = 0;
        Spend(ActionManager.ActionCost);
    }

    // 強制攻擊指定那一格（S12，Ctrl＋\ 選格、Ctrl＋左鍵）：旁邊直接打（不敵對、非生物也打），遠的走過去；
    // 那一格沒有有生命值的東西就寫沒有對象
    public void ForceAttackCell(int x, int y)
    {
        if (PlayerDead || !Zone.Inside(x, y) || (x, y) == (Player.X, Player.Y)) return;
        // 看不到的生物、沒看過的格子不能當對象，不然會洩漏那裡有什麼
        var target = !Seen[x, y] ? null : (Visible[x, y] ? Zone.CreatureAt(x, y) : null)
            ?? Zone.ObjectsAt(x, y).FirstOrDefault(o => o != Player && !o.IsCreature && !o.IsDead && o.GetStat(Stats.Hitpoints) != null);
        if (target == null)
        {
            Log.Add("那裡沒有可以攻擊的對象。");
            return;
        }
        if (Math.Max(Math.Abs(target.X - Player.X), Math.Abs(target.Y - Player.Y)) <= 1)
        {
            Provoke(target);
            Attack(Player, target);
            straightSteps = 0;
            Spend(ActionManager.ActionCost);
            return;
        }
        StartWalkTo(target.X, target.Y, foe: target);
    }

    // 強制攻擊樓梯另一頭的同格（S12，Ctrl＋Num − 是上方 −1、Ctrl＋Num ＋ 是下方 +1）：
    // 要站在往那一頭的樓梯上，另一區同一格要有生物
    public void ForceAttackStairs(int dz)
    {
        if (PlayerDead || dz == 0) return;
        if (StairsHere is not { } s)
        {
            Log.Add("你不在樓梯上。");
            return;
        }
        if (!(dz > 0 ? s.HasPart<StairsDown>() : s.HasPart<StairsUp>()))
        {
            Log.Add("那裡沒有可以攻擊的對象。");
            return;
        }
        var z = Zone.Z + (dz > 0 ? 1 : -1);
        if (!ZoneManager.Exists(Zone.WX, Zone.WY, z) || World.GetZone(Zone.WX, Zone.WY, z).CreatureAt(Player.X, Player.Y) is not { } target)
        {
            Log.Add("那裡沒有可以攻擊的對象。");
            return;
        }
        Provoke(target);
        Attack(Player, target);
        straightSteps = 0;
        Spend(ActionManager.ActionCost);
    }

    // 攻擊旁邊指定的東西：生物，或有生命值的物體（樹、門、箱子、地上的物品），照 Qud 的 Physics「Attack」動作
    public void AttackObject(GameObject target)
    {
        if (PlayerDead || target == Player || !Beside(target) || target.IsDead || target.GetStat(Stats.Hitpoints) == null) return;
        Provoke(target);
        Attack(Player, target);
        straightSteps = 0;
        Spend(ActionManager.ActionCost);
    }

    // 鎖定目標；null 是取消。有生命值的都能鎖定，自己不行（照 Qud 的 CanBeTargetedByPlayer）。不花時間
    public void SetTarget(GameObject? target)
    {
        if (target != null && (target == Player || target.Zone != Zone || target.IsDead || target.GetStat(Stats.Hitpoints) == null)) return;
        Target = target;
    }

    // 攻擊了不敵對的生物（照 Qud 的 Brain.Attacked、AIHelpBroadcastEvent）：被打的變成敵對；
    // 牠向周圍求援：20 格內、看得到牠、跟牠同一群的生物也變成敵對，其他人不變
    private void Provoke(GameObject target)
    {
        if (target.GetPart<Brain>() is not { Hostile: false } brain) return;
        brain.Hostile = true;
        brain.Friendly = false;
        Log.Add($"{target.Name}被激怒了。");
        if (brain.Group.Length == 0 || target.Zone is not { } zone) return;
        if (CallForHelp(zone, target.X, target.Y, brain.Group, target) == 0) return;
        Log.Add($"{target.Name}的同伴也把你當成敵人了。");
    }

    // 附近有敵人是指幾步以內碰得到
    private const int ThreatSteps = 7;

    // 附近有敵人（照 Qud 的 GameObject.AreHostilesNearby）：從冒險者那一格往外，只經過不擋路的格子，
    // 走 7 步以內碰得到敵對的生物就算有，不管看不看得到，隔壁區和樓梯那一頭也算。關著的門打得開，不算擋路
    public bool ThreatNear
    {
        get
        {
            var start = (Zone, Player.X, Player.Y);
            var seen = new HashSet<(Zone zone, int x, int y)> { start };
            var queue = new Queue<((Zone zone, int x, int y) Cell, int Steps)>();
            queue.Enqueue((start, 0));
            while (queue.Count > 0)
            {
                var ((zone, x, y), steps) = queue.Dequeue();
                if (steps > 0 && zone.CreatureAt(x, y) is { } c && c != Player && c.GetPart<Brain>()?.Hostile == true) return true;
                if (steps == ThreatSteps) continue;
                foreach (var next in StepsFrom(zone, x, y))
                {
                    if (!seen.Add(next) || next.zone.ObjectsAt(next.x, next.y).Any(o => o.GetPart<Physics>()?.Solid == true)) continue;
                    queue.Enqueue((next, steps + 1));
                }
            }
            return false;
        }
    }

    // 看得到的敵人進到牠的 SightRadius 以內：自動走路要停（跟能不能前往世界地圖的 ThreatNear 分開）
    public bool FoeInSight => Zone.AllObjects().Any(o => o.IsCreature && !o.IsDead && o.GetPart<Brain>() is { Hostile: true } b
        && Visible[o.X, o.Y] && Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)) <= b.SightRadius);

    // 往目的地走一步；回傳還有沒有路要走（到了、走不到、沒動成都是 false）
    public bool WalkToward(int tx, int ty)
    {
        if (PlayerDead || Pathfinder.FirstStep(Zone, Player, tx, ty) is not { } d) return false;
        var before = (Player.X, Player.Y, Actions.Segments);
        PlayerStep(d.dx, d.dy);
        return before != (Player.X, Player.Y, Actions.Segments);
    }

    public bool VisitedZone(int wx, int wy) => World.Zones.ContainsKey(ZoneManager.MakeId(wx, wy, Zone.SurfaceZ));

    // 在世界地圖上移動到另一區：只能從地表出發、附近不能有敵人。
    // 一區＝300 ÷（迅捷 ÷ 100）÷ 3 回合（Qud 一格 3×3 區，這裡一格一區；草原倍率 1），走幾區就乘幾倍，路上照樣回復生命
    public bool TravelTo(int wx, int wy)
    {
        if (PlayerDead || Zone.Z != Zone.SurfaceZ || !ZoneManager.Exists(wx, wy, Zone.Z) || (wx == Zone.WX && wy == Zone.WY)) return false;
        if (ThreatNear) { Log.Add("附近有敵人！"); return false; }
        if (Player.IsOverburdened) { Log.Add("你帶的東西太重，走不動！"); return false; }
        var quickness = Player.Stat(Stats.Speed, 100);
        var zones = Math.Max(Math.Abs(wx - Zone.WX), Math.Abs(wy - Zone.WY));
        var turns = (int)Math.Round(zones * 300.0 / (quickness / 100.0) / 3.0);
        var next = World.GetZone(wx, wy, Zone.Z);
        // 落在離中央最近的安全格子：離這一區的敵人超過 MaxSpotRadius（牠們找不到），離隔壁區的敵人超過 ThreatSteps
        // （牠們只有鎖定了才會跨區）；整區都沒有就挑最寬裕的。敵人的位置換成 next 的座標
        var foes = World.Zones.Values
            .Where(z => z.Z == next.Z && Math.Abs(z.WX - next.WX) <= 1 && Math.Abs(z.WY - next.WY) <= 1)
            .SelectMany(z => z.AllObjects()
                .Where(o => o.IsCreature && !o.IsDead && o.GetPart<Brain>()?.Hostile == true)
                .Select(o => (X: (z.WX - next.WX) * Zone.Width + o.X, Y: (z.WY - next.WY) * Zone.Height + o.Y,
                    Keep: z == next ? MaxSpotRadius : ThreatSteps))).ToList();
        int Spare((int x, int y) p) =>
            foes.Count == 0 ? int.MaxValue : foes.Min(f => Math.Max(Math.Abs(f.X - p.x), Math.Abs(f.Y - p.y)) - f.Keep);
        var open = Around(Zone.Width / 2, Zone.Height / 2).Where(p => next.CanEnter(Player, p.x, p.y)).ToList();
        var safe = open.FindIndex(p => Spare(p) > 0);
        var spot = safe >= 0 ? open[safe] : open.MaxBy(Spare);
        MoveTo(next, spot.x, spot.y);
        // PassAlone 把 count 個動作（每個 cost 能量）照迅捷換算成時間；cost 傳 10×迅捷，一個動作剛好過一回合
        Actions.PassAlone(Player, turns, ActionManager.SegmentsPerTurn * quickness);
        UpdateFov();
        return true;
    }
}
