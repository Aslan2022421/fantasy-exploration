using System.Reflection;
using FantasyExploration.Engine;
using SadConsole;

namespace FantasyExploration.Game;

// 替玩家動手：點選單、點地圖、走路、講話、存圖。會等畫面重畫的都是 IEnumerable<int>（回傳要等幾幀），
// 用的時候寫 foreach (var w in d.Talk(who)) yield return w;
internal sealed class Driver(App app, Layout layout, string output)
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    public App App => app;
    public GameState Game { get; private set; } = null!;
    public GameScreen Screen { get; private set; } = null!;

    public static object? Get(object from, string name) => from.GetType().GetField(name, Hidden)!.GetValue(from);
    private T? Field<T>(string name) where T : class => Get(Screen, name) as T;

    // 叫遊戲畫面裡的方法，等於按那個鍵（例如 Call("TryGoUp")、Call("Run", "Wait1")）
    public void Call(string method, params object?[] with) =>
        typeof(GameScreen).GetMethods(Hidden).First(m => m.Name == method && m.GetParameters().Length == with.Length).Invoke(Screen, with);

    public static void Say(string s) => System.Console.WriteLine(s);
    public string Where => $"{Game.Zone.Name}（{Game.Zone.WX},{Game.Zone.WY}）的 ({Game.Player.X},{Game.Player.Y})";

    public void Shot(string name)
    {
        var picture = SadConsole.Host.Global.RenderOutput;
        using var f = File.Create(Path.Combine(output, name + ".png"));
        picture.SaveAsPng(f, picture.Width, picture.Height);
    }

    // ---- 滑鼠 ----

    private static void Press(int px, int py, bool down, bool clicked) =>
        new SadConsole.Input.Mouse { ScreenPosition = new SadRogue.Primitives.Point(px, py), LeftButtonDown = down, LeftClicked = clicked }.Process();

    public static void Click(int px, int py)
    {
        Press(px, py, false, false);
        Press(px, py, true, false);
        Press(px, py, true, false);
        Press(px, py, false, true);
    }

    public void ClickMap(int x, int y)
    {
        var map = Field<MapView>("map")!;
        var (px, py) = map.PixelOf(x, y);
        Click(px + map.Cell.X / 2, py + map.Cell.Y / 2);
    }

    // ---- 視窗 ----

    public WindowSpec? Window => Field<ListWindow>("list") is { } l ? (WindowSpec)Get(l, "spec")! : null;
    public bool Trading => Field<TradeWindow>("trade") != null;
    public List<string> Rows => Window?.Rows.Select(r => r.Text).ToList() ?? new();

    // 點視窗裡含這幾個字的那一列；沒有那一列是 false
    public bool ClickRow(string part)
    {
        var l = Field<ListWindow>("list");
        var i = Rows.FindIndex(r => r.Contains(part));
        if (l == null || i < 0) return false;
        Click(l.AbsolutePosition.X + 6 * layout.TextCell.X, l.AbsolutePosition.Y + ((int)Get(l, "rowTop")! + i) * layout.TextCell.Y + 4);
        return true;
    }

    public static List<string> MenuOf(TitleScreen title) => ((ActionSpec)Get(Get(title, "menu")!, "spec")!).Items.Select(i => i.Text).ToList();

    public void ClickMenu(TitleScreen title, string item)
    {
        var menu = (ActionMenu)Get(title, "menu")!;
        Click(menu.AbsolutePosition.X + 6 * layout.TextCell.X, menu.AbsolutePosition.Y + ((int)Get(menu, "itemTop")! + MenuOf(title).IndexOf(item)) * layout.TextCell.Y + 4);
    }

    // ---- 時間 ----

    public void Tick(int times = 1)
    {
        for (var i = 0; i < times; i++) Screen.Update(TimeSpan.FromMilliseconds(200));
    }

    // 等自動走路這類的走完，或跳出視窗
    public void Settle()
    {
        for (var i = 0; i < 600 && Game.AutoRunning && Window == null; i++) Tick();
    }

    // 升級、日誌這類只要按繼續的通知，一個一個關掉
    public IEnumerable<int> Notices()
    {
        Tick(2);
        while (Rows is { Count: > 0 } rows && (rows[0].StartsWith("繼續") || rows[0] == "我知道了"))
        {
            Say($"　　通知「{Window!.Title}」：{Window.Text.Replace("\n", " / ")}");
            ClickRow(rows[0]);
            Tick(3);
            yield return 2;
        }
    }

    // ---- 玩 ----

    // 開這個種子的新局，配點用預設的，按開始
    public IEnumerable<int> NewGame(int seed)
    {
        Game = new GameState(seed);
        Screen = new GameScreen(app, Game, fresh: true);
        GameHost.Instance.Screen = Screen;
        yield return 3;
        // 點數沒用完會多問一次
        for (var i = 0; i < 2 && Field<AttributeWindow>("building") is { } build; i++)
        {
            Click(build.AbsolutePosition.X + 5 * layout.TextCell.X, build.AbsolutePosition.Y + (AttributeWindow.Rows - 3) * layout.TextCell.Y + 4);
            yield return 3;
        }
        foreach (var w in Notices()) yield return w;
    }

    // 上世界地圖走到 (wx, wy) 那一格再下來，落在那一格正中央的區
    public IEnumerable<int> TravelTo(int wx, int wy)
    {
        const int size = ZoneManager.ZonesPerCell;
        Call("TryGoUp");
        yield return 3;
        if (Window != null) { ClickRow(Rows[0]); yield return 3; }
        for (var i = 0; i < 120 && Game.OnWorldMap && (Game.Player.X, Game.Player.Y) != (wx / size, wy / size); i++)
        {
            Call("HeldStep", Math.Sign(wx / size - Game.Player.X), Math.Sign(wy / size - Game.Player.Y));
            yield return 1;
            if (ClickRow("繼續趕路")) yield return 2;
            foreach (var w in Notices()) yield return w;
        }
        if (Game.OnWorldMap) { Call("TryGoDown"); yield return 3; }
        foreach (var w in Notices()) yield return w;
    }

    // 走過地圖邊緣，一區一區走到 (wx, wy)
    public IEnumerable<int> CrossTo(int wx, int wy)
    {
        for (var i = 0; i < 120 && (Game.Zone.WX, Game.Zone.WY) != (wx, wy) && !Game.PlayerDead; i++)
        {
            var (dx, dy) = (Math.Sign(wx - Game.Zone.WX), Math.Sign(wy - Game.Zone.WY));
            if (dx != 0) dy = 0;
            Game.StartWalkEdge(dx, dy);
            Settle();
            yield return 1;
            foreach (var w in Notices()) yield return w;
            if (dx > 0 ? Game.Player.X == Zone.Width - 1 : dx < 0 ? Game.Player.X == 0 : dy > 0 ? Game.Player.Y == Zone.Height - 1 : Game.Player.Y == 0) Call("HeldStep", dx, dy);
            // 走進新的一區會要求放開方向鍵再按，這裡沒有真的鍵可以放
            typeof(GameScreen).GetField("holdStopped", Hidden)!.SetValue(Screen, false);
            yield return 1;
        }
    }

    // 走過去點這個人，直到打開對話；路上有人擋就等一回合再試
    public IEnumerable<int> Talk(GameObject who)
    {
        for (var i = 0; i < 40 && Window == null && !who.IsDead; i++)
        {
            if (i > 0) { Call("Run", "Wait1"); yield return 1; }
            if (Game.Visible[who.X, who.Y]) ClickMap(who.X, who.Y);
            else Call("StartWalk", who.X, who.Y);
            Settle();
            yield return 2;
            foreach (var w in Notices()) yield return w;
        }
        Say(Window is { } s ? $"「{s.Title}」{s.Text.Replace("\n", " / ")}　{string.Join("｜", Rows)}" : $"{who.Name}：打不開對話");
    }

    public IEnumerable<int> CloseAll()
    {
        Call("CloseWindows");
        Call("Redraw");
        Tick(2);
        yield return 3;
        foreach (var w in Notices()) yield return w;
    }
}
