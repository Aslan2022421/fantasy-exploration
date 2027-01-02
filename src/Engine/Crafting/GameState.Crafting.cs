namespace FantasyExploration.Engine;

// 製造（規則照 Qud 的 TinkeringScreen.PerformUITinkerBuild：會那張配方、材料夠、附近沒有敵人，花一個動作，不會失敗；
// 材料與鐵砧照 v0.1.7）。使用者定不用技能
public sealed partial class GameState
{
    // 學會的配方（Recipe.Makes），跟著存檔
    public HashSet<string> KnownRecipes { get; } = new();

    public bool Knows(Recipe r) => r.Basic || KnownRecipes.Contains(r.Makes);

    // 身邊（含腳下）有沒有鐵砧
    public bool AnvilNear => !OnWorldMap && (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
        from o in Zone.ObjectsAt(Player.X + dx, Player.Y + dy) select o).Any(o => o.HasPart<Anvil>());

    // 背包裡拿來當材料的：標記重要的、任務要的、生鏽的不用
    private IEnumerable<GameObject> MaterialsOf(string blueprint) => Bag.Objects.Where(o => o.Blueprint == blueprint && !o.IsImportant && !o.IsBusted);

    private int HaveOf(string blueprint) => MaterialsOf(blueprint).Sum(o => o.Count);

    // 背包裡任何一張配方用得上的材料種類與總數（R15）：製作畫面一直列出所有手上的材料與數量。
    // 標記重要的、壞掉的、生鏽的不算材料，跟 Have 的取法一樣；照名字排
    public List<(string Blueprint, string Name, int Count)> HeldMaterials()
    {
        var used = Recipes.All.SelectMany(r => r.Needs).SelectMany(n => n.Of).ToHashSet();
        return Bag.Objects.Where(o => used.Contains(o.Blueprint) && !o.IsImportant && !o.IsBusted)
            .GroupBy(o => o.Blueprint)
            .Select(g => (Blueprint: g.Key, Name: GameObjectFactory.NameOf(g.Key), Count: g.Sum(o => o.Count)))
            .OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
    }

    // 這種材料現在用得上幾個：能混的全部加起來，不能混的看最多的那一種
    public int Have(RecipeNeed need) => need.Mix ? need.Of.Sum(HaveOf) : need.Of.Max(HaveOf);

    // 做不了的原因，一個一句；做得了是空的
    public List<string> WhyNot(Recipe r) => WhyNot(r, AnvilNear, ThreatNear);

    // 整張清單要看時，鐵砧與敵人先看一次就好
    public List<string> WhyNot(Recipe r, bool anvil, bool threat)
    {
        var why = new List<string>();
        if (!Knows(r)) why.Add("還沒學會");
        if (r.Anvil && !anvil) why.Add("要站在鐵砧旁邊");
        if (r.Needs.Any(n => Have(n) < n.Count)) why.Add("材料不夠");
        if (threat) why.Add("附近有敵人");
        return why;
    }

    // 做一次；回傳有沒有做成
    public bool Craft(Recipe r)
    {
        if (PlayerDead) return false;
        if (WhyNot(r) is { Count: > 0 } why)
        {
            Log.Add($"不能做{r.Name}：{string.Join("、", why)}。");
            return false;
        }
        foreach (var need in r.Needs) UseUp(need);
        ClearBump();
        var names = new List<string>();
        for (var left = r.Count; left > 0;)
        {
            var made = GameObjectFactory.Create(r.Makes, rng);
            if (made.GetPart<Stacker>() is { } pile) pile.Count = left;
            left -= made.Count;
            names.Add(made.Name);
            Stow(made);
        }
        Log.Add($"你做好了{string.Join("、", names)}。");
        CheckQuestItems();
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
        Spend(ActionManager.ActionCost);
        return true;
    }

    // 扣掉材料：先用最多的那一種，一樣多照編號（v0.1.7 的 pickSpread）
    private void UseUp(RecipeNeed need)
    {
        var left = need.Count;
        foreach (var blueprint in need.Of.OrderByDescending(HaveOf).ToList())
            foreach (var pile in MaterialsOf(blueprint).ToList())
            {
                if (left == 0) return;
                var take = Math.Min(left, pile.Count);
                left -= take;
                if (take == pile.Count) Bag.Objects.Remove(pile);
                else pile.GetPart<Stacker>()!.Count -= take;
            }
    }

    // 學會一張；本來就會是 false
    public bool Learn(Recipe r) => !r.Basic && KnownRecipes.Add(r.Makes);
}
