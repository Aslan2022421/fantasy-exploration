namespace FantasyExploration.Engine;

// 市集攤商叫賣（G9）：時間到了、冒險者在附近、攤上真的有東西，就喊一聲其中一樣
public sealed partial class GameState
{
    internal bool TryHawker(GameObject c)
    {
        if (c.GetPart<Hawker>() is not { } hawker || c.Zone != Zone) return false;
        var now = (int)Actions.Turns;
        if (hawker.NextTurn < 0)
        {
            hawker.NextTurn = now + rng.Next(Hawker.MinGap, Hawker.MaxGap + 1);
            return false;
        }
        if (now < hawker.NextTurn) return false;
        if (Math.Max(Math.Abs(c.X - Player.X), Math.Abs(c.Y - Player.Y)) > Hawker.HearRadius) return false;
        // 只喊補貨補來要賣的，不喊身上自己帶的
        var things = c.GetPart<Inventory>()?.Objects.Where(o => o.HasTag(Restocker.StockTag) && !o.HasTag("Currency")).ToList();
        if (things == null || things.Count == 0) return false;
        var thing = things[rng.Next(things.Count)];
        // 吃的一半的時候喊新鮮；名字不帶數量、水量這些
        var cry = thing.HasPart<Food>() && rng.Next(2) == 0 ? "cry.fresh" : "cry";
        Log.Add($"{c.Name}：「{Speech.Say(cry, c.GetPart<Person>(), ("thing", thing.FullName))}」");
        hawker.NextTurn = now + rng.Next(Hawker.MinGap, Hawker.MaxGap + 1);
        return true;
    }
}
