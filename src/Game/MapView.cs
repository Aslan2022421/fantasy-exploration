using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 地圖：看得到的格子照原色，去過但現在看不到的畫成暗灰（只畫地形，不畫生物），沒去過的留黑
internal sealed class MapView : Console
{
    private readonly Action onHover;
    private (int x, int y)? hover;

    public MapView(IFont font, Point fontSize, Action onHover) : base(Zone.Width, Zone.Height)
    {
        Font = font;
        FontSize = fontSize;
        this.onHover = onHover;
    }

    public void Draw(GameState game)
    {
        this.Clear();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (game.Visible[x, y])
                {
                    var r = game.Zone.TopRender(x, y);
                    if (r != null) this.SetGlyph(x, y, Cp437.Of(r), Palette.Of(r.Color), Color.Black);
                }
                else if (game.Seen[x, y])
                {
                    // 記得的只有地形與東西（生物可能已經走了）
                    var r = game.Zone.ObjectsAt(x, y).Select(o => o.GetPart<Render>())
                        .Where(p => p != null && p.RenderLayer < 10).MaxBy(p => p!.RenderLayer);
                    if (r != null) this.SetGlyph(x, y, Cp437.Of(r), Palette.Remembered, Color.Black);
                }
            }
    }

    // 滑鼠停的那一格有什麼（只寫看得到的）
    public string HoverText(GameState game)
    {
        if (hover is not { } h || !game.Visible[h.x, h.y]) return "";
        var names = game.Zone.ObjectsAt(h.x, h.y).OrderByDescending(o => o.GetPart<Render>()?.RenderLayer ?? 0)
            .Select(o => o.IsCreature ? $"{o.Name}（生命 {Cp437.Hp(o).Current}）" : o.Name);
        return string.Join("、", names);
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        (int, int)? next = state.IsOnScreenObject ? (state.CellPosition.X, state.CellPosition.Y) : null;
        if (next != hover) { hover = next; onHover(); }
        return base.ProcessMouse(state);
    }
}
