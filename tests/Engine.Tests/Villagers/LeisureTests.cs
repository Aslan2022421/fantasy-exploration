using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民有事才出門、做了就做一陣子（GameState.Leisure）
public class LeisureTests
{
    public LeisureTests() => TestData.Load();

    private static bool Chats(GameObject o) => o.GetEffect<WorkingEffect>()?.Does == "聊天";
    private static bool Outside(GameState g, GameObject o) => !g.Zone.ObjectsAt(o.X, o.Y).Any(f => f.Blueprint == "WoodFloor");

    [Fact]
    public void 一天裡不隨便亂走_工作做久一點_傍晚多半在旅店_走完回家的路街上沒人()
    {
        var g = new GameState(4);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        List<GameObject> Folk() => g.Zone.Creatures.Where(o => o.Blueprint == "Villager" && !o.IsDead).ToList();
        var (longest, now, seated) = (0, new Dictionary<GameObject, (int Until, int Turns)>(), 0);
        while (g.Now.TurnOfDay < GameState.Bedtime)
        {
            g.Wait();
            foreach (var o in Folk())
            {
                var b = o.GetPart<Brain>()!;
                Assert.True(b.WanderX < 0 && b.StrollSteps == 0);
                // 做完一份馬上接下一份的分開算
                var (until, turns) = now.GetValueOrDefault(o);
                now[o] = (b.BusyUntil, !o.HasEffect<WorkingEffect>() || Chats(o) ? 0 : until == b.BusyUntil ? turns + 1 : 1);
                longest = Math.Max(longest, now[o].Turns);
                if (g.Now.IsDay) Assert.False(Chats(o));
            }
            if (g.Now.TurnOfDay == 20 * Calendar.TurnsPerHour)
            {
                seated = Folk().Count(o => o.GetEffect<SittingEffect>()?.Seat?.Blueprint == VillageBuilder.TavernChair);
            }
        }
        // 做完之後最多再停 10 回合才收拾
        Assert.InRange(longest, 2 * Calendar.TurnsPerHour, 5 * Calendar.TurnsPerHour + 10);
        Assert.True(seated >= 5, $"{seated}");
        // 最晚快十點才離開旅店，家在另一頭的要走完整張地圖
        for (var i = 0; i < Zone.Width; i++) g.Wait();
        Assert.DoesNotContain(Folk(), o => Outside(g, o));
    }

    [Fact]
    public void 旅店沒位子時_到廣場兩個兩個聊天_存讀檔照樣聊()
    {
        var g = new GameState(4);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        foreach (var chair in g.Zone.AllObjects().Where(o => o.Blueprint == VillageBuilder.TavernChair).ToList()) g.Zone.Remove(chair);
        g.Actions.PassAlone(g.Player, g.Now.TurnsUntilNight, ActionManager.ActionCost);
        List<GameObject> Talking() => g.Zone.Creatures.Where(Chats).ToList();
        while (g.Now.TurnOfDay < 20 * Calendar.TurnsPerHour) g.Wait();
        var pairs = Talking();
        Assert.True(pairs.Count >= 4, $"{pairs.Count}");
        Assert.All(pairs, o =>
        {
            Assert.True(Outside(g, o));
            Assert.Contains(pairs, p => p != o && Math.Max(Math.Abs(p.X - o.X), Math.Abs(p.Y - o.Y)) <= 1);
        });
        var busy = pairs.Select(o => o.GetPart<Brain>()!.BusyUntil).Order().ToList();
        g = ConditionTests.Reload(g);
        Assert.Equal(busy, Talking().Select(o => o.GetPart<Brain>()!.BusyUntil).Order());
    }
}
