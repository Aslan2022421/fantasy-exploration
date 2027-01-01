namespace FantasyExploration.Engine;

// 要用掉材料的工作（磨坊、釀酒工坊；Workplace.Uses）：先去村裡放材料的箱子拿，再去做，材料少了、成品才多出來；
// 做好的下次閒下來時送去店裡，店家拿來賣。材料不夠、店裡還有得賣、沒有空桶時不做
public sealed partial class GameState
{
    private const string ToFetch = "Fetch", ToDeliver = "Deliver";

    // 做好、還沒送到店裡的，標籤寫要送給哪一種人（藍圖名）
    internal const string ForShopTag = "ForShop";

    private static int Held(GameObject o, string blueprint) =>
        o.GetPart<Inventory>()?.Objects.Where(i => i.Blueprint == blueprint && !i.IsImportant).Sum(i => i.Count) ?? 0;

    // 村裡放著這種材料、最近的一個箱子
    private static GameObject? StoreOf(GameObject c, string material, int count) =>
        c.Zone!.AllObjects().Where(o => o.HasPart<Container>() && !o.IsBroken && o.Owner == c.GetPart<Brain>()!.Faction && Held(o, material) >= count).MinBy(o => Gap(c, o.X, o.Y));

    // 做好的送給誰；那種人不在是 null，做的人自己留著
    private static GameObject? ShopFor(Zone zone, string who) => who == VillageBuilder.Innkeeper ? OpenTavern(zone)
        : zone.Creatures.FirstOrDefault(o => o.Blueprint == who && !o.IsDead && !o.IsCompanion);

    private static bool CanWorkAt(GameObject c, Workplace work) =>
        !work.UsesUp || (HasRoom(c, work) && (Held(c, work.Uses) >= work.Needs || StoreOf(c, work.Uses, work.Needs) != null));

    // 成品還放得下嗎：村裡做的已經有幾份，店裡的加上路上的。
    // 裝桶的（DF 的 BREW_DRINK_FROM_PLANT：要一個空桶，桶子不會用掉）看村裡有沒有空桶，酒喝完桶就空了，所以還沒喝完的每一批佔一個；
    // 其他的跟採田一樣最多留 MostCarried 份。
    // 簡化：桶子不跟著酒搬去旅店，只算佔了幾個
    private static bool HasRoom(GameObject c, Workplace work)
    {
        var zone = c.Zone!;
        var made = ShopFor(zone, work.SellsTo) == null ? Held(c, work.Makes)
            : zone.Creatures.Where(o => !o.IsDead).SelectMany(o => o.GetPart<Inventory>()?.Objects ?? new())
                .Where(o => o.Blueprint == work.Makes && (o.HasTag(Restocker.LocalTag) || o.HasTag(ForShopTag))).Sum(o => o.Count);
        if (work.Fills.Length == 0) return made + work.Yield <= MostCarried;
        var barrels = zone.AllObjects().Count(o => o.Blueprint == work.Fills && !o.IsBroken && o.Owner == c.GetPart<Brain>()!.Faction && o.GetPart<Inventory>() is not { Objects.Count: > 0 });
        return barrels * work.Yield >= made + work.Yield;
    }

    // 走到那樣東西旁邊再做 errand；沒有空位是 false
    private bool BeginBeside(GameObject c, Brain brain, string errand, GameObject thing)
    {
        var spots = Neighbors(thing.X, thing.Y).Where(p => (p.x, p.y) == (c.X, c.Y) || (c.Zone!.CanEnter(c, p.x, p.y) && !c.Zone.ObjectsAt(p.x, p.y).Any(o => o.HasPart<Door>()))).ToList();
        if (spots.Count == 0) return false;
        var (x, y) = spots[rng.Next(spots.Count)];
        Begin(c, brain, errand, x, y);
        return true;
    }

    // 要做這個還缺材料：先去拿。材料夠了（或不用材料）是 false
    private bool GoFetch(GameObject c, Brain brain, Workplace work) =>
        work.UsesUp && Held(c, work.Uses) < work.Needs && StoreOf(c, work.Uses, work.Needs) is { } store && BeginBeside(c, brain, ToFetch, store);

    // 到了箱子旁邊：拿一次要用的份數，接著去做
    private void FetchBeside(GameObject c, Brain brain)
    {
        if (!Now.IsDay) return;
        var now = (int)Actions.Turns;
        var works = c.Zone!.AllObjects().Where(o => o.GetPart<Workplace>() is { UsesUp: true } w && !o.IsBroken && o.Owner == brain.Faction
            && now - w.LastIdleUsed >= IdleReuse && HasRoom(c, w)).OrderBy(o => Gap(c, o.X, o.Y)).ToList();
        foreach (var place in works)
        {
            var work = place.GetPart<Workplace>()!;
            if (Held(c, work.Uses) < work.Needs)
            {
                if (Neighbors(c.X, c.Y).SelectMany(p => c.Zone.ObjectsAt(p.x, p.y)).FirstOrDefault(o => o.HasPart<Container>() && !o.IsBroken && o.Owner == brain.Faction && Held(o, work.Uses) >= work.Needs) is not { } store) continue;
                foreach (var got in TakeOut(store, work.Uses, work.Needs)) c.GetPart<Inventory>()!.Add(got);
            }
            if (!BeginBeside(c, brain, ToWork, place)) continue;
            work.IdleUsed(now);
            return;
        }
    }

    private static List<GameObject> TakeOut(GameObject from, string blueprint, int count)
    {
        var (bag, taken) = (from.GetPart<Inventory>()!, new List<GameObject>());
        foreach (var o in bag.Objects.Where(o => o.Blueprint == blueprint && !o.IsImportant).ToList())
        {
            if (count <= 0) break;
            var part = o.Split(Math.Min(count, o.Count));
            if (part == o) bag.Objects.Remove(o);
            count -= part.Count;
            taken.Add(part);
        }
        return taken;
    }

    // 做出來：用掉材料，成品先帶在身上。材料不夠、放不下是 false
    private bool Produce(GameObject c, Workplace work)
    {
        if (!work.UsesUp)
        {
            if (work.Makes.Length > 0) Carry(c, work.Makes, 1, rng);
            return true;
        }
        if (Held(c, work.Uses) < work.Needs || !HasRoom(c, work)) return false;
        TakeOut(c, work.Uses, work.Needs);
        var made = GameObjectFactory.Create(work.Makes, rng);
        made.GetPart<Stacker>()!.Count = work.Yield;
        if (ShopFor(c.Zone!, work.SellsTo) != null) made.Tags[ForShopTag] = work.SellsTo;
        c.GetPart<Inventory>()!.Add(made);
        return true;
    }

    // 身上有做好的就送去店裡
    private bool GoDeliver(GameObject c, Brain brain) =>
        c.GetPart<Inventory>()!.Objects.FirstOrDefault(o => o.HasTag(ForShopTag)) is { } goods
        && ShopFor(c.Zone!, goods.Tags[ForShopTag]) is { } shop && BeginBeside(c, brain, ToDeliver, shop);

    private void DeliverBeside(GameObject c)
    {
        var bag = c.GetPart<Inventory>()!;
        foreach (var goods in bag.Objects.Where(o => o.HasTag(ForShopTag)).ToList())
        {
            if (ShopFor(c.Zone!, goods.Tags[ForShopTag]) is not { } shop || Gap(c, shop.X, shop.Y) > 1) continue;
            bag.Objects.Remove(goods);
            goods.Tags.Remove(ForShopTag);
            Restocker.TakeLocal(shop, goods);
        }
    }
}
