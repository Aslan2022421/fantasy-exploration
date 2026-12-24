using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 地圖：看得到的格子照原色，去過但現在看不到的畫成暗灰（只畫地形與東西，不畫生物），沒去過的留黑。
// Overlay（按住 Alt）：只畫生物、可以撿的東西、箱子、樓梯，各自的字用疊加資訊的顏色，其他整格黑。LookCell 是查看中的格子。
// 瞄準時箭會飛過的格子加暗黃底，目標那格跟查看一樣亮黃底。Marks 是剛才的命中結果，暫時蓋掉被打的那個角色的字，時間到再變回來。
// 右欄蓋住最右邊幾格時只畫看得到的寬度，靠近邊緣畫面才跟著移
internal sealed class MapView : Console
{
    private static readonly Color CursorBg = new(140, 110, 0);
    private static readonly Color AimBg = new(70, 55, 0);
    private static readonly Color StairsBg = new(110, 30, 130);
    private readonly Action onHover;
    private readonly Action<int, int, bool, bool> onLeft, onRight;
    private (int x, int y)? hover;

    public bool Overlay { get; set; }
    public (int x, int y)? LookCell { get; set; }
    // 打斷自動動作的敵人那一格：紅框閃爍（AlertOn 是亮著的那一下）
    public (int x, int y)? AlertCell { get; set; }
    public bool AlertOn { get; set; }
    public (int x, int y)? AimCell { get; set; }
    public List<(int x, int y)> AimLine { get; set; } = new();
    public List<HitMark> Marks { get; set; } = new();

    // 效果記號輪到第幾段：一輪 60 格畫面（1 秒）分六段，第 n 個效果的記號只在第 n＋1 段出現
    public const int EffectPhases = 6;
    public int EffectPhase { get; set; }

    // 離畫面左右邊緣剩幾格時開始移
    private const int FollowMargin = 12;

    // 畫面最左邊是地圖的第幾格
    public int OffsetX => Surface.ViewPosition.X;

    public MapView(IFont font, Point fontSize, int viewCols, Action onHover, Action<int, int, bool, bool> onLeft, Action<int, int, bool, bool> onRight) : base(viewCols, Zone.Height, Zone.Width, Zone.Height)
    {
        Font = font;
        FontSize = fontSize;
        this.onHover = onHover;
        this.onLeft = onLeft;
        this.onRight = onRight;
    }

    // 跟著瞄準、查看、打斷自動動作的那一格，都沒有就跟著冒險者
    private void Follow(GameState game)
    {
        var x = (AimCell ?? LookCell ?? AlertCell)?.x ?? game.Player.X;
        var left = Math.Clamp(x - (Surface.ViewWidth - 1 - FollowMargin), 0, Zone.Width - Surface.ViewWidth);
        if (left != OffsetX) Surface.ViewPosition = new Point(left, 0);
    }

