namespace FantasyExploration.Engine;

// 生物怎麼樣（V8）：態度、難度、傷勢，給查看與最下面的目標用。不寫生命數字
public sealed partial class GameState
{
    // 「敵對，普通，輕傷」；自己只寫傷勢，沒有腦的東西（樹、桌子）也是
    public string ConditionOf(GameObject o)
    {
        return string.Join("，", new[] { MoodOf(o), o.WoundLevel }.Where(t => t != ""));
    }

    // 「敵對，普通」；自己與沒有腦的東西是空的
    private string MoodOf(GameObject o) => o == Player || o.GetPart<Brain>() is not { } brain ? ""
        : $"{brain switch { { Hostile: true } => "敵對", { Friendly: true } => "友好", _ => "中立" }}，{Difficulty.Of(Player, o)}";

    // 最下面的目標：「狼（輕傷，敵對，普通）」，順序照 Qud 的 AbilityBar；失明、走到看不見的地方照樣寫（Qud 不分）
    public string TargetText(GameObject o)
    {
        var how = string.Join("，", new[] { o.WoundLevel, MoodOf(o) }.Where(t => t != ""));
        return how != "" ? $"{o.Name}（{how}）" : o.Name;
    }
}
