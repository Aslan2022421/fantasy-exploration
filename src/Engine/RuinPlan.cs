namespace FantasyExploration.Engine;

// 遺跡一層的一格：天然岩石、砌的牆、地板、碎石（走得過去）、門
public enum RuinCell : byte { Rock, Wall, Floor, Rubble, Door }

// 遺跡一層的平面圖：先照種類畫出牆與地板（RuinLayouts），再接通、弄壞（RuinDamage），最後才放成物件（RuinBuilder）。
// 只在 Bounds 裡面蓋東西；外面是岩石，通到隔壁區與樓梯的坑道會挖出去。走路可以斜走，坑道與門只開在上下左右
public sealed class RuinPlan((int X0, int Y0, int X1, int Y1) bounds, Random rng)
{
    public (int X0, int Y0, int X1, int Y1) Bounds { get; } = bounds;
    public Random Rng { get; } = rng;
    public RuinCell[,] Cells { get; } = new RuinCell[Zone.Width, Zone.Height];

    // 門之後還能多開幾個的機率（%）：相鄰的兩間已經走得通時
    public int ExtraDoorPercent { get; init; } = 15;

    // 毀掉以前的房間，不含後來挖的坑道：家具與棺材照這個放，牆倒了也看得出以前是哪一間
    public List<List<(int x, int y)>> Before { get; set; } = new();

    // 長了植物的地板
    public bool[,] Overgrown { get; } = new bool[Zone.Width, Zone.Height];

    // 最底層放遺物的房間，與它唯一的出口；沒有是空的
    public HashSet<(int x, int y)> Vault { get; private set; } = new();
    public (int x, int y) VaultDoor { get; private set; }

