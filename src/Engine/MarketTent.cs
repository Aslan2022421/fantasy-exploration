namespace FantasyExploration.Engine;

// 帳篷裡的東西擺在哪（Qud 的 PlaceObjectInRegionRect 的 Hint）：門外兩旁隔一格、裡面的角落、靠裡面的牆、隨便哪裡
public enum TentSpot { OutsideDoor, Corner, AlongWall, Anywhere }

// 一頂帳篷（照 Qud 的 Rect2D 與 ZoneBuilderSandbox.PlaceObjectOnRect）：帆布牆圍的長方形，一邊開一個沒有門板的口。
// 有一半往內縮一格（Pinch）：口在南北時縮的是後半，口在東西時縮的是前半
public sealed class MarketTent
{
    // 口離牆角至少幾格（GetRandomDoorCell 的 MinDistance）
    private const int FromCorner = 2;

    private readonly Rect plot;
    private readonly Roads.Sides side;

    public (int x, int y) Door { get; }
    public HashSet<(int x, int y)> Walls { get; } = new();

    // 裡面的格子
    public HashSet<(int x, int y)> Inside { get; }

    public MarketTent(Rect plot, Roads.Sides side, Random rng)
    {
        (this.plot, this.side) = (plot, side);
        Door = DoorOn(plot, side, FromCorner, rng);
        var (upright, pinch) = (side is Roads.Sides.North or Roads.Sides.South, side is Roads.Sides.North or Roads.Sides.South ? plot.Height / 2 : plot.Width / 2);
        // 沿著開口的方向一排一排走：縮的那半往內一格，交界那一排兩個都畫
        var (from, to) = upright ? (plot.Y1, plot.Y2) : (plot.X1, plot.X2);
        for (var i = from; i <= to; i++)
        {
            var step = i - from;
            var narrow = side is Roads.Sides.South or Roads.Sides.West ? step <= pinch : step >= pinch;
            if (narrow) Pair(i, 1);
            if (!narrow || step == pinch) Pair(i, 0);
        }
        // 頭尾兩面牆
        var (low, high) = upright ? (plot.X1, plot.X2) : (plot.Y1, plot.Y2);
        for (var i = low + 1; i < high; i++)
        {
            Walls.Add(upright ? (i, from) : (from, i));
            Walls.Add(upright ? (i, to) : (to, i));
        }
        Walls.Remove(Door);
        Inside = FromDoor(_ => false);

        void Pair(int i, int inset)
        {
            var (a, b) = upright ? (plot.X1 + inset, plot.X2 - inset) : (plot.Y1 + inset, plot.Y2 - inset);
            Walls.Add(upright ? (a, i) : (i, a));
            Walls.Add(upright ? (b, i) : (i, b));
        }
    }

    // 某一邊牆上隨便一格，離兩頭至少 margin 格
    public static (int x, int y) DoorOn(Rect p, Roads.Sides side, int margin, Random rng) => side switch
    {
        Roads.Sides.North => (rng.Next(p.X1 + margin, p.X2 - margin + 1), p.Y1),
        Roads.Sides.South => (rng.Next(p.X1 + margin, p.X2 - margin + 1), p.Y2),
        Roads.Sides.West => (p.X1, rng.Next(p.Y1 + margin, p.Y2 - margin + 1)),
        _ => (p.X2, rng.Next(p.Y1 + margin, p.Y2 - margin + 1)),
    };

    // 從口往裡走得到的格子（上下左右走），blocked 是擺了東西、走不過去的
    public HashSet<(int x, int y)> FromDoor(Func<(int x, int y), bool> blocked)
    {
        var (_, _, dx, dy) = Roads.Ways.First(w => w.Side == side);
        var (seen, queue) = (new HashSet<(int x, int y)>(), new Queue<(int x, int y)>());
        void Reach((int x, int y) p)
        {
            if (plot.Contains(p.x, p.y) && p != Door && !Walls.Contains(p) && !blocked(p) && seen.Add(p)) queue.Enqueue(p);
        }
        Reach((Door.x - dx, Door.y - dy));
        while (queue.TryDequeue(out var at))
            foreach (var (_, _, wx, wy) in Roads.Ways) Reach((at.x + wx, at.y + wy));
        return seen;
    }

    private bool IsWall(int x, int y) => Walls.Contains((x, y)) || (x, y) == Door;

    // 口的正前方與兩旁兩格內不擺東西，才走得進去（Rect2D.IsPointAdjacentToDoor）
    private bool ByDoor((int x, int y) p) => p.x == Door.x && Math.Abs(p.y - Door.y) <= 2 || p.y == Door.y && Math.Abs(p.x - Door.x) <= 2;

    // 貼著開口那面牆的一排，不算靠牆的位置
    private bool InFront((int x, int y) p) => side switch
    {
        Roads.Sides.North => p.y == plot.Y1 + 1,
        Roads.Sides.South => p.y == plot.Y2 - 1,
        Roads.Sides.West => p.x == plot.X1 + 1,
        _ => p.x == plot.X2 - 1,
    };

    public List<(int x, int y)> Spots(TentSpot where)
    {
        if (where == TentSpot.OutsideDoor)
        {
            var (_, _, dx, dy) = Roads.Ways.First(w => w.Side == side);
            return new[] { -2, 2 }.Select(i => (Door.x + dx + (dx == 0 ? i : 0), Door.y + dy + (dy == 0 ? i : 0))).Where(p => Zone.Inside(p.Item1, p.Item2)).ToList();
        }
        bool Across((int x, int y) p) => IsWall(p.x - 1, p.y) || IsWall(p.x + 1, p.y);
        bool Along((int x, int y) p) => IsWall(p.x, p.y - 1) || IsWall(p.x, p.y + 1);
        return Inside.Where(p => !ByDoor(p) && (where == TentSpot.Anywhere || !InFront(p) && (where == TentSpot.Corner ? Across(p) && Along(p) : Across(p) || Along(p))))
            .OrderBy(p => p).ToList();
    }

    // 攤商站的地方：離牆至少一格（Interior），太窄的帳篷就隨便站
    public List<(int x, int y)> Middle()
    {
        var middle = Inside.Where(p => !ByDoor(p) && !IsWall(p.x - 1, p.y) && !IsWall(p.x + 1, p.y) && !IsWall(p.x, p.y - 1) && !IsWall(p.x, p.y + 1)).OrderBy(p => p).ToList();
        return middle.Count > 0 ? middle : Spots(TentSpot.Anywhere);
    }
}
