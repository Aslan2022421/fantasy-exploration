using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 選一格時哪些格子可以選（照 Qud 的 PickTarget.AllowVis）
internal enum PickLimit { Any, Explored, Visible }

// 查看，與在地圖上選一格（強制攻擊、挖到哪裡、走到哪裡、選目標）
internal sealed partial class GameScreen
{
    // 正在選一格：選到哪、問什麼、選好了做什麼、限制
    private (int x, int y)? pickCell;
    private string pickPrompt = "";
    private Action<int, int> pickDone = (_, _) => { };
    private PickLimit pickLimit;

    // 鎖定（F1；查看時 L 也行）：方向鍵直接跳到那個方向最近的生物。查看與選格子共用，記到關遊戲為止（照 Qud 的 LookLocked）
    private bool locked;

    // 查看的那一格有好幾樣時，看第幾樣
    private int lookIndex;

    // ---- 查看 ----

    private void LookAt(int x, int y) => LookAt(x, y, 0);

    private void LookAt(int x, int y, int index)
    {
        map.LookCell = (Math.Clamp(x, 0, Zone.Width - 1), Math.Clamp(y, 0, Zone.Height - 1));
        lookIndex = index;
        map.Draw(game);
        OpenList(places.Look(map.LookCell.Value.x, map.LookCell.Value.y, ref lookIndex));
        DrawBottom();
    }

    private string LookHelp => $"查看　[空白]互動 [Enter]走過去 [F]射擊 [L]{(locked ? "解鎖" : "鎖定")}";

    // 照 Qud 的 Look.ShowLooker；走過去用 Enter（自訂：Qud 是 W，我們 W 是移動游標）
    private void PressLooking(Keyboard k, (int x, int y) c)
    {
        if (k.IsKeyPressed(Keys.Escape)) { CloseWindows(); Redraw(); }
        else if (k.IsKeyPressed(Keys.Enter)) { CloseWindows(); ForceMove(c.x, c.y); }
        else if (k.IsKeyPressed(Keys.L) || k.IsKeyPressed(Keys.F1)) { locked = !locked; DrawBottom(); }
        else if (k.IsKeyPressed(Keys.F)) { CloseWindows(); StartAimAt(c.x, c.y); }
        else if (k.IsKeyPressed(Keys.Space))
        {
            if (places.ThingAt(c.x, c.y, lookIndex) is not { } thing) return;
            CloseWindows();
            OpenActions(places.ActionsOf(thing));
        }
        else if (PlusMinus(k) is var by and not 0) LookAt(c.x, c.y, lookIndex + by);
        else if (Direction(k) is { } d)
        {
            var to = MoveCursor(c, d);
            LookAt(to.x, to.y);
        }
        else list?.Press(k);
    }

    // 游標往那個方向：鎖定時跳到那個方向（左右各 45 度以內）最近的看得到的生物，沒有就走一格
    private (int x, int y) MoveCursor((int x, int y) from, (int dx, int dy) d)
    {
        if (locked && !game.OnWorldMap)
        {
            var next = game.Zone.Creatures.Where(o => !o.IsDead && game.Visible[o.X, o.Y] && InCone(o.X - from.x, o.Y - from.y))
                .MinBy(o => (o.X - from.x) * (o.X - from.x) + (o.Y - from.y) * (o.Y - from.y));
            if (next != null) return (next.X, next.Y);
        }
        return (Math.Clamp(from.x + d.dx, 0, Zone.Width - 1), Math.Clamp(from.y + d.dy, 0, Zone.Height - 1));

        bool InCone(int x, int y)
        {
            if ((x, y) == (0, 0)) return false;
            var along = x * d.dx + y * d.dy;
            return along > 0 && along >= Math.Sqrt((x * x + y * y) * (d.dx * d.dx + d.dy * d.dy)) * 0.7;
        }
    }

    // ---- 選一格（方向鍵或滑鼠；Enter、空白鍵確認，Esc、右鍵取消）----

    private void StartPick(string prompt, Action<int, int> done)
    {
        var foe = game.DefaultAimTarget;
        StartPickAt(prompt, foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y, done);
    }

    private void StartPickAt(string prompt, int x, int y, Action<int, int> done, PickLimit limit = PickLimit.Any)
    {
        (pickPrompt, pickDone, pickCell, pickLimit) = (prompt, done, (x, y), limit);
        map.AimLine = new();
        map.AimCell = pickCell;
        map.Draw(game);
        DrawBottom();
    }

    // 選目標（Ctrl＋T）：從最近的敵人開始，一開始就鎖定；選到沒有生物的格子就取消目標（照 Qud 的 CmdTarget）
    private void StartTargetPick()
    {
        locked = true;
        var foe = game.DefaultAimTarget;
        StartPickAt("選目標", foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y, (x, y) =>
        {
            game.SetTarget(game.Zone.CreatureAt(x, y) is { } o && o != game.Player ? o : null);
            Redraw();
        }, PickLimit.Visible);
    }

    // 選不得的寫一句，留在選格子裡（照 Qud 的 PickTarget）
    private void FinishPick(int x, int y)
    {
        var why = pickLimit switch
        {
            PickLimit.Visible when !game.Visible[x, y] => "只能選看得到的格子。",
            PickLimit.Explored when !game.Seen[x, y] => "只能選探索過的格子。",
            _ => "",
        };
        if (why != "") { game.Log.Add(why); Redraw(); return; }
        CancelPick();
        pickDone(x, y);
    }

    private void CancelPick()
    {
        pickCell = null;
        map.AimCell = null;
    }

    private void PressPick(Keyboard k, (int x, int y) at)
    {
        if (k.IsKeyPressed(Keys.Escape)) { CancelPick(); Redraw(); }
        else if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.OemPipe) || k.IsKeyPressed(Keys.OemBackslash)) FinishPick(at.x, at.y);
        else if (k.IsKeyPressed(Keys.F1)) { locked = !locked; DrawBottom(); }
        else if (Direction(k) is { } d)
        {
            pickCell = map.AimCell = MoveCursor(at, d);
            map.Draw(game);
            DrawBottom();
        }
    }
}
