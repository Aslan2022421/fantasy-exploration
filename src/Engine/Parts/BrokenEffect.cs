namespace FantasyExploration.Engine;

// 壞掉（D7-3、T1，照 Qud 的 Broken）：沒有生命的東西生命掉到上限四分之一以下就掛上這個效果。
// 沒有期限、跟著存檔走；名字加「（壞了）」、價值剩 1%、不能裝備、武器與防護功能停掉、容器會漏。
public sealed class BrokenEffect : Effect
{
    public override string Name => "壞了";
    public override string Details => "不能裝備，功能停掉了。";
    public override bool CountsDown => false;

    // 堅固的不會壞（ModSturdy）
    protected override bool Fits(GameObject target) => !ItemMods.Has(target, ItemMods.Sturdy);

    // 掛上時不需要改數值；功能的停用由各零件看有沒有這個效果決定
    public override void OnApply() { }
}
