namespace FantasyExploration.Engine;

// 村民沒事時做的事（照 Qud 的 Bored 問 IdleQueryEvent、Bed、Chair、AIShopper、GoOnAShoppingSpree；出處見 design/trades.md）：
// 晚上去空床睡、坐椅子、去店裡買東西；採田在 GameState.Farming。藍圖標籤 IdlesAround 的才會，有主人的床椅只給主人那一派
public sealed partial class GameState
{
    // 一張床、一張椅子這麼多回合內只給一個人
    public const int IdleReuse = 50;

    // 每次沒事做時：今天還沒買東西的，去店裡的機率、每張椅子去坐或站起來的機率（%）
    private const int ShopPercent = 25, SitPercent = 1;

    private const string ToBed = "Bed", ToChair = "Chair", ToShop = "Shop";

    // 生物自己走到某一格，會開門的就開門；走了一步是 true
    internal bool WalkTo(GameObject c, int x, int y)
    {
        var (zone, opensDoors) = (c.Zone!, OpensDoors(c));
        bool HasKey(Door d) => !d.Locked || KeyFor(c, d) != null;
        if (Pathfinder.Toward(zone, c, x, y, opensDoors, HasKey) is not { } step) return false;
        var (tx, ty) = (c.X + step.dx, c.Y + step.dy);
        if (opensDoors && Pathfinder.OpenableDoorAt(zone, tx, ty, HasKey)) OpenDoorAt(zone, tx, ty, c);
        return CreatureStep(c, zone, tx, ty);
    }

    // 往要去的那一格走，到了就做；走不過去就算了
    internal void KeepErrand(GameObject c, Brain brain)
    {
        var (errand, x, y) = (brain.Errand, brain.ErrandX, brain.ErrandY);
        if (errand == ToHarvest && Gap(c, x, y) <= 1)
        {
            brain.EndErrand();
            ReapAt(c, x, y);
            return;
        }
        if (errand == ToMine && OreGone(c, brain)) return;
        if ((c.X, c.Y) != (x, y) && WalkTo(c, x, y)) return;
        brain.EndErrand();
        if ((c.X, c.Y) != (x, y)) return;
        if (errand == ToShop) { BuyBeside(c, brain); return; }
        if (errand == ToDrink) { SitAndDrink(c, brain); return; }
        if (errand == ToWork) { WorkBeside(c, brain); return; }
        if (errand == ToMine) { MineBeside(c, brain); return; }
        if (errand == ToFetch) { FetchBeside(c, brain); return; }
        if (errand == ToDeliver) { DeliverBeside(c); return; }
        if (errand == ToStairs) { ClimbHere(c); return; }
        var here = c.Zone!.ObjectsAt(x, y).ToList();
        if (errand == ToBed && here.Any(o => o.HasPart<Bed>() && !o.IsBroken))
        {
            if ((x, y) == (brain.BedX, brain.BedY)) { LieDown(c, brain); return; }
            c.GetEffect<SittingEffect>()?.StandUp();
            c.ApplyEffect(new AsleepEffect { Voluntary = true, Duration = Bed.Lengths[rng.Next(Bed.Lengths.Length)], OnBed = true, BedX = x, BedY = y });
        }
        else if (errand == ToChair && here.Any(o => o.HasPart<Chair>() && !o.IsBroken))
        {
            c.GetEffect<ProneEffect>()?.StandUpToWalk();
            c.ApplyEffect(new SittingEffect { ChairX = x, ChairY = y });
        }
    }

    private void Begin(GameObject c, Brain brain, string errand, int x, int y)
    {
        brain.SetErrand(errand, x, y);
        KeepErrand(c, brain);
    }

