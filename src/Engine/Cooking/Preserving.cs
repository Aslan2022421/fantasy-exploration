namespace FantasyExploration.Engine;

// 能在灶台與鍋爐醃的食物（照 Qud 的 PreservableItem）：Result 是醃成哪一樣（藍圖名，空的不能醃），Number 是一份變幾份
public sealed class Preservable : Part
{
    public string Result { get; set; } = "";
    public int Number { get; set; } = 1;
}

// 灶台與鍋爐（照 Qud 的 Oven，兩種做的事一樣）：煮好的收進背包；把背包裡能醃的食物一次全部醃起來（Campfire.Preserve），重要的東西不動。不花時間，不用技能
public sealed class Oven : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    // CookWith 由畫面開視窗選材料，CookRecipe 由畫面開視窗選食譜（R18）
    public const string Cook = "Cook", CookWith = "CookWith", CookRecipe = "CookRecipe", Preserve = "Preserve", FixedMeal = "CookPreset";

    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.Player.HasPart<Fatigue>())
        {
            // R17：身上有材料才列選材料煮；照食譜煮不論學過沒有都列，選了才說還不會
            e.Add(new ObjectAction(Cook, 'C', "隨便煮一餐") { Use = true, Default = 10 });
            if (Cooking.IngredientsOf(e.Game).Count > 0) e.Add(new ObjectAction(CookWith, 'I', "選材料煮") { Use = true, Default = 20 });
            e.Add(new ObjectAction(CookRecipe, 'R', "照食譜煮") { Use = true, Default = 5 });
            // R19：固定菜色只在這裡，直接吃不用材料
            e.Add(new ObjectAction(FixedMeal, 'B', $"吃{CookbookRecipes.PresetName}") { Use = true, Default = 30 });
        }
        var fresh = FreshIn(e.Game);
        // 空白鍵開選單讓人挑（GameState.OpensMenu），預設值最高的一開始亮著
        e.Add(new ObjectAction(Preserve, 'P', "醃起來保存")
        {
            Use = true, Default = 40,
            Warning = fresh.Count == 0 || e.Game.ThreatNear ? "" : $"要把背包裡的{string.Join("、", fresh.Select(Turn))}嗎？",
        });
        return true;
    }

    private static List<GameObject> FreshIn(GameState game) => game.Bag.Objects.Where(o => o.GetPart<Preservable>() is { Result.Length: > 0 } && !o.IsImportant).ToList();
    private static string ResultOf(GameObject o) => o.GetPart<Preservable>()!.Result;
    private static int Amount(GameObject o) => o.GetPart<Preservable>()!.Number * o.Count;

    // 「野豬肉 x2 醃成 6 份野豬肉乾」
    private static string Turn(GameObject o) => $"{o.Name}{(o.Count > 1 ? " " : "")}醃成 {Amount(o)} 份{GameObjectFactory.NameOf(ResultOf(o))}";

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Cook) { Cooking.CookPlain(e.Game, Parent); return true; }
        if (e.Command == CookRecipe) { Cooking.TryCookRecipe(e.Game, Parent); return true; }
        if (e.Command == FixedMeal) { if (Cooking.EatPreset(e.Game, Parent)) e.Energy = ActionManager.ActionCost; return true; }
        if (e.Command != Preserve) return true;
        var game = e.Game;
        if (game.ThreatNear) { game.Log.Add("附近有敵人，不能醃東西。"); return true; }
        var fresh = FreshIn(game);
        if (fresh.Count == 0) { game.Log.Add("你身上沒有可以醃的食物。"); return true; }
        foreach (var o in fresh)
        {
            var made = GameObjectFactory.Create(ResultOf(o), game.Actions.Rng);
            made.GetPart<Stacker>()!.Count = Amount(o);
            game.Log.Add($"你把{Turn(o)}。");
            game.Bag.Objects.Remove(o);
            game.Stow(made);
        }
        return true;
    }
}
