using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 地圖：看得到的格子照原色，去過但現在看不到的畫成暗灰（只畫地形與東西，不畫生物），沒去過的留黑。
// Overlay（按住 Alt）：只畫生物、可以撿的東西、箱子、樓梯，各自的字用疊加資訊的顏色，其他整格黑。LookCell 是查看中的格子。
// 瞄準時箭會飛過的格子加暗黃底，目標那格跟查看一樣亮黃底。Marks 是剛才的命中結果，畫在被打的那一格上方
internal sealed class MapView : Console
{
    private static readonly Color NotableBg = new(0, 60, 80);
    private static readonly Color CursorBg = new(140, 110, 0);
    private static readonly Color AimBg = new(70, 55, 0);
    private readonly Action onHover;
    private readonly Action<int, int, bool, bool> onLeft, onRight;
    private (int x, int y)? hover;

    public bool Overlay { get; set; }
    public (int x, int y)? LookCell { get; set; }
    public (int x, int y)? AimCell { get; set; }
    public List<(int x, int y)> AimLine { get; set; } = new();
    public List<HitMark> Marks { get; set; } = new();

    public MapView(IFont font, Point fontSize, Action onHover, Action<int, int, bool, bool> onLeft, Action<int, int, bool, bool> onRight) : base(Zone.Width, Zone.Height)
    {
        Font = font;
        FontSize = fontSize;
        this.onHover = onHover;
        this.onLeft = onLeft;
        this.onRight = onRight;
    }

    public void Draw(GameState game)
    {
        this.Clear();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (!game.Seen[x, y]) continue;
                var visible = game.Visible[x, y];
                var o = Top(game, x, y, visible);
                if (o?.GetPart<Render>() is not { } r) continue;
                var (fg, bg) = !visible ? (Palette.Remembered, Color.Black) : Overlay ? OverlayColors(game, o) : (Palette.Of(r.Color), Color.Black);
                this.SetGlyph(x, y, Cp437.Of(r), fg, bg);
            }
        foreach (var (x, y) in AimLine) this.SetBackground(x, y, AimBg);
        if (AimCell is { } a) this.SetBackground(a.x, a.y, CursorBg);
        if (LookCell is { } c) this.SetBackground(c.x, c.y, CursorBg);
        foreach (var m in Marks)
        {
            var (glyph, color) = m.Kind switch
            {
                HitKind.Miss => (9, DfColor.LightGray),
                HitKind.NoPenetration => (7, DfColor.White),
                _ => (3, DfColor.LightRed),
            };
            this.SetGlyph(m.X, m.Y > 0 ? m.Y - 1 : m.Y + 1, glyph, Palette.Of(color), Color.Black);
        }
    }

    private static GameObject? Top(GameState game, int x, int y, bool visible)
    {
        GameObject? best = null;
        foreach (var o in game.Zone.ObjectsAt(x, y))
            if (o.GetPart<Render>() is { } r && (visible || r.RenderLayer < 10) && (best == null || r.RenderLayer >= best.GetPart<Render>()!.RenderLayer))
                best = o;
        return best;
    }

    private static (Color, Color) OverlayColors(GameState game, GameObject o)
    {
        if (o == game.Player) return (Color.White, Color.Black);
        if (o.IsCreature)
            return (Palette.Of(o.GetPart<Brain>() switch { { Hostile: true } => DfColor.Red, { Friendly: true } => DfColor.LightGreen, _ => DfColor.Yellow }), Color.Black);
        return SidePanel.Notable(o) ? (Palette.Of(o.GetPart<Render>()!.Color), NotableBg) : (Palette.Remembered, Color.Black);
    }

    // 滑鼠停的那一格有什麼（只寫看得到的）
    public string HoverText(GameState game)
    {
        if (hover is not { } h || !game.Visible[h.x, h.y]) return "";
        var names = game.Zone.ObjectsAt(h.x, h.y).OrderByDescending(o => o.GetPart<Render>()?.RenderLayer ?? 0)
            .Select(o => o.IsCreature ? $"{o.Name}（{o.WoundLevel}）" : o.Name);
        return string.Join("、", names);
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        (int x, int y)? next = state.IsOnScreenObject ? (state.CellPosition.X, state.CellPosition.Y) : null;
        if (next != hover) { hover = next; onHover(); }
        var keys = GameHost.Instance.Keyboard;
        var ctrl = keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);
        var shift = keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);
        if (next is { } c && state.Mouse.LeftClicked) onLeft(c.x, c.y, ctrl, shift);
        if (next is { } d && state.Mouse.RightClicked) onRight(d.x, d.y, ctrl, shift);
        return base.ProcessMouse(state);
    }
}
