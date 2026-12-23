using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 瞄準：射箭與投擲共用
internal sealed partial class GameScreen
{
    // R：裝上別種箭（T3）；沒裝備遠程武器就寫一句
    private void Reload()
    {
        if (game.MissileWeaponObject is not { } bow)
        {
            game.Log.Add("你沒有裝備遠程武器。");
            Redraw();
            return;
        }
        places.Reload(bow);
    }

    private void StartAim()
    {
        aimThrow = false;
        if (game.CannotFire() is { } why) { game.Log.Add(why); Redraw(); return; }
        var foe = game.DefaultAimTarget;
        SetAim(foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y);
    }

    // 查看時按 F：直接瞄準那一格
    private void StartAimAt(int x, int y)
    {
        StartAim();
        if (aim != null) SetAim(x, y);
    }

    // 投擲（T）：瞄準畫面跟弓箭共用，預設對著目前的目標
    private void StartThrowAim()
    {
        aimThrow = true;
        if (game.CannotThrow() is { } why) { aimThrow = false; game.Log.Add(why); Redraw(); return; }
        var foe = game.DefaultAimTarget;
        SetAim(foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y);
    }

    private void SetAim(int x, int y)
    {
        aim = (Math.Clamp(x, 0, Zone.Width - 1), Math.Clamp(y, 0, Zone.Height - 1));
        var (line, target, percent) = aimThrow ? game.AimThrow(aim.Value.x, aim.Value.y) : game.Aim(aim.Value.x, aim.Value.y);
        map.AimLine = line;
        map.AimCell = aim;
        aimTarget = target;
        aimText = (target != null ? $"命中率 {percent}%" : aimThrow ? "投擲" : "瞄準")
            + $" [{(aimThrow ? "T]投擲" : "F]射擊")} [M]標記 [F1]{(locked ? "解鎖" : "鎖定")} [Esc]取消";
        map.Draw(game);
        DrawBottom();
    }

    private void EndAim()
    {
        aim = null;
        aimText = null;
        aimTarget = null;
        aimThrow = false;
        map.AimLine = new();
        map.AimCell = null;
    }

    private void FireAt(int x, int y)
    {
        EndAim();
        game.Fire(x, y);
        AfterAction();
    }

    private void PressAiming(Keyboard k, (int x, int y) at)
    {
        if (k.IsKeyPressed(Keys.Escape)) { EndAim(); Redraw(); }
        // 照 Qud：再按一次 F（投擲是 T），或確認鍵（空白鍵、Enter）
        else if (aimThrow && (k.IsKeyPressed(Keys.T) || k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.Enter)))
        {
            // 丟自己先問
            if (at == (game.Player.X, game.Player.Y)) AskThrowSelf(at);
            else FinishThrow(at);
        }
        else if (!aimThrow && (k.IsKeyPressed(Keys.F) || k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.Enter))) FireAt(at.x, at.y);
        // Num 5 或句號瞄準自己、M 把那一格的生物標成目標、F1 鎖定（Commands.xml 的 Targeting）
        else if (NumPadKeys.Pressed(k, Keys.NumPad5) || k.IsKeyPressed(Keys.OemPeriod)) SetAim(game.Player.X, game.Player.Y);
        else if (k.IsKeyPressed(Keys.M)) { if (aimTarget != null && aimTarget != game.Player) game.SetTarget(aimTarget); DrawBottom(); }
        else if (k.IsKeyPressed(Keys.F1)) { locked = !locked; SetAim(at.x, at.y); }
        else if (Direction(k) is { } d) { var to = MoveCursor(at, d); SetAim(to.x, to.y); }
    }

    private void FinishThrow((int x, int y) at)
    {
        if (ConfirmImportantThrow(() => { EndAim(); game.Throw(at.x, at.y); AfterAction(); })) return;
        EndAim();
        game.Throw(at.x, at.y);
        AfterAction();
    }

    // 標記重要的投擲物丟出去前先問一次（T6）；鍵盤與滑鼠共用
    private bool ConfirmImportantThrow(Action proceed)
    {
        if (game.ThrownWeaponObject is not { IsImportant: true } item) return false;
        OpenList(new WindowSpec("確定嗎", new List<ListRow>
        {
            new(null, "是", "", () => { CloseWindows(); proceed(); }),
            new(null, "否", "Esc", CloseWindows),
        }) { Text = $"{item.BaseName}很重要。真的要丟出去嗎？", Back = CloseWindows });
        return true;
    }

    // 瞄準自己要投擲：先問一次，答否就回到瞄準
    private void AskThrowSelf((int x, int y) at) => OpenList(new WindowSpec("丟自己", new List<ListRow>
    {
        new(null, "是", "", () =>
        {
            CloseWindows();
            if (ConfirmImportantThrow(() => { EndAim(); game.Throw(at.x, at.y); AfterAction(); })) return;
            EndAim();
            game.Throw(at.x, at.y);
            AfterAction();
        }),
        new(null, "否", "Esc", CloseWindows),
    }) { Text = "要把投擲武器丟向自己嗎？", Back = CloseWindows });
}
