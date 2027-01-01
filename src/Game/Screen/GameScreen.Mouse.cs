using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 滑鼠在地圖上點了做什麼
internal sealed partial class GameScreen
{
    // ---- 查看與滑鼠 ----

    // 智慧使用：點自己等一回合；點旁邊的格子，有敵對生物就攻擊，有門、箱子、會說話的人就用它，其他走過去（看得到敵人時只走一步）
    private void SmartUse(int x, int y)
    {
        StopAuto();
        if (x == game.Player.X && y == game.Player.Y)
        {
            game.WaitOrBeatFire();
            AfterAction();
            return;
        }
        int dx = x - game.Player.X, dy = y - game.Player.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == 1)
        {
            if (game.IsHostile(game.Zone.CreatureAt(x, y)))
            {
                game.PlayerStep(dx, dy);
                AfterAction();
                return;
            }
            if (game.OnWorldMap) { game.PlayerStep(dx, dy); AfterAction(); return; }
            if (places.UseAt(x, y)) { AfterAction(); return; }
        }
        // 遠處能用的東西：走過去，到了旁邊就用它（引擎走到旁邊會把東西交給這裡）
        // 只看知道的：沒看過的格子、看不到的生物不算；要站在上面才能用的（樓梯）走過去就停，不自動上下樓
        // 礦岩也是走到旁邊，接著一直敲到打穿（PlaceMenus.UseReached）；手上沒有鎬就只寫原因
        var usable = !game.Seen[x, y] ? null : places.OreAt(x, y) ?? places.UsableAt(x, y).FirstOrDefault(o => game.UseOf(o)!.Reach > 0);
        if (usable?.HasPart<OreRock>() == true && game.DigTool == null) game.StartDigTo(x, y);
        else game.WalkOrStep(x, y, usable);
        // 本來就在旁邊的直接敲
        if (usable?.HasPart<OreRock>() == true && game.TakeAutoUseTarget() is { } beside) places.UseReached(beside);
        AfterAction();
    }

    // 地圖上滾輪放大縮小；開著選單或視窗時不動（查看時可以）
    private void Zoom(int by)
    {
        if (Building || (map.LookCell == null && (menu != null || AnyWindow))) return;
        if (map.ZoomBy(by)) Redraw();
    }

    private void RightClickMap(int x, int y, bool ctrl, bool shift)
    {
        if (game.PlayerDead || Building) return;
        if (aim != null) { EndAim(); Redraw(); return; }
        if (pickCell != null) { CancelPick(); Redraw(); return; }
        // 動作選單或查看開著時，右鍵點別格就換成那一格的選單；其他視窗開著時不動
        if (map.LookCell != null || menu != null) CloseWindows();
        if (AnyWindow) return;
        StopAuto();
        if (shift) { LookAt(x, y); return; }
        if ((ctrl ? places.Everything(x, y) : places.Actions(x, y)) is not { } spec) return;
        OpenActions(spec);
    }

    private void ClickMap(int x, int y, bool ctrl, bool shift)
    {
        if (game.PlayerDead || Building) return;
        if (aim != null)
        {
            if (!aimThrow) FireAt(x, y);
            else if ((x, y) == (game.Player.X, game.Player.Y)) AskThrowSelf((x, y));
            else FinishThrow((x, y));
            return;
        }
        if (pickCell != null) { FinishPick(x, y); return; }
        if (map.LookCell != null || menu != null) { CloseWindows(); return; }
        if (AnyWindow) return;
        // Ctrl＋左鍵強制攻擊（照 Qud）：旁邊直接打，遠的走過去；查看改用 Shift＋右鍵或 L
        if (ctrl) { ForceAttackCellAt(x, y); return; }
        if (shift) { ForceMove(x, y); return; }
        SmartUse(x, y);
    }

    private void ForceAttackCellAt(int x, int y)
    {
        StopAuto();
        game.ForceAttackCell(x, y);
        AfterAction();
    }

    // Shift＋左鍵強制移動：旁邊就走一步（不會變成使用），遠處走過去（看得到敵人時只走一步）
    private void ForceMove(int x, int y)
    {
        StopAuto();
        int dx = x - game.Player.X, dy = y - game.Player.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == 1)
        {
            game.PlayerStep(dx, dy);
            AfterAction();
            return;
        }
        game.WalkOrStep(x, y);
        AfterAction();
    }
}
