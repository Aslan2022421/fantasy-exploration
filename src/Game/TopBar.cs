using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 上方三行：第一行名字｜護甲、閃避｜負重｜錢幣｜飽食、水分，最右邊是日期、時刻與地點；下面是生命長條、等級長條，跟地圖一樣寬，上下疊（照 Qud 的 PlayerStatusBar）
internal sealed class TopBar : Console
{
    private static readonly Color Sep = new(90, 90, 90);
    // 長條與字的顏色照 Qud 場景檔的 HP Bar、XP Bar
    private static readonly Color HpFill = new(26, 100, 38);
    private static readonly Color XpFill = new(54, 90, 97);
    private static readonly Color BarEmpty = new(23, 42, 42);
    private static readonly Color BarText = new(176, 199, 194);
    private readonly int barCols;
    private readonly Console clock;

    // 日夜圖：十小格，前七格白天、後三格晚上，太陽（月亮）走到第幾格
    private static readonly Color DaySky = new(35, 70, 100), NightSky = new(22, 22, 45);

    public TopBar(IFont font, IFont mapFont, Layout l) : base(l.ScreenCols, Layout.TopRows)
    {
        Font = font;
        FontSize = l.TextCell;
        barCols = l.MapTextCols;
        UseMouse = false;
        clock = new Console(ClockPhases, 1) { Font = mapFont, FontSize = new Point(l.TextCell.X, l.TextCell.Y), UseMouse = false };
        clock.UsePixelPositioning = true;
        Children.Add(clock);
    }

    private const int ClockPhases = 10, DayPhases = 7;

    public void Draw(GameState game)
    {
        this.Clear();
        var me = game.Player;
        var x = 1 + UiText.Print(this, 1, 0, "冒險者", Color.White);
        x = Split(x);
        x = Value(x, "護甲", me.ArmorValue.ToString(), Color.White) + 2;
        x = Value(x, "閃避", me.DodgeValue.ToString(), Color.White);
        x = Split(x);
        x = Value(x, "負重", $"{me.CarriedWeight}/{me.MaxCarriedWeight}", me.IsOverburdened ? Palette.Of(DfColor.LightRed) : Color.White);
        x = Split(x);
        x = Value(x, "錢幣", game.Coins.ToString(), Color.White);
        if (me.GetPart<Stomach>() is { } stomach)
        {
            x = Split(x);
            x += UiText.Print(this, x, 0, Stomach.NameOf(stomach.FoodStage), Palette.Of(stomach.FoodStage switch
                { FoodStage.Famished => DfColor.LightRed, FoodStage.Hungry => DfColor.Yellow, _ => DfColor.Green })) + 2;
            x += UiText.Print(this, x, 0, Stomach.NameOf(stomach.WaterStage), Palette.Of(stomach.WaterStage switch
                { WaterStage.Dehydrated => DfColor.LightRed, WaterStage.Parched => DfColor.Red, WaterStage.Thirsty => DfColor.White, WaterStage.Quenched => DfColor.Green, _ => DfColor.LightGreen }));
        }
        // 體溫：350 以上淺紅並加「著火」，其他的灰白
        x = Split(x);
        var temperature = Thermal.Of(me);
        var burning = temperature >= Thermal.BurningAt;
        x += UiText.Print(this, x, 0, $"體溫 {temperature}{(burning ? " 著火" : "")}", Palette.Of(burning ? DfColor.LightRed : DfColor.LightGray));
        // 平常走路不寫，換了步態才寫
        if (game.Gait != Gait.Walk)
        {
            x = Split(x);
            Value(x, "步態", game.Gait.Name, Color.White);
        }
        var loc = $"{game.Now.DateText} {game.Now.TimeText}　{game.Zone.Location}";
        UiText.Print(this, Width - UiText.Width(loc) - 2, 0, loc, Palette.Of(DfColor.LightGray));
        clock.Position = new Point((Width - UiText.Width(loc) - 4 - ClockPhases) * FontSize.X, 0);
        for (var i = 0; i < ClockPhases; i++)
        {
            var day = i < DayPhases;
            // CP437 的 15 是太陽 ☼，9 是圓圈 ○
            clock.SetGlyph(i, 0, i != game.Now.ClockPhase ? 0 : day ? 15 : 9, day ? Color.Yellow : Color.White, day ? DaySky : NightSky);
        }

        var (cur, max) = Cp437.Hp(me);
        Bar(1, cur, max, HpFill);
        x = 1 + UiText.Print(this, 1, 1, "生命 ", Color.White);
        x += UiText.Print(this, x, 1, cur.ToString(), HealthColor(cur, max));
        UiText.Print(this, x, 1, $" / {max}", Color.White);

        int from = GameState.XpForLevel(game.Level), next = GameState.XpForLevel(game.Level + 1);
        Bar(2, game.Xp - from, next - from, XpFill);
        x = 1 + UiText.Print(this, 1, 2, $"等級 {game.Level}　經驗 {game.Xp} / {next}", BarText);
        if (game.AttributePoints > 0) UiText.Print(this, x, 2, $"　屬性點 {game.AttributePoints}", Color.White);
    }

