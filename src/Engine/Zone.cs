namespace FantasyExploration.Engine;

// 一區：照 Caves of Qud 的大小，80×25 格。這是新引擎的起點，之後改成一格一串物件（見 design/PLAN.md v0.2）。
public sealed class Zone
{
    public const int Width = 80;
    public const int Height = 25;

    private readonly char[,] ground = new char[Width, Height];

    public int PlayerX { get; private set; }
    public int PlayerY { get; private set; }

    public Zone(int seed)
    {
        // 暫時的地面：照 DF 的粗糙地面字 . , ` ' 依種子挑，邊界一圈是牆
        var rng = new Random(seed);
        var marks = new[] { '.', ',', '`', '\'' };
        for (var x = 0; x < Width; x++)
            for (var y = 0; y < Height; y++)
                ground[x, y] = x == 0 || y == 0 || x == Width - 1 || y == Height - 1 ? '#' : marks[rng.Next(marks.Length)];
        PlayerX = Width / 2;
        PlayerY = Height / 2;
    }

    public char GroundAt(int x, int y) => Inside(x, y) ? ground[x, y] : ' ';

    public static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public bool Passable(int x, int y) => Inside(x, y) && ground[x, y] != '#';

    // 往 (dx, dy) 走一格；走不過去回傳 false，位置不變
    public bool Move(int dx, int dy)
    {
        int nx = PlayerX + dx, ny = PlayerY + dy;
        if (!Passable(nx, ny)) return false;
        PlayerX = nx;
        PlayerY = ny;
        return true;
    }
}
