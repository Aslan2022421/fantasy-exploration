using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 開局配點：一項一行，上下選、左右加減，也能用滑鼠點；R 隨機、Delete 重設（照 Qud）、Enter 開始。
// 點數沒用完先問一次。Esc 不玩了，回主選單（照 Qud 的建角畫面）
internal sealed class AttributeWindow : Console
{
    public const int Cols = 72;
    public const int Rows = FirstRow + 6 + 7;
    private const int FirstRow = 7, MinusX = 16, ValueX = 20, PlusX = 23;
    private static readonly Color ChosenBg = new(0, 60, 110);

    private static readonly string[] Effects = { "穿透護甲、負重上限", "命中率、閃避值", "生命上限、回復速度", "檢查不認得的東西", "回復速度", "交易價格" };

    private readonly AttributeBuild build = new();
    private readonly Action<AttributeBuild> begin;
    private readonly Action leave;
    private int chosen;
    private bool asking;

    public AttributeWindow(IFont font, Point fontSize, Action<AttributeBuild> begin, Action leave) : base(Cols, Rows)
    {
        Font = font;
        FontSize = fontSize;
        this.begin = begin;
        this.leave = leave;
        Surface.DefaultBackground = Color.Black;
        Draw();
    }

    private static int ButtonY => Rows - 4;
    private (int X, string Text, Action Press)[] Buttons => asking
        ? new (int, string, Action)[] { (2, "是 Enter", () => begin(build)), (18, "否 Esc", () => Asking(false)) }
        : new (int, string, Action)[] { (2, "開始 Enter", Start), (18, "隨機 R", Randomize), (30, "重設 Delete", Reset), (46, "回主選單 Esc", leave) };

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 2, "分配屬性", Color.White);
        var x = 2 + UiText.Print(this, 2, 4, "剩下的點數：", Palette.Of(DfColor.LightGray));
        UiText.Print(this, x, 4, build.Left.ToString(), build.Left > 0 ? Palette.Of(DfColor.Yellow) : Color.White);
        UiText.Print(this, 28, 5, "修正", Palette.Of(DfColor.DarkGray));
        UiText.Print(this, 35, 5, "下一點", Palette.Of(DfColor.DarkGray));
        for (var i = 0; i < GameState.Attributes.Length; i++)
        {
            var (stat, name) = GameState.Attributes[i];
            var y = FirstRow + i - 1;
            if (i == chosen) UiText.FillRow(this, y, 1, Cols - 1, ChosenBg);
            var dim = Palette.Dimmed(i == chosen);
            UiText.Print(this, 4, y, name, Color.White);
            UiText.Print(this, MinusX, y, "-", build.CanTake(stat) ? Palette.Of(DfColor.LightGreen) : dim);
            UiText.Print(this, ValueX - 1, y, build[stat].ToString(), Color.White);
            UiText.Print(this, PlusX, y, "+", build.CanAdd(stat) ? Palette.Of(DfColor.LightGreen) : dim);
            UiText.Print(this, 28, y, $"{(int)Math.Floor((build[stat] - 16) / 2.0):+0;-0;0}", Color.White);
            UiText.Print(this, 35, y, build[stat] >= AttributeBuild.Max ? "最高了" : $"{AttributeBuild.NextCost(build[stat])} 點", Palette.Of(DfColor.LightGray));
            UiText.Print(this, 45, y, Effects[i], Palette.Of(DfColor.LightGray));
        }
        UiText.Print(this, 2, FirstRow + 6, asking ? $"還有 {build.Left} 點沒用。真的要開始嗎？"
            : $"開局生命 {build[Stats.Constitution]}　負重上限 {build[Stats.Strength] * 15}", asking ? Palette.Of(DfColor.Yellow) : Color.White);
        foreach (var (bx, text, _) in Buttons)
        {
            UiText.Box(this, bx, ButtonY, UiText.Width(text) + 4, 3, Palette.Of(DfColor.LightGreen));
            UiText.Print(this, bx + 2, ButtonY + 1, text, Color.White);
        }
    }

    private void Start()
    {
        if (build.Left > 0) Asking(true); else begin(build);
    }

    private void Asking(bool on)
    {
        asking = on;
        Draw();
    }

    private void Randomize()
    {
        build.Randomize(Random.Shared);
        Draw();
    }

    private void Reset()
    {
        build.Reset();
        Draw();
    }

    private void Change(int row, int by)
    {
        chosen = row;
        var stat = GameState.Attributes[row].Stat;
        if (by > 0) build.Add(stat);
        else if (by < 0) build.Take(stat);
        Draw();
    }

    public void Press(Keyboard k)
    {
        if (asking)
        {
            if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Y)) begin(build);
            else if (k.IsKeyPressed(Keys.Escape) || k.IsKeyPressed(Keys.N)) Asking(false);
            return;
        }
        var count = GameState.Attributes.Length;
        if (k.IsKeyPressed(Keys.Enter)) Start();
        else if (k.IsKeyPressed(Keys.Escape)) leave();
        else if (k.IsKeyPressed(Keys.R)) Randomize();
        else if (k.IsKeyPressed(Keys.Delete)) Reset();
        else if (k.IsKeyPressed(Keys.Up) || k.IsKeyPressed(Keys.W) || NumPadKeys.Pressed(k, Keys.NumPad8)) Change((chosen + count - 1) % count, 0);
        else if (k.IsKeyPressed(Keys.Down) || k.IsKeyPressed(Keys.S) || NumPadKeys.Pressed(k, Keys.NumPad2)) Change((chosen + 1) % count, 0);
        else if (k.IsKeyPressed(Keys.Left) || k.IsKeyPressed(Keys.A) || NumPadKeys.Pressed(k, Keys.NumPad4) || NumPadKeys.Pressed(k, Keys.Subtract)) Change(chosen, -1);
        else if (k.IsKeyPressed(Keys.Right) || k.IsKeyPressed(Keys.D) || NumPadKeys.Pressed(k, Keys.NumPad6) || NumPadKeys.Pressed(k, Keys.Add)) Change(chosen, 1);
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject || !state.Mouse.LeftClicked) return base.ProcessMouse(state);
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        foreach (var (bx, text, press) in Buttons)
            if (y >= ButtonY && y < ButtonY + 3 && x >= bx && x < bx + UiText.Width(text) + 4) { press(); return true; }
        var row = y - FirstRow + 1;
        if (asking || row < 0 || row >= GameState.Attributes.Length || x < 1 || x >= Cols - 1) return true;
        // 加減號左右各多一格也算點到
        Change(row, Math.Abs(x - MinusX) <= 1 ? -1 : Math.Abs(x - PlusX) <= 1 ? 1 : 0);
        return true;
    }
}
