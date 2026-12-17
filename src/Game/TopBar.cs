using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 上方兩行：第一行名字、移動速度、迅捷、護甲值、閃避值、心靈護甲、負重、位置；第二行生命長條（長條鋪底色，字寫在上面）
internal sealed class TopBar : Console
{
    private static readonly Color Sep = new(90, 90, 90);
    private static readonly Color BarEmpty = new(35, 45, 35);

    public TopBar(IFont font, Layout l) : base(l.MapTextCols, 2)
    {
        Font = font;
        FontSize = l.TextCell;
    }

    public void Draw(GameState game)
    {
        this.Clear();
        var x = UiText.Print(this, 1, 0, "冒險者", Color.White) + 1;
        UiText.VLine(this, x + 1, 0, Sep);
        x += 3;
        x += UiText.Print(this, x, 0, "移動速度：", Palette.Of(DfColor.LightCyan));
        x += UiText.Print(this, x, 0, $"{game.PlayerMoveSpeed}（{game.Gait.Name}）", Color.White) + 1;
        var me = game.Player;
        foreach (var (label, value) in new[]
                 {
                     ("迅捷：", me.Stat(Stats.Speed, 100)), ("護甲值：", me.ArmorValue),
                     ("閃避值：", me.DodgeValue), ("心靈護甲：", me.MentalArmor),
                 })
        {
            x += UiText.Print(this, x, 0, label, Palette.Of(DfColor.LightCyan));
            x += UiText.Print(this, x, 0, value.ToString(), Color.White) + 1;
        }
        x += UiText.Print(this, x, 0, "負重：", Palette.Of(DfColor.LightCyan));
        UiText.Print(this, x, 0, $"{me.CarriedWeight}/{me.MaxCarriedWeight}", me.IsOverburdened ? Palette.Of(DfColor.LightRed) : Color.White);
        var loc = game.Zone.Location;
        UiText.Print(this, Width - UiText.Width(loc) - 1, 0, loc, Palette.Of(DfColor.LightGray));

        var (cur, max) = Cp437.Hp(game.Player);
        var filled = (int)Math.Round((double)Width * cur / Math.Max(1, max));
        UiText.FillRow(this, 1, 0, filled, cur * 3 <= max ? Palette.Of(DfColor.Red) : new Color(40, 120, 40));
        UiText.FillRow(this, 1, filled, Width, BarEmpty);
        UiText.Print(this, 1, 1, $"生命：{cur} / {max}", Color.White);
    }
}
