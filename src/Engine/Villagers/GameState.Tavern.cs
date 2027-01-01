namespace FantasyExploration.Engine;

// 村民去酒館：閒下來本來要隨便走走的那一次，酒館開著又有空椅子就改去坐下，跟老闆點一杯酒。
// 坐多久沒有另外訂：照坐椅子的規則，有別的事做、又想走走時才站起來
public sealed partial class GameState
{
    private const string ToDrink = "Drink";

    // 老闆醒著才算開著
    private static GameObject? OpenTavern(Zone zone) =>
        zone.Creatures.FirstOrDefault(o => o.Blueprint == VillageBuilder.Innkeeper && !o.IsDead && !o.HasEffect<AsleepEffect>());

    internal bool GoDrinking(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("Shopper") == null || c.IsTrader || c.HasEffect<SittingEffect>() || c.Zone is not { } zone || OpenTavern(zone) == null) return false;
        var now = (int)Actions.Turns;
        var seats = zone.AllObjects().Where(o => o.Blueprint == VillageBuilder.TavernChair && !o.IsBroken && zone.CanEnter(c, o.X, o.Y)
            && now - o.GetPart<Chair>()!.LastIdleUsed >= IdleReuse).ToList();
        if (seats.Count == 0) return false;
        var seat = seats[rng.Next(seats.Count)];
        seat.GetPart<Chair>()!.IdleUsed(now);
        Begin(c, brain, ToDrink, seat.X, seat.Y);
        return true;
    }

    // 到了椅子那一格：坐下，點一杯。
    // 簡化：桶裡有多少酒不算，村民喝的不從老闆要賣的貨裡扣；做了釀酒工坊再換
    private void SitAndDrink(GameObject c)
    {
        if (c.Zone!.ObjectsAt(c.X, c.Y).FirstOrDefault(o => o.HasPart<Chair>() && !o.IsBroken) is not { } chair) return;
        c.GetEffect<ProneEffect>()?.StandUpToWalk();
        c.ApplyEffect(new SittingEffect { ChairX = chair.X, ChairY = chair.Y });
        if (OpenTavern(c.Zone!) is not { } keeper) return;
        var drinks = keeper.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Mug>()).ToList();
        if (drinks.Count == 0) return;
        var drink = drinks[rng.Next(drinks.Count)];
        Pay(keeper, drink.ValueEach);
        if (c.Zone == Zone && Visible[c.X, c.Y]) Log.Add($"{c.Name}點了{drink.PlainName}。");
    }

    // 村民付錢：不到一枚也付一枚。
    // 簡化：村民的錢不另外記，直接多在店家身上；要做村民的收入時再換
    private static void Pay(GameObject seller, double price)
    {
        var coins = GameObjectFactory.Create("Coin");
        coins.GetPart<Stacker>()!.Count = Math.Max(1, (int)Math.Ceiling(price));
        seller.GetPart<Inventory>()!.Add(coins);
    }
}
