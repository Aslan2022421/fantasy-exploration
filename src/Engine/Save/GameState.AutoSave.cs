namespace FantasyExploration.Engine;

// 自動存檔（V12）：每換幾次區存一次（預設 5，Options.ZonesPerAutoSave；Qud 也是換區時存），等那個動作的時間跑完、輪到冒險者時才存
public sealed partial class GameState
{
    internal int zonesSinceSave;

    // 存檔失敗、還沒告訴玩家（畫面跳完視窗後清掉）
    public bool SaveFailed { get; set; }

    internal void AutoSaveIfDue()
    {
        if (Options.ZonesPerAutoSave <= 0 || zonesSinceSave < Options.ZonesPerAutoSave || SavePath is not { } path) return;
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