    public static readonly (int dx, int dy)[] Sides = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    public RuinCell this[int x, int y] => Zone.Inside(x, y) ? Cells[x, y] : RuinCell.Rock;
    public bool IsOpen(int x, int y) => this[x, y] >= RuinCell.Floor;
    private static bool OnEdge(int x, int y) => x == 0 || y == 0 || x == Zone.Width - 1 || y == Zone.Height - 1;
    public static IEnumerable<(int x, int y)> All => from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) select (x, y);

    // ---- 畫 ----

    // 一間長方形的房間：外圍是牆（已經是地板的不蓋掉），裡面是地板。座標含牆
    public void Room(int x0, int y0, int x1, int y1)
    {
        for (var x = x0; x <= x1; x++)
            for (var y = y0; y <= y1; y++)
                if (x == x0 || x == x1 || y == y0 || y == y1) { if (Cells[x, y] == RuinCell.Rock) Cells[x, y] = RuinCell.Wall; }
                else Cells[x, y] = RuinCell.Floor;
    }

    // ---- 房間 ----

    // 連在一起的地板算一間，門隔開（門不算在裡面）；大的在前
    public List<List<(int x, int y)>> Rooms() => Areas(p => this[p.x, p.y] is RuinCell.Floor or RuinCell.Rubble);

    // 走得通的算一片，門也走得過去
    private List<List<(int x, int y)>> Open() => Areas(p => IsOpen(p.x, p.y));

    private static List<List<(int x, int y)>> Areas(Func<(int x, int y), bool> inside)
    {
        var seen = new bool[Zone.Width, Zone.Height];
        var areas = new List<List<(int x, int y)>>();
        foreach (var p in All)
        {
            if (seen[p.x, p.y] || !inside(p)) continue;
            var area = new List<(int x, int y)> { p };
            seen[p.x, p.y] = true;
            for (var i = 0; i < area.Count; i++)
                foreach (var n in GameState.Neighbors(area[i].x, area[i].y))
                {
                    if (seen[n.x, n.y] || !inside(n)) continue;
                    seen[n.x, n.y] = true;
                    area.Add(n);
                }
            areas.Add(area);
        }
        return areas.OrderByDescending(a => a.Count).ToList();
    }

    // 房間外面緊鄰的門
    public List<(int x, int y)> DoorsOf(IReadOnlyCollection<(int x, int y)> room) =>
        room.SelectMany(p => GameState.Neighbors(p.x, p.y)).Distinct().Where(n => this[n.x, n.y] == RuinCell.Door).ToList();

    // ---- 接通 ----

    // 只隔一道牆的房間開門：隨機挑到每一間都走得到為止，已經走得通的偶爾再多開一扇
    public void OpenDoors()
    {
        var rooms = Rooms();
        var of = new int[Zone.Width, Zone.Height];
        for (var i = 0; i < rooms.Count; i++) foreach (var (x, y) in rooms[i]) of[x, y] = i + 1;
        var group = Enumerable.Range(0, rooms.Count + 1).ToArray();
        int Root(int i) => group[i] == i ? i : group[i] = Root(group[i]);
        foreach (var p in All) if (this[p.x, p.y] == RuinCell.Door) { var beside = Sides.Select(s => (x: p.x + s.dx, y: p.y + s.dy)).Where(n => Zone.Inside(n.x, n.y) && of[n.x, n.y] > 0).Select(n => Root(of[n.x, n.y])).Distinct().ToList(); foreach (var b in beside.Skip(1)) group[Root(b)] = Root(beside[0]); }
        var joined = new HashSet<(int, int)>();
        foreach (var (x, y) in Ruins.Shuffled(All.Where(p => this[p.x, p.y] == RuinCell.Wall && !OnEdge(p.x, p.y)), Rng))
        {
            var (a, b) = of[x - 1, y] > 0 && of[x + 1, y] > 0 && !IsOpen(x, y - 1) && !IsOpen(x, y + 1) ? (of[x - 1, y], of[x + 1, y])
                : of[x, y - 1] > 0 && of[x, y + 1] > 0 && !IsOpen(x - 1, y) && !IsOpen(x + 1, y) ? (of[x, y - 1], of[x, y + 1]) : (0, 0);
            if (a == b) continue;
            if (Root(a) == Root(b) && (!joined.Add((Math.Min(a, b), Math.Max(a, b))) || Rng.Next(100) >= ExtraDoorPercent)) continue;
            joined.Add((Math.Min(a, b), Math.Max(a, b)));
            group[Root(a)] = Root(b);
            Cells[x, y] = RuinCell.Door;
        }
    }

    // 還走不通的每一片用坑道接到最近的別片；太小的空洞填起來
    public void Join(int smallest = 4)
    {
        foreach (var hole in Open().Where(a => a.Count < smallest)) foreach (var (x, y) in hole) Cells[x, y] = RuinCell.Rock;
        while (Open() is { Count: > 1 } areas)
        {
            // 小的先接；四面讓遺物的房間圍死的接不出去，換下一片試，都不行就算了
            if (!areas.AsEnumerable().Reverse().Any(from =>
                {
                    var mine = from.ToHashSet();
                    return Dig(from, p => IsOpen(p.x, p.y) && !mine.Contains(p));
                })) return;
        }
    }

    // 從樓梯、隔壁區的洞口挖進來
    public void Reach((int x, int y) at)
    {
        var alone = !IsOpen(at.x, at.y);
        Cells[at.x, at.y] = RuinCell.Floor;
        if (alone && !GameState.Neighbors(at.x, at.y).Any(n => IsOpen(n.x, n.y))) Dig(new[] { at }, p => p != at && IsOpen(p.x, p.y));
    }

    // 坑洞周圍一圈清出來，才繞得過去
    public void ClearAround((int x, int y) at)
    {
        foreach (var (x, y) in GameState.Neighbors(at.x, at.y).Append(at)) if (!IsOpen(x, y) || this[x, y] == RuinCell.Door) Cells[x, y] = RuinCell.Rubble;
    }

    // 最省力的一條路，只走上下左右：岩石比牆好挖，第一次穿過牆的地方開門。不挖進 Vault。回傳有沒有挖到
    private bool Dig(IEnumerable<(int x, int y)> from, Func<(int x, int y), bool> goal)
    {
        var came = new Dictionary<(int x, int y), (int x, int y)>();
        var queue = new PriorityQueue<((int x, int y) At, (int x, int y) From), int>();
        foreach (var p in from) queue.Enqueue((p, p), 0);
        while (queue.TryDequeue(out var step, out var spent))
        {
            if (!came.TryAdd(step.At, step.From)) continue;
            if (goal(step.At))
            {
                for (var at = step.At; came[at] != at; at = came[at])
                    if (!IsOpen(at.x, at.y)) Cells[at.x, at.y] = this[at.x, at.y] == RuinCell.Wall && Framed(at) ? RuinCell.Door : RuinCell.Floor;
                return true;
            }
            foreach (var (dx, dy) in Sides)
            {
                var n = (x: step.At.x + dx, y: step.At.y + dy);
                if (!Zone.Inside(n.x, n.y) || OnEdge(n.x, n.y) || came.ContainsKey(n) || Vault.Contains(n) || (Vault.Count > 0 && Touches(n) && !goal(n))) continue;
                queue.Enqueue((n, step.At), spent + this[n.x, n.y] switch { RuinCell.Wall => 14, RuinCell.Rock => 2 + Rng.Next(3), _ => 1 });
            }
        }
        return false;
    }

    // 左右或上下都是牆，門才卡得住
    private bool Framed((int x, int y) p) =>
        (this[p.x - 1, p.y] == RuinCell.Wall && this[p.x + 1, p.y] == RuinCell.Wall) || (this[p.x, p.y - 1] == RuinCell.Wall && this[p.x, p.y + 1] == RuinCell.Wall);

    private bool Touches((int x, int y) p) => p != VaultDoor && GameState.Neighbors(p.x, p.y).Any(Vault.Contains);

    // 沒有牆撐著的門拿掉，變成普通的開口
    public void TidyDoors()
    {
        foreach (var (x, y) in All)
            if (Cells[x, y] == RuinCell.Door)
            {
                bool Solid(int dx, int dy) => !IsOpen(x + dx, y + dy);
                if (!((Solid(-1, 0) && Solid(1, 0) && !Solid(0, -1) && !Solid(0, 1)) || (Solid(0, -1) && Solid(0, 1) && !Solid(-1, 0) && !Solid(1, 0)))) Cells[x, y] = RuinCell.Floor;
            }
    }

    // ---- 只有一個出口的房間 ----

    // 只有一扇門、大小在範圍內、不含 avoid 的房間
    public List<List<(int x, int y)>> DeadEnds(IEnumerable<(int x, int y)> avoid, int least, int most)
    {
        var no = avoid.ToHashSet();
        return Rooms().Where(r => r.Count >= least && r.Count <= most && !r.Any(no.Contains) && DoorsOf(r).Count == 1).ToList();
    }

    // 挑放遺物的房間（SultanDungeon 的 vault）：最好離上樓的樓梯遠；一間都沒有就另外蓋一間，先找實心的岩石，再不行就佔掉別的地方
    public void ChooseVault((int x, int y) stairs, IReadOnlyList<(int x, int y)> avoid)
    {
        double Away(List<(int x, int y)> room) => room.Min(p => Math.Max(Math.Abs(p.x - stairs.x), Math.Abs(p.y - stairs.y)));
        if (DeadEnds(avoid, 8, 90).OrderByDescending(Away).Take(3).ToList() is { Count: > 0 } able) Set(able[Rng.Next(able.Count)]);
        else
        {
            var solid = CarveVault(avoid, onlyRock: true) || CarveVault(avoid, onlyRock: false);
            if (solid) Join();
        }

        void Set(List<(int x, int y)> room) => (Vault, VaultDoor) = (room.ToHashSet(), DoorsOf(room)[0]);
    }

    // 找一塊夠大的地方，蓋一間小室，從門口挖到最近的路。大小由大試到小
    private bool CarveVault(IReadOnlyList<(int x, int y)> avoid, bool onlyRock)
    {
        foreach (var (w, h) in new[] { (9, 6), (7, 5), (6, 5), (5, 5), (5, 4) })
        {
            var spots = (from x in Enumerable.Range(2, Zone.Width - w - 3) from y in Enumerable.Range(2, Zone.Height - h - 3)
                where Clear(x - 1, y - 1, x + w, y + h) select (x, y)).ToList();
            if (spots.Count == 0) continue;
            var (x0, y0) = spots[Rng.Next(spots.Count)];
            for (var x = x0; x < x0 + w; x++) for (var y = y0; y < y0 + h; y++) Cells[x, y] = RuinCell.Rock;
            Room(x0, y0, x0 + w - 1, y0 + h - 1);
            var room = (from x in Enumerable.Range(x0 + 1, w - 2) from y in Enumerable.Range(y0 + 1, h - 2) select (x, y)).ToHashSet();
            var walls = new[] { (x: x0 + w / 2, y: y0, dx: 0, dy: -1), (x: x0 + w / 2, y: y0 + h - 1, dx: 0, dy: 1), (x: x0, y: y0 + h / 2, dx: -1, dy: 0), (x: x0 + w - 1, y: y0 + h / 2, dx: 1, dy: 0) };
            // 朝地圖中間的那一面開門，外面才有地方挖
            var door = walls.OrderByDescending(d => d.dx * (Zone.Width / 2 - d.x) / 2 + d.dy * (Zone.Height / 2 - d.y)).First();
            (Vault, VaultDoor) = (room, (door.x, door.y));
            Cells[door.x, door.y] = RuinCell.Door;
            var step = (x: door.x + door.dx, y: door.y + door.dy);
            Cells[step.x, step.y] = RuinCell.Floor;
            Dig(new[] { step }, p => p != step && p != VaultDoor && !room.Contains(p) && IsOpen(p.x, p.y));
            return true;
        }
        return false;

        bool Clear(int x0, int y0, int x1, int y1)
        {
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    if (OnEdge(x, y) || (onlyRock && Cells[x, y] != RuinCell.Rock) || avoid.Contains((x, y))) return false;
            return true;
        }
    }
}
