using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 選單裡的遊戲資訊，以及問是或否
internal sealed partial class GameScreen
{
    private void AskYesNo(string title, string text, Action yes, Action no, bool dangerous = false) => OpenList(WindowSpec.YesNo(title, text, yes, no, dangerous));

    private void OpenInfo() => OpenList(new WindowSpec("遊戲資訊", new List<ListRow>
    {
        new(null, "模式", "經典（死了就結束，存檔刪掉）", null),
        new(null, "回合數", game.TurnsSurvived.ToString(), null),
        new(null, "世界種子", game.World.WorldSeed.ToString(), null),
        new(null, "複製種子", "C", CopySeed),
    }) { Back = OpenMenu, TitleKey = SadConsole.Input.Keys.C, TitleAction = CopySeed });

    private void CopySeed()
    {
        CloseWindows();
        game.Log.Add(Clipboard.Write(game.World.WorldSeed.ToString()) ? "世界種子已經複製到剪貼簿。" : "複製不了，剪貼簿被別的程式佔住了。");
        Redraw();
    }
}
