namespace FantasyExploration.Engine;

// 要用掉材料的工作（磨坊、釀酒工坊；Workplace.Uses）：先去村裡放材料的箱子拿，再去做，材料少了、成品才多出來；
// 做好的送去店裡，店家拿來賣；廚房要用的（麵粉做餅乾）先留一批在村裡的籃子。材料不夠、店裡還有得賣、沒有空桶時不做
public sealed partial class GameState
{
    private const string ToFetch = "Fetch", ToDeliver = "Deliver";

    // 做好、還沒送到店裡的，標籤寫要送給哪一種人（藍圖名）
    internal const string ForShopTag = "ForShop";

    // 標籤寫這個的是要留給廚房的，放進村裡的籃子
    private const string ForKitchen = "Kitchen";

    // 村裡有別的工作要用這種東西時，留給它的放在離它最近的籃子或糧箱，一次留它要用的份數；沒有人要用是 null。木桶要空著裝酒，不放
    private static (GameObject Box, int Batch)? Larder(GameObject c, string material)
    {
        var (zone, mine) = (c.Zone!, c.GetPart<Brain>()!.Faction);
        if (zone.AllObjects().FirstOrDefault(o => o.GetPart<Workplace>() is { UsesUp: true } w && w.Uses == material && !o.IsBroken) is not { } user) return null;
        var box = zone.AllObjects().Where(o => o.Blueprint is "Basket" or "GrainCrate" && !o.IsBroken && o.Owner == mine).MinBy(o => Gap(user, o.X, o.Y));
        return box == null ? null : (box, user.GetPart<Workplace>()!.Needs);
    }

    // 留給廚房的還不夠一批：箱子裡的加上正要送去的
    private static bool KitchenShort(GameObject c, string material) => Larder(c, material) is { } larder
        && c.Zone!.AllObjects().Where(o => o.HasPart<Container>() && !o.IsBroken && o.Owner == c.GetPart<Brain>()!.Faction).Sum(o => Held(o, material))
            + c.Zone.Creatures.Where(o => !o.IsDead).SelectMany(o => o.GetPart<Inventory>()?.Objects ?? new())
                .Where(o => o.Blueprint == material && o.Tags.GetValueOrDefault(ForShopTag) == ForKitchen).Sum(o => o.Count) < larder.Batch;

    // 這個人能在那裡工作：村子自己的，或大家都能用的灶
    private static bool MayUse(Brain brain, GameObject place, Workplace work) => place.Owner == brain.Faction || (place.Owner == "" && work.UsesUp);

    // 這一份要送去哪裡：店家，或留給廚房的籃子；沒有地方送是 null
    private static GameObject? GoalOf(GameObject c, GameObject goods) =>
        goods.Tags[ForShopTag] == ForKitchen ? Larder(c, goods.Blueprint)?.Box : ShopFor(c.Zone!, goods.Tags[ForShopTag]);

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
        if (work.Fills.Length == 0 && KitchenShort(c, work.Makes)) return true;
        var made = ShopFor(zone, work.SellsTo) == null ? Held(c, work.Makes)
            : zone.Creatures.Where(o => !o.IsDead).SelectMany(o => o.GetPart<Inventory>()?.Objects ?? new())
                .Where(o => o.Blueprint == work.Makes && (o.HasTag(Restocker.LocalTag) || o.Tags.GetValueOrDefault(ForShopTag) is { } to && to != ForKitchen)).Sum(o => o.Count);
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
        var works = c.Zone!.AllObjects().Where(o => o.GetPart<Workplace>() is { UsesUp: true } w && !o.IsBroken && MayUse(brain, o, w)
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
        var forKitchen = KitchenShort(c, work.Makes);
        TakeOut(c, work.Uses, work.Needs);
        var made = GameObjectFactory.Create(work.Makes, rng);
        made.GetPart<Stacker>()!.Count = work.Yield;
        if (forKitchen) made.Tags[ForShopTag] = ForKitchen;
        else if (ShopFor(c.Zone!, work.SellsTo) != null) made.Tags[ForShopTag] = work.SellsTo;
        c.GetPart<Inventory>()!.Add(made);
        return true;
    }

    // 身上有做好的就送去
    private bool GoDeliver(GameObject c, Brain brain) =>
        c.GetPart<Inventory>()!.Objects.FirstOrDefault(o => o.HasTag(ForShopTag)) is { } goods
        && GoalOf(c, goods) is { } shop && BeginBeside(c, brain, ToDeliver, shop);

    private void DeliverBeside(GameObject c)
    {
        var bag = c.GetPart<Inventory>()!;
        foreach (var goods in bag.Objects.Where(o => o.HasTag(ForShopTag)).ToList())
        {
            if (GoalOf(c, goods) is not { } to || Gap(c, to.X, to.Y) > 1) continue;
            bag.Objects.Remove(goods);
            goods.Tags.Remove(ForShopTag);
            if (to.IsCreature) Restocker.TakeLocal(to, goods);
            else to.GetPart<Inventory>()!.Add(goods);
        }
    }
}
