using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 右欄（照 Qud）：地點與小地圖、附近物品（圖示＋方位箭頭＋名稱＋重量，點了開動作選單；腳下的在前，再來生物、其他東西，各自近的在前）、
// 訊息紀錄（新的在下面，放不下時舊的往上捲掉，全部的在日誌頁）
internal sealed class SidePanel : Console
{
    private static readonly Color HeaderBg = new(20, 38, 38), HeaderText = new(119, 150, 160), Rule = new(45, 70, 70);
    private static readonly string[] Arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };

    private readonly MiniMap mini;
    private readonly Console glyphs;
    private const int NearbyMax = 8;
    // 小地圖佔幾行；兩個標題在哪一行看小地圖、附近物品開不開（選項），關掉的位置讓給下面
    private readonly int miniRows, rowHeight, glyphX;
    private int header, logHeader;
    private readonly Action<GameObject> onThing;
    // 現在列出來的附近物品，點一列就對它做事
    private List<GameObject> things = new();

    public SidePanel(IFont uiFont, IFont mapFont, Layout l, Action<GameObject> onThing) : base(l.PanelCols, l.PanelRows)
    {
        this.onThing = onThing;
        Font = uiFont;
        FontSize = l.TextCell;
        // 底要實心：透明的底合成時會再乘一次透明度，字會變細
        Surface.DefaultBackground = Color.Black;
        // 小地圖一格幾點：盡量佔滿右欄的寬，高度最多佔右欄的三分之一
        var dot = Math.Max(1, Math.Min(l.PanelW / Zone.Width, l.PanelRows * l.Row / 3 / Zone.Height));
        mini = new MiniMap(mapFont, dot);
        mini.UsePixelPositioning = true;
        mini.Position = new Point((l.PanelW - mini.WidthPixels) / 2, l.Row + l.Row / 4);
        Children.Add(mini);
        miniRows = (mini.HeightPixels + l.Row / 2 + l.Row - 1) / l.Row + 1;
        (rowHeight, glyphX) = (l.Row, l.TextCell.X);
        // 附近物品的圖示用地圖字型，一個圖示佔兩個半格寬、一行高
        glyphs = new Console(1, NearbyMax) { Font = mapFont, FontSize = new Point(l.TextCell.X * 2, l.Row), UseMouse = false };
        glyphs.UsePixelPositioning = true;
        Children.Add(glyphs);
    }

    public void Draw(GameState game)
    {
        this.Clear();
        glyphs.Clear();
        mini.IsVisible = game.Options.ShowMiniMap;
        if (mini.IsVisible)
        {
            mini.Draw(game);
            Header(0, game.Zone.Location);
        }
        glyphs.IsVisible = game.Options.ShowNearby;
        header = mini.IsVisible ? miniRows : 0;
        logHeader = header + (glyphs.IsVisible ? 1 + NearbyMax : 0);
        glyphs.Position = new Point(glyphX, (header + 1) * rowHeight);
        things = new();
        if (glyphs.IsVisible) DrawNearby(game);
        DrawLog(game);
        // 跟地圖隔開的直線
        for (var y = 0; y < Height; y++) UiText.VLine(this, 0, y, Rule);
    }

    private void Header(int y, string title)
    {
        UiText.FillRow(this, y, 0, Width, HeaderBg);
        UiText.Print(this, 2, y, title, HeaderText);
    }

    private void DrawNearby(GameState game)
    {
        Header(header, "附近物品");
        var p = game.Player;
        things = game.Zone.AllObjects()
            .Where(o => o != p && game.Visible[o.X, o.Y] && Notable(o))
            .OrderBy(o => o.X == p.X && o.Y == p.Y ? 0 : o.IsCreature ? 1 : 2)
            .ThenBy(o => Math.Max(Math.Abs(o.X - p.X), Math.Abs(o.Y - p.Y)))
            .Take(NearbyMax).ToList();
        for (var i = 0; i < things.Count; i++)
        {
            var o = things[i];
            var r = o.GetPart<Render>()!;
            glyphs.SetGlyph(0, i, Cp437.Of(r), Palette.OfMap(r.ShownColor));
            var y = header + 1 + i;
            var here = o.X == p.X && o.Y == p.Y;
            if (!here) UiText.Print(this, 4, y, Arrow(o.X - p.X, o.Y - p.Y), Palette.Of(DfColor.LightGray));
            // 拿得動的在右邊寫重量
            var weight = o.GetPart<Physics>()?.Takeable == true ? $"重 {o.Weight}" : "";
            var weightX = Width - 1 - UiText.Width(weight);
            // 腳下的沒有箭頭，從箭頭那一欄寫起，後面的字才放得下
            var nameX = here ? 4 : 7;
            var room = weightX - nameX - 1;
            var name = game.ShownName(o.Name);
            UiText.PrintName(this, nameX, y, MenuHost.Fit(here ? $"{name}（腳下）" : name, o, room), Color.White, room);
            UiText.Print(this, weightX, y, weight, Palette.Of(DfColor.LightGray));
        }
    }

    private void DrawLog(GameState game)
    {
        Header(logHeader, "訊息紀錄");
        var room = Height - logHeader - 1;
        var lines = Enumerable.Range(0, game.Log.Count).TakeLast(room)
            .SelectMany(i => UiText.WrapLog(game.Log[i], game.ColorsOf(i), Width - 3)).TakeLast(room).ToList();
        for (var i = 0; i < lines.Count; i++) UiText.PrintColored(this, 1, logHeader + 1 + i, lines[i].Text, lines[i].Colors);
    }

    // 點附近物品的一列：開那樣東西的動作選單
    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        var row = state.CellPosition.Y - header - 1;
        if (state.IsOnScreenObject && state.Mouse.LeftClicked && row >= 0 && row < things.Count) onThing(things[row]);
        return base.ProcessMouse(state);
    }

    // 附近物品列什麼（疊加資訊也標出這些）：生物、樓梯、箱子、屍體、可以撿的東西這類會想走過去的；地面、樹、岩石不列
    public static bool Notable(GameObject o) =>
        o.IsCreature || o.HasTag("Stairs") || o.HasTag("Place") || o.HasTag("Corpse") || o.GetPart<Physics>()?.Takeable == true;

    // 八方位箭頭：畫面往上是北
    private static string Arrow(int dx, int dy)
    {
        var angle = Math.Atan2(-dy, dx) * 180 / Math.PI;
        return Arrows[(int)Math.Round((angle + 360) % 360 / 45) % 8];
    }
}

