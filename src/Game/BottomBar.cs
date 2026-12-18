using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 最下面一行：生效中的效果｜目標（瞄準時是瞄著的生物）｜右邊是滑鼠指的那一格，沒指著地圖時寫腳下能做的事（例如站在樓梯上）
internal sealed class BottomBar : Console
{
    private static readonly Color Sep = new(90, 90, 90);

    public BottomBar(IFont font, Layout l) : base(l.MapTextCols, 1)
    {
        Font = font;
        FontSize = l.TextCell;
    }

    public void Draw(GameState game, string hover, GameObject? aimed = null)
    {
        this.Clear();
        var third = Width / 3;
        var x = UiText.Print(this, 1, 0, "生效中的效果：", Palette.Of(DfColor.LightGray)) + 1;
        UiText.Print(this, x, 0, "無", Palette.Of(DfColor.DarkGray));
        UiText.VLine(this, third, 0, Sep);
        x = third + 2 + UiText.Print(this, third + 2, 0, "目標：", Palette.Of(DfColor.LightGray));
        if ((aimed ?? game.Target) is { } t)
        {
            var (cur, max) = Cp437.Hp(t);
            UiText.Print(this, x, 0, $"{t.Name}（生命 {cur}/{max}）", Palette.Of(DfColor.LightRed), third - 8);
        }
        else UiText.Print(this, x, 0, "[無]", Palette.Of(DfColor.DarkGray));
        UiText.VLine(this, third * 2, 0, Sep);

        var here = new List<string>();
        if (game.StairsHere is { } s) here.Add(s.HasPart<StairsDown>() ? "[>]下樓" : "[<]上樓");
        if (game.TakeableHere.Count > 0) here.Add("[G]撿起");
        if (game.UsableNearby is { Count: > 0 } near) here.Add(near.Count == 1 ? $"[空白鍵]{PlaceMenus.Verb(near[0])}：{near[0].Name}" : "[空白鍵]使用");
        var right = hover != "" ? hover : string.Join(" ", here);
        UiText.Print(this, third * 2 + 2, 0, right, Palette.Of(DfColor.Yellow), Width - third * 2 - 3);
    }
}