    // 床和椅子打散順序一樣一樣問，有事做就是 true
    internal bool FindErrand(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("IdlesAround") == null) return false;
        var (zone, now) = (c.Zone!, (int)Actions.Turns);
        // 有自己的床的在 GameState.Nights
        var sleepy = brain.BedX < 0 && !Now.IsDay && c.BlueprintTag("NoSleep") == null;
        bool Mine(GameObject o) => o.Owner.Length == 0 || o.Owner == brain.Faction;
        // 旅店的床給客人，兵營的床給衛兵，衛兵也只睡那裡
        bool Beds(GameObject o) => o.HasPart<Bed>() && o.Blueprint != VillageBuilder.InnBed && !o.HasTag(VillageBuilder.TakenBed) && (o.Blueprint == WorkHouses.GuardBed) == (c.Blueprint == WorkHouses.Guard);
        bool Open(GameObject o) => (o.X, o.Y) == (c.X, c.Y) || zone.CanEnter(c, o.X, o.Y);
        var things = zone.AllObjects().Where(o => (Beds(o) || o.HasPart<Chair>()) && !o.IsBroken && Mine(o)).ToArray();
        rng.Shuffle(things);
        foreach (var o in things)
        {
            if (o.GetPart<Bed>() is { } bed)
            {
                if (!sleepy || o.HasTag("DroppedByPlayer") || !Open(o) || now - bed.LastIdleUsed < IdleReuse) continue;
                bed.LastIdleUsed = now;
                Begin(c, brain, ToBed, o.X, o.Y);
                return true;
            }
            // 住在村裡的人只在回家時坐自己家的椅子（GoHome）
            if (brain.Wanders && brain.BedX >= 0) continue;
            if (rng.Next(100) >= SitPercent) continue;
            if (c.GetEffect<SittingEffect>() is { } sitting)
            {
                if (sitting.Seat != o) continue;
                c.RemoveEffect(sitting);
                return true;
            }
            // 守著一個地方的人只坐附近的，不然一坐下又走回去
            if (!brain.Wanders && Math.Max(Math.Abs(o.X - brain.HomeX), Math.Abs(o.Y - brain.HomeY)) > AtHome) continue;
            // 開店的人不佔酒館客人的位子
            if (c.IsTrader && o.Blueprint == VillageBuilder.TavernChair) continue;
            var chair = o.GetPart<Chair>()!;
            var far = Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Y - c.Y));
            if (now - chair.LastIdleUsed < IdleReuse || !Open(o) || (far > 1 && rng.Next(1, 41) <= far)) continue;
            chair.IdleUsed(now);
            Begin(c, brain, ToChair, o.X, o.Y);
            return true;
        }
        return false;
    }

    // 買東西：一天一次，走到最近一家有貨可買的店，到了就買。有名望的人與開店的人自己不買
    internal bool GoShopping(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("Shopper") == null || c.IsTrader || c.HasTag("Notable") || brain.ShopDay == Today || IsEvening(brain) || rng.Next(100) >= ShopPercent) return false;
        var zone = c.Zone!;
        var shop = zone.Creatures.Where(o => ForSale(o).Count > 0).MinBy(o => Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Y - c.Y)));
        if (shop == null) return false;
        var spots = Neighbors(shop.X, shop.Y).Where(p => (p.x, p.y) == (c.X, c.Y) || zone.CanEnter(c, p.x, p.y)).ToList();
        // 店旁邊沒有空位就晚點再來
        if (spots.Count == 0) return false;
        var (x, y) = spots[rng.Next(spots.Count)];
        Begin(c, brain, ToShop, x, y);
        return true;
    }

    private int Today => (int)(Now.Ticks / Calendar.TurnsPerDay);

    // 村民會跟他買的：補貨補來的日常的貨，同一樣有好幾份才買，至少留一份給冒險者
    private static List<GameObject> ForSale(GameObject shop) => shop.IsTrader && !shop.IsDead && !shop.HasEffect<AsleepEffect>() && shop.GetPart<Inventory>() is { } bag
        ? bag.Objects.Where(o => o.HasTag(Restocker.StockTag) && o.HasTag(EverydayTag) && !o.IsImportant && o.Count > 1).ToList() : new();

    // 跟旁邊開店的人買一份，照原價。上次買的到這時已經用掉了
    private void BuyBeside(GameObject c, Brain brain)
    {
        var goods = Neighbors(c.X, c.Y).Select(p => c.Zone!.CreatureAt(p.x, p.y)).OfType<GameObject>()
            .SelectMany(shop => ForSale(shop).Select(item => (shop, item))).ToList();
        if (goods.Count == 0 || c.GetPart<Inventory>() is not { } bag) return;
        var (seller, thing) = goods[rng.Next(goods.Count)];
        brain.Shopped(Today);
        bag.Objects.RemoveAll(o => o.HasTag(BoughtTag));
        var bought = thing.Split(1);
        bought.Tags.Remove(Restocker.StockTag);
        bought.Tags.Remove(Restocker.LocalTag);
        bought.Tags[BoughtTag] = "1";
        bag.Add(bought);
        Pay(seller, bought.ValueEach);
        if (c.Zone == Zone && Visible[c.X, c.Y]) Log.Add($"{c.Name}跟{seller.Name}買了{bought.BaseName}。");
    }

    private const string BoughtTag = "Bought";
}
