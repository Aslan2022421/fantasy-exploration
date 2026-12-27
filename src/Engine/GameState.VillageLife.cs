namespace FantasyExploration.Engine;

// 村民沒事時做的事（照 Qud 的 Bored 問 IdleQueryEvent、Bed、Chair、AIShopper、GoOnAShoppingSpree；出處見 design/trades.md）：
// 晚上去空床睡、坐椅子、逛店；採田在 GameState.Farming。藍圖標籤 IdlesAround 的才會，有主人的床椅只給主人那一派
public sealed partial class GameState
{
    // 一張床、一張椅子這麼多回合內只給一個人
    public const int IdleReuse = 50;

    // 每次沒事做時：去逛店的機率、每張椅子去坐或站起來的機率（%）；店旁邊沒有空位時亂走幾步
    private const int ShopPercent = 25, SitPercent = 1, CrowdedStroll = 6;

    private const string ToBed = "Bed", ToChair = "Chair", ToShop = "Shop";

    // 生物自己走到某一格，會開門的就開門；走了一步是 true
    private bool WalkTo(GameObject c, int x, int y)
    {
        var (zone, opensDoors) = (c.Zone!, OpensDoors(c));
        bool HasKey(Door d) => !d.Locked || KeyFor(c, d) != null;
        if (Pathfinder.Toward(zone, c, x, y, opensDoors, HasKey) is not { } step) return false;
        var (tx, ty) = (c.X + step.dx, c.Y + step.dy);
        if (opensDoors && Pathfinder.OpenableDoorAt(zone, tx, ty, HasKey)) OpenDoorAt(zone, tx, ty, c);
        return CreatureStep(c, zone, tx, ty);
    }

    // 往要去的那一格走，到了就做；走不過去就算了
    private void KeepErrand(GameObject c, Brain brain)
    {
        var (errand, x, y) = (brain.Errand, brain.ErrandX, brain.ErrandY);
        if (errand == ToHarvest && Gap(c, x, y) <= 1)
        {
            brain.Errand = "";
            ReapAt(c, x, y);
            return;
        }
        if ((c.X, c.Y) != (x, y) && WalkTo(c, x, y)) return;
        brain.Errand = "";
        if ((c.X, c.Y) != (x, y)) return;
        var here = c.Zone!.ObjectsAt(x, y).ToList();
        if (errand == ToBed && here.Any(o => o.HasPart<Bed>() && !o.IsBroken))
        {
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
        (brain.Errand, brain.ErrandX, brain.ErrandY) = (errand, x, y);
        KeepErrand(c, brain);
    }

    // 床和椅子打散順序一樣一樣問，有事做就是 true
    private bool FindErrand(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("IdlesAround") == null) return false;
        var (zone, now) = (c.Zone!, (int)Actions.Turns);
        var sleepy = !Now.IsDay && c.BlueprintTag("NoSleep") == null;
        bool Mine(GameObject o) => o.Owner.Length == 0 || o.Owner == brain.Faction;
        bool Open(GameObject o) => (o.X, o.Y) == (c.X, c.Y) || zone.CanEnter(c, o.X, o.Y);
        var things = zone.AllObjects().Where(o => (o.HasPart<Bed>() || o.HasPart<Chair>()) && !o.IsBroken && Mine(o)).ToArray();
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
            if (rng.Next(100) >= SitPercent) continue;
            if (c.GetEffect<SittingEffect>() is { } sitting)
            {
                if (sitting.Seat != o) continue;
                c.RemoveEffect(sitting);
                return true;
            }
            var chair = o.GetPart<Chair>()!;
            var far = Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Y - c.Y));
            if (now - chair.LastIdleUsed < IdleReuse || !Open(o) || (far > 1 && rng.Next(1, 41) <= far)) continue;
            chair.LastIdleUsed = now;
            Begin(c, brain, ToChair, o.X, o.Y);
            return true;
        }
        return false;
    }

    // 逛店：走到最近一家開店的人旁邊。有名望的人與開店的人自己不逛（Qud 是有專名的不逛）
    private bool GoShopping(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("Shopper") == null || c.IsTrader || c.HasTag("Notable") || rng.Next(100) >= ShopPercent) return false;
        var zone = c.Zone!;
        var shop = zone.Creatures.Where(o => o.IsTrader && !o.IsDead).MinBy(o => Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Y - c.Y)));
        if (shop == null) return false;
        var spots = Neighbors(shop.X, shop.Y).Where(p => zone.CanEnter(c, p.x, p.y)).ToList();
        if (spots.Count == 0)
        {
            brain.StrollSteps = CrowdedStroll;
            Stroll(c, brain);
            return true;
        }
        var (x, y) = spots[rng.Next(spots.Count)];
        Begin(c, brain, ToShop, x, y);
        return true;
    }
}
