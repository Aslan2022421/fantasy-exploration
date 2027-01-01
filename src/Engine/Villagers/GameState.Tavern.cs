namespace FantasyExploration.Engine;

// 村民去酒館：閒下來本來要隨便走走的那一次，酒館開著又有空椅子就改去坐下，跟老闆點一杯酒。
// 坐多久沒有另外訂：照坐椅子的規則，有別的事做、又想走走時才站起來
public sealed partial class GameState
{
    private const string ToDrink = "Drink";

    // 樓下有人醒著顧櫃台才算開著；老闆在就是老闆，不在是夜班的
    private static GameObject? OpenTavern(Zone zone) =>
        zone.Creatures.Where(o => VillageBuilder.IsInnStaff(o) && !o.IsDead && !o.IsCompanion && !o.HasEffect<AsleepEffect>()).MinBy(o => o.Blueprint == VillageBuilder.Innkeeper ? 0 : 1);

    // 換班：要去睡的把店裡的酒與錢交給另一個，不管那個人現在在哪一層
    private void HandOver(GameObject c)
    {
        if (!VillageBuilder.IsInnStaff(c) || c.Zone is not { } zone) return;
        var other = zone.Creatures.Concat(OtherFloor(zone)?.Creatures ?? Enumerable.Empty<GameObject>())
            .FirstOrDefault(o => o != c && VillageBuilder.IsInnStaff(o) && !o.IsDead && !o.IsCompanion);
        if (other == null) return;
        var bag = c.GetPart<Inventory>()!;
        foreach (var o in bag.Objects.Where(o => (o.HasTag(Restocker.StockTag) || o.HasTag("Currency")) && !o.IsImportant).ToList())
        {
            bag.Objects.Remove(o);
            other.GetPart<Inventory>()!.Add(o);
        }
    }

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

    // 到了椅子那一格：坐下，點一杯，老闆的貨就少一杯。每種至少留一杯給冒險者，跟村民買東西一樣；沒有酒就只是坐著
    private void SitAndDrink(GameObject c)
    {
        if (c.Zone!.ObjectsAt(c.X, c.Y).FirstOrDefault(o => o.HasPart<Chair>() && !o.IsBroken) is not { } chair) return;
        c.GetEffect<ProneEffect>()?.StandUpToWalk();
        c.ApplyEffect(new SittingEffect { ChairX = chair.X, ChairY = chair.Y });
        if (OpenTavern(c.Zone!) is not { } keeper) return;
        var drinks = keeper.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Mug>() && !o.IsImportant && o.Count > 1).ToList();
        if (drinks.Count == 0) return;
        var drink = drinks[rng.Next(drinks.Count)].Split(1);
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
