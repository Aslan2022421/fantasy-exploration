using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 最下面一行：生效中的效果｜目標（瞄準時是瞄著的生物）｜右邊是滑鼠指的那一格，沒指著地圖時寫腳下能做的事（例如站在樓梯上）與遠程武器（照 Qud 的 MissileWeaponArea）
internal sealed class BottomBar : Console
{
    private static readonly Color Sep = new(90, 90, 90);

    private readonly Action onEffects, onTarget;
    private readonly Func<string, string> keyOf;

    // 點效果那一段開效果說明，點目標那一段選目標（照 Qud 的 AbilityBar）
    public BottomBar(IFont font, Layout l, Action onEffects, Action onTarget, Func<string, string> keyOf) : base(l.ScreenCols, 1)
    {
        this.onEffects = onEffects;
        this.onTarget = onTarget;
        this.keyOf = keyOf;
        Font = font;
        FontSize = l.TextCell;
        // 底要實心：透明的底合成時會再乘一次透明度，字會變細
        Surface.DefaultBackground = Color.Black;
    }

    public void Draw(GameState game, string hover, GameObject? aimed = null)
    {
        this.Clear();
        var third = Width / 3;
        var x = UiText.Print(this, 1, 0, "生效中的效果：", Palette.Of(DfColor.LightGray)) + 1;
        var effects = string.Join("、", game.Player.Effects.Select(e => e.Name).Where(n => n != ""));
        UiText.Print(this, x, 0, effects != "" ? effects : "無", Palette.Of(effects != "" ? DfColor.White : DfColor.DarkGray), third - x - 1);
        UiText.VLine(this, third, 0, Sep);
        x = third + 2 + UiText.Print(this, third + 2, 0, "目標：", Palette.Of(DfColor.LightGray));
        if ((aimed ?? game.Target) is { } t)
        {
            UiText.Print(this, x, 0, game.TargetText(t), Palette.Of(DfColor.LightRed), third - 8);
        }
        else UiText.Print(this, x, 0, "[無]", Palette.Of(DfColor.DarkGray));
        UiText.VLine(this, third * 2, 0, Sep);

        var here = new List<string>();
        if (game.OnWorldMap) here.Add("[>]進入這裡");
        if (game.StairsHere is { } s) here.Add(s.HasPart<StairsDown>() ? "[>]下樓" : "[<]上樓");
        if (game.TakeableHere.Count > 0) here.Add("[G]撿起");
        if (game.UsableNearby is { Count: > 0 } near) here.Add(near.Count == 1 ? $"[空白鍵]{game.UseOf(near[0])?.Text}：{near[0].Name}" : "[空白鍵]使用");
        x = third * 2 + 2;
        var end = Width - 1;
        if (hover != "") { UiText.Print(this, x, 0, hover, Palette.Of(DfColor.Yellow), end - x); return; }
        if (here.Count > 0) x += UiText.Print(this, x, 0, string.Join(" ", here), Palette.Of(DfColor.Yellow), end - x) + 2;
        if (!game.OnWorldMap) DrawWeapons(game, x, end);
    }

    // 手上的弓與箭、投擲格的東西，前面寫按哪個鍵；放不下就截掉
    private void DrawWeapons(GameState game, int x, int end)
    {
        void Weapon(string id, string verb, string what, bool ready)
        {
            if (x >= end) return;
            x += UiText.Print(this, x, 0, $"[{keyOf(id)}]", Palette.Of(ready ? DfColor.Yellow : DfColor.DarkGray), end - x);
            x += UiText.Print(this, x, 0, $"{verb} {what}", Palette.Of(ready ? DfColor.LightGray : DfColor.DarkGray), end - x) + 2;
        }
        if (game.MissileWeaponObject is { } bow && bow.GetPart<MissileWeapon>() is { } w)
        {
            var arrow = game.AmmoFor(w);
            var count = game.AmmoChoices(bow).FirstOrDefault(a => a.Blueprint == arrow?.Blueprint);
            Weapon("Fire", "射擊", arrow == null ? $"{bow.BaseName}（沒有{w.AmmoName}）" : $"{bow.BaseName}（{count.Name} {count.Count}）", game.CannotFire() == null);
        }
        if (game.Body.In(Body.ThrownSlot) is { } thrown) Weapon("Throw", "投擲", thrown.Name, true);
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (state.IsOnScreenObject && state.Mouse.LeftClicked)
        {
            var third = Width / 3;
            if (state.CellPosition.X < third) onEffects();
            else if (state.CellPosition.X < third * 2) onTarget();
        }
        return base.ProcessMouse(state);
    }
}
