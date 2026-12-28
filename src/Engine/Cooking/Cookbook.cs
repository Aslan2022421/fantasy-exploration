namespace FantasyExploration.Engine;

// 食譜書（R18）：一本 2～4 道菜，一頁一道。生出來時決定是哪幾道，決定後不變；翻到哪一頁就學會那一道（GameState.ReadCookPage），書留著。
// 價錢照 PLAN 是 50；食材沒有階級資料，每高一階加 10 先不做
public sealed class Cookbook : Part, IHandle<ObjectCreatedEvent>, IHandle<GetActionsEvent>
{
    public const string Read = "ReadCookbook";
    public const int MinDishes = 2, MaxDishes = 4;

    // 這一本有哪幾道（Dish.Id，用逗號分開；存檔存這個）
    public string Dishes { get; set; } = "";

    public List<string> Pages => Dishes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        if (Dishes == "")
            Dishes = string.Join(",", CookbookRecipes.Pick(e.Rng, MinDishes + e.Rng.Next(MaxDishes - MinDishes + 1)).Select(d => d.Id));
        Parent.GetPart<Render>()!.DisplayName = "食譜書";
        return true;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Read, 'R', "閱讀") { Default = 10 });
        return true;
    }
}
