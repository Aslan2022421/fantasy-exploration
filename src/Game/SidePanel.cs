using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 右欄（照 Qud）：小地圖、附近物品（圖示＋方位箭頭＋名稱；腳下的在前，再來生物、其他東西，各自近的在前）、
// 訊息紀錄（新的在下面，放不下時舊的往上捲掉，全部的在日誌頁）
internal sealed class SidePanel : Console
{
    private static readonly Color HeaderBg = new(30, 40, 40);
    private static readonly string[] Arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };

    private readonly MiniMap mini;
    private readonly Console glyphs;
    private const int NearbyMax = 8;
    private readonly int header, logHeader;

    public SidePanel(IFont uiFont, IFont mapFont, Layout l) : base(l.PanelCols, l.PanelRows)
    {
        Font = uiFont;
        FontSize = l.TextCell;
        // 小地圖一格幾點：盡量佔滿右欄的寬，高度最多佔右欄的三分之一
        var dot = Math.Max(1, Math.Min(l.PanelW / Zone.Width, l.PanelRows * l.Row / 3 / Zone.Height));
        mini = new MiniMap(mapFont, dot);
        mini.UsePixelPositioning = true;
        mini.Position = new Point((l.PanelW - mini.WidthPixels) / 2, l.Row / 2);
        Children.Add(mini);
        header = (mini.HeightPixels + l.Row - 1) / l.Row + 1;
        logHeader = header + 1 + NearbyMax;
        // 附近物品的圖示用地圖字型，一個圖示佔兩個半格寬、一行高
        glyphs = new Console(1, NearbyMax) { Font = mapFont, FontSize = new Point(l.TextCell.X * 2, l.Row) };
        glyphs.UsePixelPositioning = true;
        glyphs.Position = new Point(l.TextCell.X, (header + 1) * l.Row);
        Children.Add(glyphs);
    }

    public void Draw(GameState game)
    {
        this.Clear();
        glyphs.Clear();
        mini.Draw(game);

        UiText.FillRow(this, header, 0, Width, HeaderBg);
        UiText.Print(this, 1, header, "附近物品", Palette.Of(DfColor.LightGray));
        var p = game.Player;
        var things = game.Zone.AllObjects()
            .Where(o => o != p && game.Visible[o.X, o.Y] && Notable(o))
            .OrderBy(o => o.X == p.X && o.Y == p.Y ? 0 : o.IsCreature ? 1 : 2)
            .ThenBy(o => Math.Max(Math.Abs(o.X - p.X), Math.Abs(o.Y - p.Y)))
            .Take(NearbyMax).ToList();
        for (var i = 0; i < things.Count; i++)
        {
            var o = things[i];
            var r = o.GetPart<Render>()!;
            glyphs.SetGlyph(0, i, Cp437.Of(r), Palette.Of(r.Color));
            var y = header + 1 + i;
            var here = o.X == p.X && o.Y == p.Y;
            UiText.Print(this, 4, y, here ? "　" : Arrow(o.X - p.X, o.Y - p.Y), Palette.Of(DfColor.LightGray));
            UiText.Print(this, 7, y, here ? $"{o.Name}（腳下）" : o.Name, Color.White, Width - 8);
        }

        UiText.FillRow(this, logHeader, 0, Width, HeaderBg);
        UiText.Print(this, 1, logHeader, "訊息紀錄", Palette.Of(DfColor.LightGray));
        var room = Height - logHeader - 1;
        var lines = Enumerable.Range(0, game.Log.Count).TakeLast(room)
            .SelectMany(i => UiText.Wrap(":: " + game.Log[i], Width - 3, 3).Select(l => (Text: l, Tone: game.ToneOf(i)))).TakeLast(room).ToList();
        for (var i = 0; i < lines.Count; i++) UiText.Print(this, 1, logHeader + 1 + i, lines[i].Text, Palette.Of(lines[i].Tone));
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

// 小地圖：這一層去過的地方，一格畫成一小塊顏色（看得到的照原色，記得的暗色），冒險者白色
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
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (!game.Seen[x, y]) continue;
                // 看不到的格子只畫記得的地形與東西，不畫生物
                var r = game.Visible[x, y] ? game.Zone.TopRender(x, y) : game.Zone.TopRender(x, y, below: 10);
                if (r == null || r.RenderString == " " || (game.OnWorldMap && r.RenderString == "·")) continue;
                var c = Palette.Of(r.Color);
                this.SetGlyph(x, y, 219, game.Visible[x, y] ? c : c.GetDarker().GetDarker());
            }
        this.SetGlyph(game.Player.X, game.Player.Y, 219, Color.White);
    }
}
