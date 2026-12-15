using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Configuration;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

// 遊戲入口：開一個 80×25 格的視窗，畫一區與冒險者 @，方向鍵走路
Settings.WindowTitle = "Fantasy Exploration";

var zone = new Zone(Environment.TickCount);

Builder config = new Builder()
    .SetWindowSizeInCells(Zone.Width, Zone.Height)
    .SetStartingScreen(_ => new ZoneScreen(zone))
    .IsStartingScreenFocused(true)
    .ConfigureFonts(true);

Game.Create(config);
Game.Instance.Run();
Game.Instance.Dispose();

// 地圖畫面：地面用 DF 的棕色，冒險者白色 @
internal sealed class ZoneScreen : Console
{
    private static readonly Color Brown = new(215, 155, 45);
    private static readonly Color Gray = new(192, 192, 192);
    private readonly Zone zone;

    public ZoneScreen(Zone zone) : base(Zone.Width, Zone.Height)
    {
        this.zone = zone;
        Redraw();
    }

    private void Redraw()
    {
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                var ch = zone.GroundAt(x, y);
                this.SetGlyph(x, y, ch, ch == '#' ? Gray : Brown, Color.Black);
            }
        this.SetGlyph(zone.PlayerX, zone.PlayerY, '@', Color.White, Color.Black);
    }

    public override bool ProcessKeyboard(Keyboard keyboard)
    {
        var (dx, dy) = keyboard.IsKeyPressed(Keys.Up) ? (0, -1)
            : keyboard.IsKeyPressed(Keys.Down) ? (0, 1)
            : keyboard.IsKeyPressed(Keys.Left) ? (-1, 0)
            : keyboard.IsKeyPressed(Keys.Right) ? (1, 0)
            : (0, 0);
        if (dx == 0 && dy == 0) return base.ProcessKeyboard(keyboard);
        if (zone.Move(dx, dy)) Redraw();
        return true;
    }
}
