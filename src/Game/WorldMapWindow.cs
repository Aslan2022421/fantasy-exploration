using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 世界地圖：一格是一區。去過的草原 "、村莊 =，打聽到的村莊暗色 =，任務要去的地方 !，沒去過的 ·，冒險者 @。
// 方向鍵或滑鼠選一格，Enter、點「前往」或再點一次同一格就過去
internal sealed class WorldMapWindow : Console
{
    public const int Cols = 72, Rows = 19;
    private const int TextX = 32, GoY = 12, GoW = 8;

    private readonly GameState game;
    private readonly Console grid;
    private readonly Action<int, int> go;
    private readonly Action close;
    private int cx, cy;

    public WorldMapWindow(IFont uiFont, IFont mapFont, Layout l, GameState game, Action<int, int> go, Action close) : base(Cols, Rows)
    {
        this.game = game;
        this.go = go;
        this.close = close;
        (cx, cy) = (game.Zone.WX, game.Zone.WY);
        Font = uiFont;
        FontSize = l.TextCell;
        Surface.DefaultBackground = Color.Black;
        grid = new Console(ZoneManager.WorldWidth, ZoneManager.WorldHeight) { Font = mapFont, FontSize = new Point(18 * l.K, 18 * l.K) };
        grid.UsePixelPositioning = true;
        grid.Position = new Point(2 * l.TextCell.X, 4 * l.Row);
        grid.UseMouse = false;
        Children.Add(grid);
        Draw();
    }

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 2, "世界地圖", Color.White);
        UiText.Box(this, Cols - 9, 1, 8, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, Cols - 7, 2, "關閉", Color.White);
        for (var x = 0; x < ZoneManager.WorldWidth; x++)
            for (var y = 0; y < ZoneManager.WorldHeight; y++)
            {
                var (glyph, color) = Cell(x, y);
                grid.SetGlyph(x, y, Cp437.Of(glyph), Palette.Of(color), x == cx && y == cy ? new Color(0, 70, 110) : Color.Black);
            }

        bool here = cx == game.Zone.WX && cy == game.Zone.WY, visited = game.VisitedZone(cx, cy);
        var village = game.World.IsVillage(cx, cy) && (visited || game.KnownVillages.Contains($"{cx}.{cy}"));
        UiText.Print(this, TextX, 4, village ? "村莊" : visited ? "草原" : "沒去過的地方", Palette.Of(DfColor.Yellow));
        int dx = cx - game.Zone.WX, dy = cy - game.Zone.WY;
        UiText.Print(this, TextX, 5, here ? "你在這裡" : $"{GameState.Compass(dx, dy)}　{Math.Max(Math.Abs(dx), Math.Abs(dy))} 區", Color.White);
        var line = 7;
        foreach (var q in QuestsAt(cx, cy))
            foreach (var t in UiText.Wrap($"任務「{q.Title}」：{q.Status}", Cols - TextX - 2))
                UiText.Print(this, TextX, line++, t, Palette.Of(DfColor.LightCyan));
        if (here) return;
        UiText.Box(this, TextX, GoY, GoW, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, TextX + 2, GoY + 1, "前往", Color.White);
    }

    private IEnumerable<Quest> QuestsAt(int x, int y) => game.Quests.Where(q => !q.TurnedIn &&
        (q.GiverZone == ZoneManager.MakeId(x, y, Zone.SurfaceZ) || (q.Kind == QuestKind.Fetch && q.Target == ZoneManager.MakeId(x, y, Zone.SurfaceZ + 1))));

    private (string, DfColor) Cell(int x, int y)
    {
        if (x == game.Zone.WX && y == game.Zone.WY) return ("@", DfColor.White);
        if (QuestsAt(x, y).Any(q => q.Ready == (q.GiverZone == ZoneManager.MakeId(x, y, Zone.SurfaceZ)))) return ("!", DfColor.LightCyan);
        var village = game.World.IsVillage(x, y);
        if (game.VisitedZone(x, y)) return village ? ("=", DfColor.Yellow) : ("\"", DfColor.Green);
        return village && game.KnownVillages.Contains($"{x}.{y}") ? ("=", DfColor.Brown) : ("·", DfColor.DarkGray);
    }

    private void Select(int x, int y)
    {
        cx = Math.Clamp(x, 0, ZoneManager.WorldWidth - 1);
        cy = Math.Clamp(y, 0, ZoneManager.WorldHeight - 1);
        Draw();
    }

    public void Press(Keyboard k, (int dx, int dy)? direction)
    {
        if (k.IsKeyPressed(Keys.Escape)) close();
        else if (k.IsKeyPressed(Keys.Enter)) go(cx, cy);
        else if (direction is { } d) Select(cx + d.dx, cy + d.dy);
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject || !state.Mouse.LeftClicked) return base.ProcessMouse(state);
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        var pixel = state.SurfacePixelPosition - grid.Position;
        var cell = new Point(pixel.X / grid.FontSize.X, pixel.Y / grid.FontSize.Y);
        if (x >= Cols - 9 && y >= 1 && y <= 3) close();
        else if (x >= TextX && x < TextX + GoW && y >= GoY && y < GoY + 3) go(cx, cy);
        else if (pixel.X >= 0 && pixel.Y >= 0 && cell.X < ZoneManager.WorldWidth && cell.Y < ZoneManager.WorldHeight)
        {
            if (cell.X == cx && cell.Y == cy) go(cx, cy); else Select(cell.X, cell.Y);
        }
        return true;
    }
}