// 小地圖：這一層去過的地方，一格一小塊顏色，照那一格是什麼上色（MiniMapCell）；世界地圖照原本的地形顏色
internal sealed class MiniMap : Console
{
    public MiniMap(IFont mapFont, int dot) : base(Zone.Width, Zone.Height)
    {
        Font = mapFont;
        FontSize = new Point(dot, dot);
        UseMouse = false;
    }

    public void Draw(GameState game)
    {
        this.Clear();
        if (!game.OnWorldMap)
        {
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    if (MiniMapCell.Of(game, x, y) is var kind and not MiniMapKind.Unseen) this.SetGlyph(x, y, 219, ColorOf(kind));
            return;
        }
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (!game.Seen[x, y]) continue;
                var r = game.Visible[x, y] ? game.Zone.TopRender(x, y) : game.Zone.TopRender(x, y, below: 10);
                if (r == null || r.RenderString is " " or "·") continue;
                var c = Palette.OfMap(r.ShownColor);
                this.SetGlyph(x, y, 219, game.Visible[x, y] ? c : c.GetDarker().GetDarker());
            }
        this.SetGlyph(game.Player.X, game.Player.Y, 219, Color.White);
    }

    private static Color ColorOf(MiniMapKind kind) => kind switch
    {
        MiniMapKind.Self => Color.White,
        MiniMapKind.Stairs => new(190, 80, 235),
        MiniMapKind.Foe => new(255, 17, 58),
        MiniMapKind.Creature => new(19, 220, 90),
        MiniMapKind.Chest => new(160, 120, 20),
        MiniMapKind.Liquid => new(20, 60, 150),
        MiniMapKind.Wall => new(130, 130, 130),
        MiniMapKind.Door => new(245, 225, 130),
        _ => new(38, 38, 38),
    };
}
