namespace FantasyExploration.Engine;

// 生物怎麼樣（V8）：態度、難度、傷勢，給查看與最下面的目標用。不寫生命數字
public sealed partial class GameState
{
    // 「敵對，普通，輕傷」；自己只寫傷勢，沒有腦的東西（樹、桌子）也是
    public string ConditionOf(GameObject o)
    {
        return string.Join("，", new[] { MoodOf(o), o.WoundLevel }.Where(t => t != ""));
    }

    // 展示櫃這類看得到裡面的容器：裡面東西的名稱，用頓號分開；沒有或不是那種容器是空的
    public string ShownContents(GameObject o) => o.HasTag("ShowContents") && o.GetPart<Inventory>() is { Objects.Count: > 0 } bag
        ? string.Join("、", bag.Objects.Select(i => i.Name)) : "";

    // 查看時描述下面的一行（照 Qud 的 Brain，Calm 寫 docile）：溫和的生物不會為小事翻臉。其他是空的
    public static string DemeanorOf(GameObject o) => o.GetPart<Brain>() is { } brain && CalmToPlayer(brain) ? "性情：溫順" : "";

    // 查看時寫會不會圍攻、現在加多少（照 Qud 的 Swarmer）：對牠正在打的，沒有就對冒險者。不會的是空的
    public string SwarmTextOf(GameObject o)
    {
        if (o.GetPart<Swarmer>() is not { } swarmer) return "";
        var target = Find(o.GetPart<Brain>()?.TargetId ?? 0) ?? Player;
        return $"圍攻：第二隻同伴起，每隻讓命中、穿透各 +1（現在 +{swarmer.BonusAgainst(target)}）"
            + (swarmer.ExtraBonus > 0 ? $"；領頭：牠圍著目標時，其他會圍攻的同伴再加 {swarmer.ExtraBonus}" : "");
    }

    // 「敵對，普通」；自己與沒有腦的東西是空的
    private string MoodOf(GameObject o) => o == Player || !o.HasPart<Brain>() ? ""
        : $"{AttitudeOf(o, Player) switch { Attitude.Hostile => "敵對", Attitude.Friendly => "友好", _ => "中立" }}，{Difficulty.Of(Player, o)}";

    // 最下面的目標：「狼（輕傷，敵對，普通）」，順序照 Qud 的 AbilityBar。看不到就取消目標（DropUnseenTarget）
    public string TargetText(GameObject o)
    {
        var how = string.Join("，", new[] { o.WoundLevel, MoodOf(o) }.Where(t => t != ""));
        return how != "" ? $"{o.Name}（{how}）" : o.Name;
    }
}
