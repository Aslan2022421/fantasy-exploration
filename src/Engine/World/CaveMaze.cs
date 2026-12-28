namespace FantasyExploration.Engine;

// 地下的骨架（照 Qud 的 ZoneBuilders.Cave.TunnelMaze）：一座跟世界一樣大的立體迷宮，一格是一區，
// 決定每一區通往哪幾邊、有沒有上下樓梯。迷宮是連通的，所以從任何一區都走得到最深的一層。
// 整座由世界種子決定，不用存檔。自訂：Qud 每 30 層重複一次，第 40 與 41 層之間沒有樓梯；這裡做滿全部層數
public sealed class CaveMaze
{
    [Flags]
    public enum Exits : byte { None = 0, North = 1, South = 2, East = 4, West = 8, Up = 16, Down = 32 }

    private static readonly (Exits Go, Exits Back, int DX, int DY, int DZ)[] Ways =
    {
        (Exits.North, Exits.South, 0, -1, 0), (Exits.South, Exits.North, 0, 1, 0),
        (Exits.East, Exits.West, 1, 0, 0), (Exits.West, Exits.East, -1, 0, 0),
        (Exits.Up, Exits.Down, 0, 0, -1), (Exits.Down, Exits.Up, 0, 0, 1),
    };

    private readonly int width, height, depth;
    private readonly Exits[] cells;

    // 從一格開始往沒去過的鄰格挖，走到死路就退回上一格，直到全部挖完
    public CaveMaze(int width, int height, int depth, int seed)
    {
        (this.width, this.height, this.depth) = (width, height, depth);
        cells = new Exits[width * height * depth];
        var rng = new Random(seed);
        var trail = new Stack<int>();
        trail.Push(0);
        var open = new int[Ways.Length];
        while (trail.Count > 0)
        {
            var at = trail.Peek();
            int x = at % width, y = at / width % height, z = at / (width * height), count = 0;
            for (var i = 0; i < Ways.Length; i++)
            {
                int nx = x + Ways[i].DX, ny = y + Ways[i].DY, nz = z + Ways[i].DZ;
                if (Inside(nx, ny, nz) && cells[Index(nx, ny, nz)] == Exits.None) open[count++] = i;
            }
            if (count == 0) { trail.Pop(); continue; }
            var way = Ways[open[rng.Next(count)]];
            var next = Index(x + way.DX, y + way.DY, z + way.DZ);
            cells[at] |= way.Go;
            cells[next] |= way.Back;
            trail.Push(next);
        }
    }

    // level 是地下第幾層，從 0 起算
    public Exits At(int x, int y, int level) => Inside(x, y, level) ? cells[Index(x, y, level)] : Exits.None;

    private bool Inside(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < width && y < height && z < depth;
    private int Index(int x, int y, int z) => (z * height + y) * width + x;
}
