namespace FantasyExploration.Engine;

// 自動存檔（V12）：每換 5 次區存一次（Qud 也是換區時存），等那個動作的時間跑完、輪到冒險者時才存
public sealed partial class GameState
{
    public const int ZonesPerAutoSave = 5;
    private int zonesSinceSave;

    // 存檔失敗、還沒告訴玩家（畫面跳完視窗後清掉）
    public bool SaveFailed { get; set; }

    private void AutoSaveIfDue()
    {
        if (zonesSinceSave < ZonesPerAutoSave || SavePath is not { } path) return;
        zonesSinceSave = 0;
        try
        {
            SaveGame.Save(this, path);
        }
        // 磁碟滿了、檔案被別的程式佔住：遊戲接著玩，下一次再存
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SaveFailed = true;
        }
    }
}