    // 剩下的生命數字變色，界線與顏色照 Qud 的 Strings.HealthStatusColor
    public static Color HealthColor(int cur, int max) => (max > 0 ? cur * 100 / max : 100) switch
    {
        >= 100 => Color.White,
        >= 66 => new Color(0, 196, 32),
        >= 33 => new Color(207, 192, 65),
        >= 15 => new Color(215, 66, 0),
        _ => new Color(166, 74, 46),
    };

    private int Split(int x)
    {
        UiText.VLine(this, x + 1, 0, Sep);
        return x + 3;
    }

    private int Value(int x, string label, string value, Color color)
    {
        x += UiText.Print(this, x, 0, label + " ", Palette.Of(DfColor.LightCyan));
        return x + UiText.Print(this, x, 0, value, color);
    }

    private void Bar(int y, int value, int max, Color fill)
    {
        var filled = (int)Math.Round((double)barCols * Math.Clamp(value, 0, max) / Math.Max(1, max));
        UiText.FillRow(this, y, 0, filled, fill);
        UiText.FillRow(this, y, filled, barCols, BarEmpty);
    }
}

// 長條右邊的一排按鈕（位置照 Qud 的 PlayerStatusBar），一行高；寬度照字數分
internal sealed class ButtonBar : Console
{
    private static readonly Color Face = new(30, 40, 40);
    private static readonly Color Hot = new(60, 80, 80);
    private readonly (string Name, Action Press)[] buttons;
    private readonly (int x, int w)[] slots;
    private int hot = -1;

    public ButtonBar(IFont font, Layout l, params (string Name, Action Press)[] buttons) : base(l.PanelCols, 1)
    {
        this.buttons = buttons;
        Font = font;
        FontSize = l.TextCell;
        // 字的寬度加上平均分到的空白，按鈕之間空一格；剛好放不下時就不空
        int cols = l.PanelW / l.TextCell.X, words = buttons.Sum(b => UiText.Width(b.Name)), spare = Math.Max(0, cols - words - (buttons.Length - 1));
        var gap = cols - words >= buttons.Length - 1 ? 1 : 0;
        slots = new (int, int)[buttons.Length];
        for (int i = 0, x = 0; i < buttons.Length; i++)
        {
            var w = UiText.Width(buttons[i].Name) + spare / buttons.Length + (i < spare % buttons.Length ? 1 : 0);
            slots[i] = (x, w);
            x += w + gap;
        }
        Draw();
    }

    private void Draw()
    {
        this.Clear();
        for (var i = 0; i < buttons.Length; i++)
        {
            var (x, w) = slots[i];
            UiText.FillRow(this, 0, x, x + w, i == hot ? Hot : Face);
            UiText.Print(this, x + (w - UiText.Width(buttons[i].Name)) / 2, 0, buttons[i].Name, Color.White);
        }
    }

    public override bool ProcessMouse(SadConsole.Input.MouseScreenObjectState state)
    {
        var x = state.CellPosition.X;
        var next = state.IsOnScreenObject ? Array.FindIndex(slots, s => x >= s.x && x < s.x + s.w) : -1;
        if (next != hot) { hot = next; Draw(); }
        if (next >= 0 && state.Mouse.LeftClicked) buttons[next].Press();
        return base.ProcessMouse(state);
    }
}

// 地圖邊緣的箭頭：點了走到那一側。滑鼠靠過去才畫出來，免得看起來像地圖上的東西
internal sealed class EdgeArrow : Console
{
    public const int Cols = 4;
    private readonly string glyph;
    private readonly Action press;
    private bool hot;

    public EdgeArrow(IFont font, Point cell, string glyph, Action press) : base(Cols, 1)
    {
        (this.glyph, this.press) = (glyph, press);
        Font = font;
        FontSize = cell;
        Draw();
    }

    private void Draw()
    {
        this.Clear();
        if (!hot) return;
        UiText.FillRow(this, 0, 0, Cols, new Color(60, 80, 80));
        UiText.Print(this, 1, 0, glyph, Color.White);
    }

    public override bool ProcessMouse(SadConsole.Input.MouseScreenObjectState state)
    {
        if (state.IsOnScreenObject != hot) { hot = state.IsOnScreenObject; Draw(); }
        if (!hot) return base.ProcessMouse(state);
        if (state.Mouse.LeftClicked) press();
        return true;
    }
}
