using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 整個畫面（版面照 Caves of Qud）：上方狀態與生命長條、左邊地圖、最下面一行、右欄；
// 按 M 開「你要怎麼移動？」，G 撿東西、I 物品欄、E 裝備，站在樓梯上按 > 下樓、< 上樓
internal sealed class GameScreen : ScreenObject
{
    private readonly MapView map;
    private readonly TopBar top;
    private readonly BottomBar bottom;
    private readonly SidePanel side;
    private readonly GaitWindow gaitWindow;
    private readonly ItemMenus items;
    private readonly IFont mapFont, uiFont;
    private readonly Layout layout;
    private ListWindow? list;
    private Action? listBack;
    private GameState game;

    // 關遊戲時存這一局
    public GameState Game => game;

    public GameScreen(IFont mapFont, IFont uiFont, Layout l, GameState start)
    {
        game = start;
        this.mapFont = mapFont;
        this.uiFont = uiFont;
        layout = l;
        items = new ItemMenus(() => game, OpenList, CloseList, Redraw);
        top = Add(new TopBar(uiFont, l), 0, 0);
        map = Add(new MapView(mapFont, l.MapCell, DrawBottom), l.MapX, l.MapY);
        bottom = Add(new BottomBar(uiFont, l), 0, l.BottomY);
        side = Add(new SidePanel(uiFont, mapFont, l), l.PanelX, 0);
        gaitWindow = Add(new GaitWindow(uiFont, l.TextCell, SelectGait, CloseGait),
            (l.MapW - GaitWindow.Cols * l.TextCell.X) / 2, l.MapY + (l.MapH - GaitWindow.Rows * l.Row) / 2);
        gaitWindow.IsVisible = false;
        UseKeyboard = true;
        Redraw();
    }

    private T Add<T>(T c, int px, int py) where T : ScreenSurface
    {
        c.UsePixelPositioning = true;
        c.Position = new Point(px, py);
        Children.Add(c);
        return c;
    }

    private void Redraw()
    {
        map.Draw(game);
        top.Draw(game);
        side.Draw(game);
        DrawBottom();
        if (gaitWindow.IsVisible) gaitWindow.Draw(game.Gait);
    }

    private void DrawBottom() => bottom.Draw(game, map.HoverText(game));

    // 換上一層清單視窗；back 是按關閉或 Esc 要回到的上一層（null 就整個關掉）
    private void OpenList(string title, List<ListRow> rows, Action? back)
    {
        CloseList();
        listBack = back;
        list = new ListWindow(uiFont, mapFont, layout.TextCell, title, rows, ListBack);
        Add(list, (layout.MapW - ListWindow.Cols * layout.TextCell.X) / 2,
            layout.MapY + Math.Max(0, (layout.MapH - list.Height * layout.Row) / 2));
    }

    private void CloseList()
    {
        if (list != null) Children.Remove(list);
        list = null;
    }

    private void ListBack()
    {
        if (listBack is { } back) back(); else CloseList();
    }

    private void OpenGait()
    {
        gaitWindow.IsVisible = true;
        gaitWindow.Draw(game.Gait);
    }

    private void CloseGait() => gaitWindow.IsVisible = false;

    private void SelectGait(Gait g)
    {
        game.SetGait(g);
        Redraw();
    }

    public override bool ProcessKeyboard(Keyboard keyboard)
    {
        if (gaitWindow.IsVisible)
        {
            foreach (var g in Gait.All)
                if (keyboard.IsKeyPressed(Keys.A + (g.Key - 'a'))) SelectGait(g);
            if (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.Escape) || keyboard.IsKeyPressed(Keys.M))
                CloseGait();
            return true;
        }
        if (list is { } open)
        {
            if (keyboard.IsKeyPressed(Keys.Escape)) { ListBack(); return true; }
            for (var c = 'a'; c <= 'z'; c++)
                if (keyboard.IsKeyPressed(Keys.A + (c - 'a'))) { open.Press(c); break; }
            return true;
        }
        if (keyboard.IsKeyPressed(Keys.M)) { OpenGait(); return true; }
        if (!game.PlayerDead)
        {
            if (keyboard.IsKeyPressed(Keys.G)) { items.PickUp(); return true; }
            if (keyboard.IsKeyPressed(Keys.I)) { items.OpenInventory(); return true; }
            if (keyboard.IsKeyPressed(Keys.E)) { items.OpenEquipment(); return true; }
        }
        if (game.PlayerDead && keyboard.IsKeyPressed(Keys.R))
        {
            game = new GameState(Environment.TickCount);
            Redraw();
            return true;
        }
        // > 是 Shift＋句號、< 是 Shift＋逗號；沒按 Shift 也算
        if (keyboard.IsKeyPressed(Keys.OemPeriod)) { if (game.Climb(down: true)) Redraw(); return true; }
        if (keyboard.IsKeyPressed(Keys.OemComma)) { if (game.Climb(down: false)) Redraw(); return true; }
        if (Direction(keyboard) is not { } d) return false;
        game.PlayerStep(d.dx, d.dy);
        Redraw();
        return true;
    }

    // 方向鍵、WASD 走四方向；數字鍵區 1～9 走八方向（5 不動）
    private static (int dx, int dy)? Direction(Keyboard k)
    {
        if (k.IsKeyPressed(Keys.Up) || k.IsKeyPressed(Keys.W) || k.IsKeyPressed(Keys.NumPad8)) return (0, -1);
        if (k.IsKeyPressed(Keys.Down) || k.IsKeyPressed(Keys.S) || k.IsKeyPressed(Keys.NumPad2)) return (0, 1);
        if (k.IsKeyPressed(Keys.Left) || k.IsKeyPressed(Keys.A) || k.IsKeyPressed(Keys.NumPad4)) return (-1, 0);
        if (k.IsKeyPressed(Keys.Right) || k.IsKeyPressed(Keys.D) || k.IsKeyPressed(Keys.NumPad6)) return (1, 0);
        if (k.IsKeyPressed(Keys.NumPad7)) return (-1, -1);
        if (k.IsKeyPressed(Keys.NumPad9)) return (1, -1);
        if (k.IsKeyPressed(Keys.NumPad1)) return (-1, 1);
        if (k.IsKeyPressed(Keys.NumPad3)) return (1, 1);
        return null;
    }
}
