namespace FantasyExploration.Engine;

// 村民去酒館：閒下來時，酒館開著又有空椅子就去坐下，跟老闆點一杯酒。白天坐一兩個小時，傍晚坐到快睡覺（GameState.Leisure）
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
        // 快睡覺時不再去
        if (!IsVillager(c) || IsEvening(brain) && Now.TurnOfDay >= Bedtime - LeaveEarly || c.Zone is not { } zone || OpenTavern(zone) == null) return false;
        // 有人坐著、有人正要去的不算。不照別的椅子隔 50 回合：半路讓人擋住而放棄的那一張會空著沒人坐
        var taken = zone.Creatures.Select(o => o.GetPart<Brain>()).OfType<Brain>().Where(b => b.Errand == ToDrink).Select(b => (b.ErrandX, b.ErrandY)).ToHashSet();
        var seats = zone.AllObjects().Where(o => o.Blueprint == VillageBuilder.TavernChair && !o.IsBroken && zone.CanEnter(c, o.X, o.Y) && !taken.Contains((o.X, o.Y))).ToList();
        if (seats.Count == 0) return false;
        var seat = seats[rng.Next(seats.Count)];
        seat.GetPart<Chair>()!.IdleUsed((int)Actions.Turns);
        Begin(c, brain, ToDrink, seat.X, seat.Y);
        return true;
    }

    // 到了椅子那一格：坐下，點一杯。自己釀酒的村子，老闆的貨就少一杯，每種留一杯給冒險者，只剩一杯就坐著不點（使用者定）；
    // 沒有釀酒工坊的不扣，老闆的酒是外面買來的，等補貨
    private void SitAndDrink(GameObject c, Brain brain)
    {
        if (c.Zone!.ObjectsAt(c.X, c.Y).FirstOrDefault(o => o.HasPart<Chair>() && !o.IsBroken) is not { } chair) return;
        c.GetEffect<ProneEffect>()?.StandUpToWalk();
        c.ApplyEffect(new SittingEffect { ChairX = chair.X, ChairY = chair.Y });
        brain.KeepBusy(BusyTill(DrinkTurns, DrinkSpread));
        if (OpenTavern(c.Zone!) is not { } keeper) return;
        var brews = c.Zone!.AllObjects().Any(o => o.GetPart<Workplace>() is { Fills.Length: > 0 });
        var drinks = keeper.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Mug>() && !o.IsImportant && (!brews || o.Count > 1)).ToList();
        if (drinks.Count == 0) return;
        var drink = drinks[rng.Next(drinks.Count)];
        if (brews) drink = drink.Split(1);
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
