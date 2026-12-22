namespace FantasyExploration.Engine;

// 跟人與物互動、自動走路
public sealed partial class GameState
{
    // 身邊（含腳下）空白鍵能用的東西；能不能用由各零件的動作決定（ObjectAction.Use）
    public List<GameObject> UsableNearby =>
        (from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            from o in Zone.ObjectsAt(Player.X + dx, Player.Y + dy)
            where o != Player && !o.IsDead && UseOf(o) is { } a && InReach(o, a)
            select o).ToList();

    public static bool CanTalk(GameObject o) => o.HasPart<Talker>() && o.GetPart<Brain>()?.Hostile != true && !o.IsDead;

    private bool Beside(GameObject o) =>
        o.Zone == Zone && Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)) <= 1;

    // 身上（背包與裝備）裡能開這扇門的鑰匙；沒有是 null（T7）
    public GameObject? KeyFor(GameObject holder, Door door)
    {
        if (door.Key.Length == 0) return null;
        var keys = door.Key.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return (holder.GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>())
            .Concat(holder.GetPart<Body>()?.Equipped.Values ?? Enumerable.Empty<GameObject>())
            .FirstOrDefault(o => keys.Contains(o.Blueprint));
    }

    // 上鎖的門：身上有鑰匙就解鎖（鑰匙不會消失）並寫訊息；沒有就寫門鎖著、不花時間。回傳門現在開得了嗎
    public bool TryUnlock(GameObject opener, GameObject doorObject, Door door)
    {
        if (!door.Locked) return true;
        if (KeyFor(opener, door) is not { } key)
        {
            if (opener == Player) Log.Add("門鎖著。");
            return false;
        }
        door.Locked = false;
        var keyName = key.GetPart<Render>()?.DisplayName ?? key.BaseName;
        if (opener == Player) Log.Add($"你用{keyName}打開了鎖。");
        else if (opener.Zone == Zone && Visible[opener.X, opener.Y]) Log.Add($"{opener.Name}用{keyName}打開了鎖。");
        return true;
    }

    // 開門或關門；門口有東西就關不上
    public void UseDoor(GameObject doorObject)
    {
        if (PlayerDead || !Beside(doorObject) || doorObject.GetPart<Door>() is not { } door) return;
        if (door.Locked && !TryUnlock(Player, doorObject, door)) return;
        if (door.Open && Zone.ObjectsAt(doorObject.X, doorObject.Y).Any(o => o.IsCreature || o.GetPart<Physics>()?.Takeable == true))
        {
            Log.Add("門口有東西擋著，關不上。");
            return;
        }
        door.Set(!door.Open);
        Log.Add(door.Open ? "你打開了門。" : "你關上了門。");
        Spend(ActionManager.ActionCost);
    }

    // 容器拿出、放進不花時間（照 Qud 的 Container、TradeScreen）；放在背包裡面的箱子也能開（T5）
    private bool CanReachContainer(GameObject container) => Beside(container) || Holds(container);

    public void TakeFrom(GameObject container, GameObject item)
    {
        if (PlayerDead || !CanReachContainer(container) || container.GetPart<Inventory>()?.Objects.Remove(item) != true) return;
        item.Holder = Player;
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

    // 一疊可以只放幾個；不能把箱子放進自己裡面，也不能放進裡面又裝著它的箱子（T5）
    public void PutInto(GameObject container, GameObject item, int count = int.MaxValue)
    {
        if (PlayerDead || container.GetPart<Inventory>() is not { } box || !Bag.Objects.Contains(item)) return;
        if (item == container || ContainsObject(item, container))
        {
            Log.Add($"不能把{item.BaseName}放進自己裡面。");
            return;
        }
        if (!CanReachContainer(container)) return;
        var part = item.Split(count);
        if (part == item) Bag.Objects.Remove(item);
        Log.Add($"你把{part.Name}放進{container.Name}。");
        box.Add(part);
        CheckQuestItems();
    }

    // outer 裡面（一層一層）有沒有 target
    private static bool ContainsObject(GameObject outer, GameObject target) =>
        outer.GetPart<Inventory>()?.Objects.Any(o => o == target || ContainsObject(o, target)) == true;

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
        if (PlayerDead || OnWorldMap || Pathfinder.FirstStep(Zone, Player, tx, ty) is not { } d) return false;
        var before = (Player.X, Player.Y, Actions.Segments);
        PlayerStep(d.dx, d.dy);
        return before != (Player.X, Player.Y, Actions.Segments);
    }
}
