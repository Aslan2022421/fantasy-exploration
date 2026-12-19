namespace FantasyExploration.Engine;

// 跟人與物互動、自動走路、世界地圖移動
public sealed partial class GameState
{
    // 身邊（含腳下）能用的東西：門、容器、會說話的人
    public List<GameObject> UsableNearby =>
        (from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            from o in Zone.ObjectsAt(Player.X + dx, Player.Y + dy)
            where o != Player && !o.IsDead && (o.HasPart<Door>() || o.HasPart<Container>() || CanTalk(o))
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

    public void TakeFrom(GameObject container, GameObject item)
    {
        if (PlayerDead || !Beside(container) || container.GetPart<Inventory>()?.Objects.Remove(item) != true) return;
        Log.Add($"你從{container.Name}拿出{item.Name}。");
        Stow(item);
        CheckQuestItems();
        Spend(ActionManager.ActionCost);
    }

    public void PutInto(GameObject container, GameObject item)
    {
        if (PlayerDead || !Beside(container) || container.GetPart<Inventory>() is not { } box || !Bag.Objects.Remove(item)) return;
        box.Objects.Add(item);
        Log.Add($"你把{item.Name}放進{container.Name}。");
        CheckQuestItems();
        Spend(ActionManager.ActionCost);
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

    // 攻擊了不敵對的生物（照 Qud 的 Brain.Attacked、AIHelpBroadcastEvent）：被打的變成敵對；
    // 牠向周圍求援：20 格內、看得到牠、跟牠同一群的生物也變成敵對，其他人不變
    private void Provoke(GameObject target)
    {
        if (target.GetPart<Brain>() is not { Hostile: false } brain) return;
        brain.Hostile = true;
        brain.Friendly = false;
        Log.Add($"{target.Name}被激怒了。");
        if (brain.Group.Length == 0 || target.Zone is not { } zone) return;
        var helpers = zone.AllObjects()
            .Where(o => o != target && o.IsCreature && !o.IsDead && o.GetPart<Brain>() is { Hostile: false } &&
                        SameGroup(target, o) && Math.Max(Math.Abs(o.X - target.X), Math.Abs(o.Y - target.Y)) <= 20 &&
                        Fov.Compute(zone, o.X, o.Y, 20)[target.X, target.Y])
            .ToList();
        if (helpers.Count == 0) return;
        foreach (var o in helpers)
        {
            var b = o.GetPart<Brain>()!;
            b.Hostile = true;
            b.Friendly = false;
        }
        Log.Add($"{target.Name}的同伴也把你當成敵人了。");
    }

    // 敵人看得到你、而且近到會追過來
    public bool ThreatNear => Zone.AllObjects().Any(o => o.IsCreature && !o.IsDead && o.GetPart<Brain>() is { Hostile: true } b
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
        if (ThreatNear) { Log.Add("附近有敵人，現在走不開。"); return false; }
        if (TooHeavyToMove()) return false;
        var quickness = Player.Stat(Stats.Speed, 100);
        var zones = Math.Max(Math.Abs(wx - Zone.WX), Math.Abs(wy - Zone.WY));
        var turns = (int)Math.Round(zones * 300.0 / (quickness / 100.0) / 3.0);
        var next = World.GetZone(wx, wy, Zone.Z);
        // 落在離中央最近、又沒有敵人會馬上追過來的地方；整區都找不到才不管敵人
        var foes = next.AllObjects().Where(o => o.IsCreature && !o.IsDead && o.GetPart<Brain>()?.Hostile == true).ToList();
        var open = Around(Zone.Width / 2, Zone.Height / 2).Where(p => next.CanEnter(Player, p.x, p.y));
        var spot = open.Where(p => foes.All(f => Math.Max(Math.Abs(f.X - p.x), Math.Abs(f.Y - p.y)) > f.GetPart<Brain>()!.SightRadius + 2))
            .Concat(open).First();
        MoveTo(next, spot.x, spot.y);
        // PassAlone 把 count 個動作（每個 cost 能量）照迅捷換算成時間；cost 傳 10×迅捷，一個動作剛好過一回合
        Actions.PassAlone(Player, turns, ActionManager.SegmentsPerTurn * quickness);
        UpdateFov();
        return true;
    }
}
