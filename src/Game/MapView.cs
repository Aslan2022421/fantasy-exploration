using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 地圖：看得到的格子照原色，去過但現在看不到的畫成暗灰（只畫地形與東西，不畫生物），沒去過的留黑。
// Overlay（按住 Alt）：只畫生物、可以撿的東西、箱子、樓梯，各自的字用疊加資訊的顏色，其他整格黑。LookCell 是查看中的格子。
// 瞄準時箭會飛過的格子加暗黃底，目標那格跟查看一樣亮黃底。Marks 是剛才的命中結果，暫時蓋掉被打的那個角色的字，時間到再變回來。
// 右欄蓋住最右邊幾格時只畫看得到的寬度，靠近邊緣畫面才跟著移。
// 滾輪放大（照 Qud 的 GameManager.OnScroll）：人在正中間、貼到區的邊緣就停；縮到底是原本的大小。放大多少不存檔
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

    // 氣體的四個字輪到第幾個（Gas.Glyphs）
    public int GasPhase { get; set; }

    // 離畫面左右邊緣剩幾格時開始移
    private const int FollowMargin = 12;

    private readonly Layout layout;
    private readonly Action<int> onZoom;

    // 放大到第幾段（Layout.Zooms），0 是原本的大小
    private int zoom;

    // 一格現在多大；第 (x, y) 格的左上角在畫面的哪裡（移出畫面的也算得出來）
    public Point Cell => layout.Zooms[zoom];
    public Point PixelOf(int x, int y) => Position + new Point((x - Surface.ViewPosition.X) * Cell.X, (y - Surface.ViewPosition.Y) * Cell.Y);

    // 那一格現在有沒有畫在畫面上
    public bool Shows(int x, int y) => Surface.View.Contains(new Point(x, y));

    public MapView(IFont font, Layout layout, Action onHover, Action<int, int, bool, bool> onLeft, Action<int, int, bool, bool> onRight, Action<int> onZoom) : base(layout.ViewCols, Zone.Height, Zone.Width, Zone.Height)
    {
        Font = font;
        this.layout = layout;
        this.onZoom = onZoom;
        FontSize = Cell;
        this.onHover = onHover;
        this.onLeft = onLeft;
        this.onRight = onRight;
    }

    // 放大（by 是正的）或縮小一段；回傳有沒有變
    public bool ZoomBy(int by)
    {
        var next = Math.Clamp(zoom + by, 0, layout.Zooms.Count - 1);
        if (next == zoom) return false;
        zoom = next;
        // 放大後地圖用滿上下的空白；放不滿整格的零頭留在兩邊
        int w = layout.MapW, h = layout.BottomY - layout.PanelY;
        int cols = Math.Min(Zone.Width, w / Cell.X), rows = Math.Min(Zone.Height, h / Cell.Y);
        Font = GameHost.Instance.Fonts[Layout.FontOf(Cell)];
        FontSize = Cell;
        Surface.View = new Rectangle(0, 0, cols, rows);
        Position = zoom == 0 ? new Point(layout.MapX, layout.MapY) : new Point(layout.MapX + (w - cols * Cell.X) / 2, layout.PanelY + (h - rows * Cell.Y) / 2);
        return true;
    }

    // 跟著瞄準、查看、打斷自動動作的那一格，都沒有就跟著冒險者
    private void Follow(GameState game)
    {
        var view = Surface.View;
        var special = AimCell ?? LookCell ?? AlertCell;
        var (x, y) = special ?? (game.Player.X, game.Player.Y);
        int left, top = 0;
        if (zoom == 0) left = x - (view.Width - 1 - FollowMargin);
        // 放大時跟著冒險者就擺正中間；看別格時離邊緣太近才移，選單與滑鼠指的格子才不會跳掉
        else if (special == null) (left, top) = (x - view.Width / 2, y - view.Height / 2);
        else (left, top) = (Near(x, view.X, view.Width), Near(y, view.Y, view.Height));
        var at = new Point(Math.Clamp(left, 0, Zone.Width - view.Width), Math.Clamp(top, 0, Zone.Height - view.Height));
        if (at != view.Position) Surface.ViewPosition = at;

        static int Near(int at, int start, int size)
        {
            var margin = Math.Min(3, (size - 1) / 2);
            return Math.Clamp(start, at - (size - 1 - margin), at - margin);
        }
    }

    public void Draw(GameState game)
    {
        this.Clear();
        Follow(game);
        // 底色（R9）：地表照時刻、地下照深度；世界地圖與按住 Alt 時照舊全黑
        var sky = game.Options.MapBackground && !game.Zone.IsWorldMap
            ? MapBackground.At(game.Now.TurnOfDay, game.Zone.Depth) : (R: 0, G: 0, B: 0);
        var bg = new Color(sky.R, sky.G, sky.B);
        if (Overlay) bg = Color.Black;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                this.SetBackground(x, y, bg);
        if (Overlay)
        {
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    this.SetGlyph(x, y, 32, Color.Black, Color.Black);
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                {
                    if (!game.Seen[x, y] || OverlayPick(game, x, y, game.Visible[x, y]) is not { } pick) continue;
                    this.SetGlyph(x, y, Cp437.Of(pick.Object.GetPart<Render>()!), Palette.OfMap(pick.Color), Color.Black);
                }
        }
        else
        {
            // 混亂（R11）：每一格畫成同一區別格的地形、水、植物；冒險者自己與 ? 輪流出現
            var confused = !game.OnWorldMap && game.Confused;
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                {
                    if (!game.Seen[x, y]) continue;
                    var visible = game.Visible[x, y];
                    var real = Top(game, x, y, visible);
                    var o = confused && real != game.Player ? TerrainOf(game, x, y) ?? real : real;
                    if (o?.GetPart<Render>() is not { } r) continue;
                    var (glyph, color) = visible ? WithEffects(o, r) : (r.RenderString, r.ShownColor);
                    if (o == game.Player && confused && EffectPhase % 2 == 0) glyph = "?";
                    this.SetGlyph(x, y, Cp437.Of(glyph), visible ? Palette.OfMap(color) : Palette.Remembered, bg);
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
            this.SetGlyph(m.X, m.Y, glyph, Palette.OfMap(color), bg);
        }
    }

    // 身上有效果的東西照輪到的那一段換成效果的記號（照 Qud 各效果的 Render）
    private (string Glyph, DfColor Color) WithEffects(GameObject o, Render r)
    {
        var (glyph, color) = (r.RenderString, r.ShownColor);
        if (o.GetPart<Gas>() is { } gas) glyph = Gas.Glyphs[(GasPhase + gas.GlyphOffset()) % Gas.Glyphs.Length];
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

    // 混亂時那一格要畫的地形：同一區別格（Zone.ScrambledCell）最上層的地形、水或植物（生物與圖層 4 以上的東西不算）
    private static GameObject? TerrainOf(GameState game, int x, int y)
    {
        var (sx, sy) = game.Zone.ScrambledCell(x, y);
        GameObject? best = null;
        foreach (var o in game.Zone.ObjectsAt(sx, sy))
            if (!o.IsCreature && o.GetPart<Render>() is { } r && r.RenderLayer <= 3 && (best == null || r.RenderLayer >= best.GetPart<Render>()!.RenderLayer)) best = o;
        return best;
    }

    private static GameObject? Top(GameState game, int x, int y, bool visible)
    {
        GameObject? best = null;
        foreach (var o in game.Zone.ObjectsAt(x, y))
            if (o.GetPart<Render>() is { } r && (visible || r.Remembered) && (best == null || r.RenderLayer >= best.GetPart<Render>()!.RenderLayer))
                best = o;
        return best;
    }

    // 疊加資訊時那一格畫什麼：只畫生物（自己亮藍、敵對紅、友好綠、中立黃）、
    // 箱子黃、可以撿的東西白（R10）、樓梯洋紅；其他的東西（地形、樹、牆、門、屍體等）都不畫
    private static (GameObject Object, DfColor Color)? OverlayPick(GameState game, int x, int y, bool visible)
    {
        GameObject? best = null;
        DfColor color = default;
        foreach (var o in game.Zone.ObjectsAt(x, y))
        {
            if (o.GetPart<Render>() is not { } r || (!visible && !r.Remembered)) continue;
            if (best != null && r.RenderLayer < best.GetPart<Render>()!.RenderLayer) continue;
            DfColor? c = o == game.Player ? DfColor.LightBlue
                : o.IsCreature ? game.IsHostile(o) ? DfColor.Red : game.IsFriendly(o) ? DfColor.Green : DfColor.Yellow
                : o.HasTag("Stairs") ? DfColor.LightMagenta
                : o.HasPart<Container>() ? DfColor.Yellow
                : o.GetPart<Physics>()?.Takeable == true ? DfColor.White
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
        // 滾輪往前放大、往後縮小（往前時 ScrollWheelValueChange 是負的）
        if (next != null && state.Mouse.ScrollWheelValueChange != 0) onZoom(-Math.Sign(state.Mouse.ScrollWheelValueChange));
        if (next is { } c && state.Mouse.LeftClicked) onLeft(c.x, c.y, ctrl, shift);
        if (next is { } d && state.Mouse.RightClicked) onRight(d.x, d.y, ctrl, shift);
        return base.ProcessMouse(state);
    }
}
