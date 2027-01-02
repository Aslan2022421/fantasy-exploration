namespace FantasyExploration.Engine;

// 鐵砧：金屬的東西要貼著它才能做（v0.1.7）；用它就是打開製作畫面（畫面那一側開）
public sealed class Anvil : Part, IHandle<GetActionsEvent>
{
    public const string Craft = "OpenCrafting";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Craft, 'M', "製作") { Use = true, Default = 10 });
        return true;
    }
}

// 圖紙（照 Qud 的 DataDisk）：生出來時從非起始配方裡平均挑一張；讀了就學會，用掉，不花時間；已經會的不會用掉。
// Qud 還能拿著碟片直接做而不學，使用者定讀了就學會，沒有做
public sealed class Schematic : Part, IHandle<ObjectCreatedEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string LearnIt = "LearnSchematic";

    // 價格看它要的最高級的材料（DataDisk 的 ObjectCreatedEvent）：沒有階級的 50，每一階加 50
    public const int BaseValue = 50, ValuePerTier = 50;

    // 哪一張（Recipe.Makes）
    public string Recipe { get; set; } = "";

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        var all = Recipes.All.Where(r => !r.Basic).ToList();
        if (Recipe == "" && all.Count > 0) Recipe = all[e.Rng.Next(all.Count)].Makes;
        if (Recipes.Find(Recipe) is not { } r) return true;
        Parent.GetPart<Render>()!.DisplayName = $"圖紙：{r.Name}";
        Parent.GetPart<Commerce>()!.Value = BaseValue + ValuePerTier * r.Tier;
        return true;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Recipes.Find(Recipe) is { } r) e.Add(new ObjectAction(LearnIt, 'L', e.Game.Knows(r) ? "學起來（已經會了）" : "學起來") { Default = e.Game.Knows(r) ? 0 : 300, Consumes = true, TouchesOwned = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != LearnIt || Recipes.Find(Recipe) is not { } r) return true;
        if (!e.Game.Learn(r)) { e.Game.Log.Add($"你已經會做{r.Name}了。"); return true; }
        GameState.RemoveOne(Parent);
        e.Game.AddLine(LogColor.Mark('G', $"你學會了做{r.Name}。"));
        return true;
    }
}

// 草藥膏（v0.1.7 的 herb-salve、craft.js 的 planUse）：附近沒有敵人時塗在自己身上，回復 Heal 點生命，花一個動作。
// 舊版另外乘醫療技能、加感知修正，現在都沒有，只留基礎值
public sealed class Salve : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Apply = "ApplySalve";

    public int Heal { get; set; } = 10;

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Apply, 'U', "塗在自己身上") { Default = !e.Held ? 0 : Parent.IsImportant ? -1 : 100, Consumes = true, TouchesOwned = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != Apply) return true;
        var hp = e.Game.Player.GetStat(Stats.Hitpoints)!;
        if (e.Game.ThreatNear) { e.Game.Log.Add("附近有敵人，不能塗藥膏。"); return true; }
        if (hp.Penalty <= 0) { e.Game.Log.Add("你沒有受傷。"); return true; }
        var healed = Math.Min(Heal, hp.Penalty);
        hp.Penalty -= healed;
        GameState.RemoveOne(Parent);
        e.Game.AddLine(LogColor.Mark('g', $"你塗上{Parent.PlainName}，回復 {healed} 點生命。"));
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
