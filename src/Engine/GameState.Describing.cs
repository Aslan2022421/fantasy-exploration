namespace FantasyExploration.Engine;

// 生物怎麼樣（V8）：態度、難度、傷勢，查看與最下面的目標共用。不寫生命數字
public sealed partial class GameState
{
    // 「敵對，普通，輕傷」；自己只寫傷勢，沒有腦的東西（樹、桌子）也是
    public string ConditionOf(GameObject o)
    {
        if (o == Player || o.GetPart<Brain>() is not { } brain) return o.WoundLevel;
        var mood = brain switch { { Hostile: true } => "敵對", { Friendly: true } => "友好", _ => "中立" };
        return $"{mood}，{Difficulty.Of(Player, o)}，{o.WoundLevel}";
    }

    // 最下面的目標：「狼（敵對，普通，輕傷）」；失明、或牠走到看不見的地方，不知道牠現在怎麼樣，只寫名字
    public string TargetText(GameObject o)
    {
        var known = !Player.HasEffect<BlindEffect>() && (o.Zone != Zone || Visible[o.X, o.Y]);
        return known && ConditionOf(o) is { Length: > 0 } how ? $"{o.Name}（{how}）" : o.Name;
    }
}