    public void Draw(GameState game)
    {
        this.Clear();
        Follow(game);
        if (Overlay)
        {
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    this.SetGlyph(x, y, 32, Color.Black, Color.Black);
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                {
                    if (!game.Seen[x, y] || OverlayPick(game, x, y, game.Visible[x, y]) is not { } pick) continue;
                    this.SetGlyph(x, y, Cp437.Of(pick.Object.GetPart<Render>()!), Palette.Of(pick.Color), Color.Black);
                }
        }
        else
        {
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                {
                    if (!game.Seen[x, y]) continue;
                    var visible = game.Visible[x, y];
                    var o = Top(game, x, y, visible);
                    if (o?.GetPart<Render>() is not { } r) continue;
                    var (glyph, color) = visible ? WithEffects(o, r) : (r.RenderString, r.ShownColor);
                    this.SetGlyph(x, y, Cp437.Of(glyph), visible ? Palette.Of(color) : Palette.Remembered, Color.Black);
                    // 冒險者的字照剩下的生命變色（Qud 的 HPColor）；有效果記號時照記號
                    if (o == game.Player && game.Options.HpColor && color == r.Color && glyph == r.RenderString)
                    {
                        var (hp, max) = Cp437.Hp(o);
                        this.SetForeground(x, y, TopBar.HealthColor(hp, max));
                    }
                    // 樓梯一直標亮：記得的也用原色加底色
                    if (game.Options.HighlightStairs && game.Zone.ObjectsAt(x, y).Any(t => t.HasTag("Stairs")))
                    {
                        if (o.HasTag("Stairs")) this.SetForeground(x, y, Color.White);
                        this.SetBackground(x, y, StairsBg);
                    }
                }
        }
        // 中斷的那一格閃紅框：亮的那一下整格紅底白字
        if (AlertCell is { } alertCell && AlertOn)
        {
            this.SetBackground(alertCell.x, alertCell.y, new Color(150, 0, 0));
            this.SetForeground(alertCell.x, alertCell.y, Color.White);
        }
        foreach (var (x, y) in AimLine) this.SetBackground(x, y, AimBg);
        if (AimCell is { } a) this.SetBackground(a.x, a.y, CursorBg);
        if (LookCell is { } c) this.SetBackground(c.x, c.y, CursorBg);
        foreach (var m in Marks)
        {
            if (!game.Visible[m.X, m.Y]) continue;
            var glyph = m.Kind == HitKind.Miss ? 9 : m.Kind == HitKind.NoPenetration ? 7 : 3;
            var color = m.Kind switch
            {
                HitKind.Miss => DfColor.DarkGray,
                HitKind.NoPenetration => m.Blocked ? DfColor.Green : DfColor.DarkGray,
                _ => m.Penetrations switch
                {
                    <= 1 => DfColor.Brown,
                    2 => DfColor.Yellow,
                    3 => DfColor.Red,
                    4 => DfColor.LightRed,
                    _ => DfColor.LightMagenta,
                },
            };
            this.SetGlyph(m.X, m.Y, glyph, Palette.Of(color), Color.Black);
        }
    }

    // 身上有效果的東西照輪到的那一段換成效果的記號（照 Qud 各效果的 Render）
    private (string Glyph, DfColor Color) WithEffects(GameObject o, Render r)
    {
        var (glyph, color) = (r.RenderString, r.ShownColor);
        var n = 0;
        foreach (var e in o.Effects)
        {
            if (e.Mark is not { } mark) continue;
            if (!mark.Always && ++n != EffectPhase) continue;
            (glyph, color) = (mark.Glyph ?? glyph, mark.Color);
        }
        return (glyph, color);
    }

    // 看得到的東西裡有沒有會閃的記號（有才需要一直重畫）
    public static bool HasEffectMarks(GameState game) =>
        game.Zone.AllObjects().Any(o => game.Visible[o.X, o.Y] && o.Effects.Any(e => e.Mark is { Always: false }));

    private static GameObject? Top(GameState game, int x, int y, bool visible)
    {
        GameObject? best = null;
        foreach (var o in game.Zone.ObjectsAt(x, y))
            if (o.GetPart<Render>() is { } r && (visible || r.RenderLayer < 10) && (best == null || r.RenderLayer >= best.GetPart<Render>()!.RenderLayer))
                best = o;
        return best;
    }

    // 疊加資訊時那一格畫什麼：只畫生物（自己亮藍、敵對紅、友好綠、中立黃）、
    // 可以撿的東西黃、箱子白、樓梯洋紅；其他的東西（地形、樹、牆、門、屍體等）都不畫
    private static (GameObject Object, DfColor Color)? OverlayPick(GameState game, int x, int y, bool visible)
    {
        GameObject? best = null;
        DfColor color = default;
        foreach (var o in game.Zone.ObjectsAt(x, y))
        {
            if (o.GetPart<Render>() is not { } r || (!visible && r.RenderLayer >= 10)) continue;
            if (best != null && r.RenderLayer < best.GetPart<Render>()!.RenderLayer) continue;
            DfColor? c = o == game.Player ? DfColor.LightBlue
                : o.IsCreature ? game.IsHostile(o) ? DfColor.Red : game.IsFriendly(o) ? DfColor.Green : DfColor.Yellow
                : o.HasTag("Stairs") ? DfColor.LightMagenta
                : o.HasPart<Container>() ? DfColor.White
                : o.GetPart<Physics>()?.Takeable == true ? DfColor.Yellow
                : null;
            if (c is not { } col) continue;
            best = o;
            color = col;
        }
        return best is null ? null : (best, color);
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
