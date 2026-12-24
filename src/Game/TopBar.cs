using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 上方三行：第一行照 Qud 分三組，中間用橫線隔開：名字、體溫、飽食、水分、負重、錢幣｜迅捷、移動速度、護甲、閃避｜日期、時刻、日夜圖、地點；下面是生命長條、等級長條，跟地圖一樣寬，上下疊（照 Qud 的 PlayerStatusBar）
internal sealed class TopBar : Console
{
    private static readonly Color Sep = new(60, 80, 80);
    private static readonly Color Label = new(119, 150, 160);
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
        // 底要實心：透明的底合成時會再乘一次透明度，字會變細
        Surface.DefaultBackground = Color.Black;
        barCols = l.MapTextCols;
        UseMouse = false;
        clock = new Console(ClockPhases, 1) { Font = mapFont, FontSize = new Point(l.TextCell.X * 2, l.TextCell.Y), UseMouse = false };
        clock.UsePixelPositioning = true;
        Children.Add(clock);
    }

    private const int ClockPhases = 10, DayPhases = 7;

    public void Draw(GameState game)
    {
        this.Clear();
        var me = game.Player;
        // 左邊一組
        var x = 1 + UiText.Print(this, 1, 0, "冒險者", Color.White) + 2;
        var temperature = Thermal.Of(me);
        var burning = temperature >= Thermal.BurningAt;
        x += UiText.Print(this, x, 0, $"體溫 {temperature}{(burning ? " 著火" : "")}", burning ? Palette.Of(DfColor.LightRed) : Label);
        if (me.GetPart<Stomach>() is { } stomach)
        {
            x = Dots(x);
            x += UiText.Print(this, x, 0, Stomach.NameOf(stomach.FoodStage), Palette.Of(stomach.FoodStage switch
                { FoodStage.Famished => DfColor.LightRed, FoodStage.Hungry => DfColor.Yellow, _ => DfColor.Green })) + 1;
            x += UiText.Print(this, x, 0, Stomach.NameOf(stomach.WaterStage), Palette.Of(stomach.WaterStage switch
                { WaterStage.Dehydrated => DfColor.LightRed, WaterStage.Parched => DfColor.Red, WaterStage.Thirsty => DfColor.White, WaterStage.Quenched => DfColor.Green, _ => DfColor.LightGreen }));
        }
        x = Dots(x);
        x = Value(x, "負重", $"{me.CarriedWeight}/{me.MaxCarriedWeight}", me.IsOverburdened ? Palette.Of(DfColor.LightRed) : Color.White) + 2;
        x = Value(x, "錢幣", game.Coins.ToString(), Color.White);

        // 右邊一組，從右往左排
        string date = $"{game.Now.DateText} {game.Now.TimeText}", place = game.Zone.Location;
        var placeX = Width - 2 - UiText.Width(place);
        UiText.Print(this, placeX, 0, place, Palette.Of(DfColor.LightGray));
        var clockX = placeX - 2 - ClockPhases * 2;
        clock.Position = new Point(clockX * FontSize.X, 0);
        var dateX = clockX - 2 - UiText.Width(date);
        UiText.Print(this, dateX, 0, date, Palette.Of(DfColor.LightGray));

        // 中間一組，放在兩邊之間；平常走路不寫步態，換了才寫
        var stats = new List<(string Name, string Value)>
        {
            ("迅捷", me.Stat(Stats.Speed, 100).ToString()), ("移動速度", game.PlayerMoveSpeed.ToString()),
            ("護甲", me.ArmorValue.ToString()), ("閃避", me.DodgeValue.ToString()),
        };
        if (game.Gait != Gait.Walk) stats.Add(("步態", game.Gait.Name));
        var wide = stats.Sum(t => UiText.Width(t.Name) + 1 + UiText.Width(t.Value)) + 4 * (stats.Count - 1);
        var statsX = x + Math.Max(2, (dateX - x - wide) / 2);
        Rule(x, statsX);
        x = statsX;
        for (var i = 0; i < stats.Count; i++)
        {
            if (i > 0) x = Dots(x);
            x = Value(x, stats[i].Name, stats[i].Value, Color.White);
        }
        Rule(x, dateX);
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

    // 同一組裡兩樣之間的點
    private int Dots(int x)
    {
        UiText.Print(this, x + 1, 0, "::", Sep);
        return x + 4;
    }

    // 兩組之間的橫線
    private void Rule(int from, int to)
    {
        for (var i = from + 2; i < to - 2; i++) UiText.HLine(this, i, 0, Sep);
    }

    private int Value(int x, string label, string value, Color color)
    {
        x += UiText.Print(this, x, 0, label + " ", Label);
        return x + UiText.Print(this, x, 0, value, color);
    }

    private void Bar(int y, int value, int max, Color fill)
    {
        var filled = (int)Math.Round((double)barCols * Math.Clamp(value, 0, max) / Math.Max(1, max));
        UiText.FillRow(this, y, 0, filled, fill);
        UiText.FillRow(this, y, filled, barCols, BarEmpty);
    }
}

// 右上一顆按鈕：名稱、現在綁的鍵、按下去做什麼；On 是開關類的現在開著沒有
internal sealed record IconButton(string Name, Func<string>? Key, Action Press, Func<bool>? On = null);

// 長條右邊的一排圖示按鈕（照 Qud 的 PlayerStatusBar），兩行高；滑鼠移上去在下面寫名稱與按鍵，開著的開關底色亮一點
internal sealed class ButtonBar : Console
{
    private static readonly Color Face = new(18, 30, 30), Lit = new(30, 66, 66), Hot = new(60, 90, 90);
    private readonly IconButton[] buttons;
    private readonly IFont uiFont;
    private readonly Layout layout;
    private Console? tip;
    private int hot = -1;

    public ButtonBar(IFont iconFont, IFont uiFont, Layout l, params IconButton[] buttons) : base(buttons.Length, 1)
    {
        this.buttons = buttons;
        this.uiFont = uiFont;
        layout = l;
        Font = iconFont;
        FontSize = new Point(Layout.ButtonW * l.K, Layout.ButtonH * l.K);
        Draw();
    }

    public void Draw()
    {
        for (var i = 0; i < buttons.Length; i++)
        {
            var on = buttons[i].On?.Invoke();
            this.SetGlyph(i, 0, i + 1, on == false ? new Color(100, 115, 115) : new Color(200, 215, 210), i == hot ? Hot : on == true ? Lit : Face);
        }
    }

    private void ShowTip()
    {
        if (tip != null) Children.Remove(tip);
        tip = null;
        if (hot < 0) return;
        var key = buttons[hot].Key?.Invoke() ?? "";
        var text = key == "" ? buttons[hot].Name : $"{buttons[hot].Name}　{key}";
        tip = new Console(UiText.Width(text) + 2, 1) { Font = uiFont, FontSize = layout.TextCell, UseMouse = false, UsePixelPositioning = true };
        UiText.FillRow(tip, 0, 0, tip.Width, Hot);
        UiText.Print(tip, 1, 0, text, Color.White);
        int w = tip.Width * layout.TextCell.X, all = buttons.Length * FontSize.X;
        tip.Position = new Point(Math.Clamp(hot * FontSize.X + (FontSize.X - w) / 2, 0, all - w), FontSize.Y);
        Children.Add(tip);
    }

    public override bool ProcessMouse(SadConsole.Input.MouseScreenObjectState state)
    {
        var next = state.IsOnScreenObject && state.CellPosition.X >= 0 && state.CellPosition.X < buttons.Length ? state.CellPosition.X : -1;
        if (next != hot) { hot = next; Draw(); ShowTip(); }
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
