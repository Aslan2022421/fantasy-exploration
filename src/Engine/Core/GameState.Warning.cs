namespace FantasyExploration.Engine;

// S8 生命警告：生命從門檻（GameOptions.LowHpWarningPercent，預設 40%）以上掉到以下時記下來，
// 畫面看到就跳視窗；門檻是 null 就不警告
public sealed partial class GameState
{
    // 上一次看的時候是不是在門檻以上；一開局或在門檻以上就重新準備下一次警告
    private bool lowHpWasAbove = true;

    // 有還沒跳出來的警告
    public bool LowHpWarningPending { get; private set; }

    // 畫面跳完視窗後清掉
    public void ClearLowHpWarning() => LowHpWarningPending = false;

    // 新開一局或讀檔時照現在的生命設定，不觸發警告
    private void SyncLowHpState()
    {
        var hp = Player.GetStat(Stats.Hitpoints);
        lowHpWasAbove = hp == null || hp.BaseValue <= 0 || !IsLowHp(hp);
    }

    private bool IsLowHp(Statistic hp) =>
        Options.LowHpWarningPercent is { } pct && hp.Value * 100 < pct * hp.BaseValue;

    // 生命有變動時呼叫（扣血、回血、每做完一件事）
    internal void CheckLowHpWarning()
    {
        var hp = Player.GetStat(Stats.Hitpoints);
        if (hp == null || hp.BaseValue <= 0)
        {
            lowHpWasAbove = true;
            return;
        }
        var below = IsLowHp(hp);
        if (below && lowHpWasAbove && !PlayerDead) LowHpWarningPending = true;
        lowHpWasAbove = !below;
    }
}
