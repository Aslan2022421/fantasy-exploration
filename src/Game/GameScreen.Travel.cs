using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 等待、上下樓
internal sealed partial class GameScreen
{
    // 開始等幾回合，重畫（不能開始時引擎已經寫了原因）
    private void StartWait(int turns)
    {
        game.StartWait(turns);
        Redraw();
    }

    // 等待選單（Ctrl＋`）：1、20、100、N 回合、休息到回滿、休息到天亮
    private void OpenWaitMenu() => OpenList(new WindowSpec("等待", new List<ListRow>
    {
        new(null, "等 1 回合", "", () => { CloseWindows(); game.WaitOrBeatFire(); AfterAction(); }),
        new(null, "等 20 回合", "", () => { CloseWindows(); StartWait(20); }),
        new(null, "等 100 回合", "", () => { CloseWindows(); StartWait(100); }),
        new(null, "等 N 回合", "", () => AskWaitN()),
        new(null, "休息到回滿", "", () => { CloseWindows(); game.StartRest(); Redraw(); }),
        new(null, "休息到同伴也回滿", "", () => { CloseWindows(); game.StartRestParty(); Redraw(); }),
        new(null, "休息到天亮", "", () => { CloseWindows(); game.StartRestToDay(); Redraw(); }),
        new(null, "寫詩", "花半天", () => { CloseWindows(); game.StartWriting(WritingKind.Poem); Redraw(); }),
        new(null, "作曲", "花半天", () => { CloseWindows(); game.StartWriting(WritingKind.Song); Redraw(); }),
        game.CanResume
            ? new(null, "繼續剛才的事", game.ResumeText, () =>
            {
                CloseWindows();
                game.ResumePaused();
                // 已經在要用的東西旁邊就直接用
                if (game.TakeAutoUseTarget() is { } use) places.UseReached(use);
                Redraw();
            })
            : new(null, "繼續剛才的事", "沒有被打斷的事", null, Dim: true),
    }));

    // 問要等幾回合；預設上一次輸入的數字
    private void AskWaitN() => AskNumber(new NumberSpec("要等幾回合？", 10000, game.LastWaitCount, n =>
    {
        CloseWindows();
        StartWait(n);
    }));

    // < 或 Num -：站在上樓梯上就上樓；地表上不在樓梯上就到世界地圖上（在那裡按 > 下來）；
    // 地下不在上樓梯上就問要不要走到最近看過的上樓梯（看不到的寫不知道在哪）
    private void TryGoUp()
    {
        if (game.PlayerDead || game.OnWorldMap) return;
        if (game.Climb(down: false)) { Redraw(); return; }
        if (game.Zone.Z == Zone.SurfaceZ) { AskWorldMap(); return; }
        if (game.StairsHere is { } here && here.HasPart<StairsUp>()) { Redraw(); return; }
        var up = game.Zone.AllObjects()
            .Where(o => o.HasPart<StairsUp>() && game.Seen[o.X, o.Y])
            .MinBy(o => Math.Max(Math.Abs(o.X - game.Player.X), Math.Abs(o.Y - game.Player.Y)));
        if (up == null)
        {
            game.Log.Add("你不知道上樓梯在哪裡。");
            Redraw();
            return;
        }
        AskWalk("上樓", "要走到最近的上樓梯嗎？", up);
    }

    // >：在世界地圖上就下來；站在下樓梯上就下樓；不在下樓梯上就問要不要走到最近看過的下樓梯
    private void TryGoDown()
    {
        if (game.PlayerDead) return;
        if (game.OnWorldMap) { game.LeaveWorldMap(); AfterAction(); return; }
        if (game.Climb(down: true)) { Redraw(); return; }
        if (game.StairsHere is { } here && here.HasPart<StairsDown>()) { Redraw(); return; }
        var down = game.Zone.AllObjects()
            .Where(o => o.HasPart<StairsDown>() && game.Seen[o.X, o.Y])
            .MinBy(o => Math.Max(Math.Abs(o.X - game.Player.X), Math.Abs(o.Y - game.Player.Y)));
        if (down == null)
        {
            game.Log.Add("你不知道下樓梯在哪裡。");
            Redraw();
            return;
        }
        AskWalk("下樓", "要走到最近的下樓梯嗎？", down);
    }

    // 走去樓梯：選項開著就先問
    private void AskWalk(string title, string text, GameObject stairs)
    {
        void Go() { CloseWindows(); StartWalk(stairs.X, stairs.Y); }
        if (game.Options.AskBeforeStairs) AskYesNo(title, text, Go, CloseWindows);
        else Go();
    }
}
