using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 市集叫賣（G9）：攤商偶爾喊攤上有的東西，附近才聽得到，不一直喊
public class HawkerTests
{
    public HawkerTests() => TestData.Load();

    private static (GameState Game, GameObject Trader) Market(int seed = 1)
    {
        var g = new GameState(seed) { UseLight = false };
        var market = g.World.Villages.Select(v => g.World.SettlementAt(v.x, v.y)!).First(s => s.Market != null).Market!.Value;
        g.GoTo(market.x, market.y);
        var trader = g.Zone.Creatures.First(o => o.HasPart<Hawker>() && o.GetPart<Inventory>()!.Objects.Any(i => !i.HasTag("Currency")));
        foreach (var h in g.Zone.Creatures.Select(o => o.GetPart<Hawker>()).OfType<Hawker>()) h.NextTurn = 999999;
        var spot = GameState.Neighbors(trader.X, trader.Y).First(p => g.Zone.CanEnter(g.Player, p.x, p.y));
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, spot.x, spot.y);
        TestData.Look(g);
        return (g, trader);
    }

    private static bool WaitFor(GameState g, Func<bool> ok, int turns = 60)
    {
        for (var i = 0; i < turns; i++)
        {
            if (ok()) return true;
            g.Wait();
        }
        return ok();
    }

    [Fact]
    public void 攤商喊攤上有的東西_喊完要等一段時間才會再喊()
    {
        var (g, trader) = Market();
        var hawker = trader.GetPart<Hawker>()!;
        hawker.NextTurn = 0;
        Assert.True(WaitFor(g, () => g.Log.Any(l => l.StartsWith(trader.Name + "：「") && l.Contains(trader.GetPart<Inventory>()!.Objects.First(i => !i.HasTag("Currency")).Name))));
        Assert.True(hawker.NextTurn >= Hawker.MinGap && hawker.NextTurn <= (int)g.Actions.Turns + Hawker.MaxGap);
        var count = g.Log.Count(l => l.StartsWith(trader.Name + "：「"));
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal(count, g.Log.Count(l => l.StartsWith(trader.Name + "：「")));
    }

    [Fact]
    public void 攤上沒貨就不喊_離太遠也聽不到()
    {
        var (g, trader) = Market(2);
        var bag = trader.GetPart<Inventory>()!;
        var saved = bag.Objects.Where(o => !o.HasTag("Currency")).ToList();
        bag.Objects.RemoveAll(o => !o.HasTag("Currency"));
        var hawker = trader.GetPart<Hawker>()!;
        hawker.NextTurn = 0;
        for (var i = 0; i < 15; i++) g.Wait();
        Assert.DoesNotContain(g.Log, l => l.StartsWith(trader.Name + "：「"));
        foreach (var o in saved) bag.Add(o);
        // 把冒險者搬到遠處，時間到了也不喊
        g.Zone.Remove(g.Player);
        (int x, int y) far = (0, 0);
        foreach (var (x, y) in from y in Enumerable.Range(0, Zone.Height) from x in Enumerable.Range(0, Zone.Width)
            where g.Zone.CanEnter(g.Player, x, y) && Math.Max(Math.Abs(x - trader.X), Math.Abs(y - trader.Y)) > Hawker.HearRadius
            select (x, y)) { far = (x, y); break; }
        g.Zone.Add(g.Player, far.x, far.y);
        hawker.NextTurn = 0;
        for (var i = 0; i < 15; i++) g.Wait();
        Assert.DoesNotContain(g.Log, l => l.StartsWith(trader.Name + "：「"));
    }
}
