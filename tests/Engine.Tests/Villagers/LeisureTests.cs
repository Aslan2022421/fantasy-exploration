using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民有事才出門、做了就做一陣子（GameState.Leisure）
public class LeisureTests
{
    public LeisureTests() => TestData.Load();

    private static bool Chats(GameObject o) => o.HasEffect<ChattingEffect>();
    private static bool InTavern(GameObject o) => o.GetEffect<SittingEffect>()?.Seat?.Blueprint == VillageBuilder.TavernChair;
    private static bool Outside(GameState g, GameObject o) => !g.Zone.ObjectsAt(o.X, o.Y).Any(f => f.Blueprint == "WoodFloor");

    [Fact]
    public void 一天裡不隨便亂走_工作做久一點_傍晚多半在旅店_走完回家的路街上沒人()
    {
        var g = new GameState(4);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        List<GameObject> Folk() => g.Zone.Creatures.Where(o => o.Blueprint == "Villager" && !o.IsDead).ToList();
        var (longest, now, seated, chatting) = (0, new Dictionary<GameObject, (int Until, int Turns)>(), 0, 0);
        var lonely = new HashSet<GameObject>();
        while (g.Now.TurnOfDay < GameState.Bedtime)
        {
            g.Wait();
            foreach (var o in Folk())
            {
                var b = o.GetPart<Brain>()!;
                Assert.True(b.WanderX < 0 && b.StrollSteps == 0);
                // 做完一份馬上接下一份的分開算
                var (until, turns) = now.GetValueOrDefault(o);
                now[o] = (b.BusyUntil, !o.HasEffect<WorkingEffect>() ? 0 : until == b.BusyUntil ? turns + 1 : 1);
                longest = Math.Max(longest, now[o].Turns);
                // 聊天的一定坐在旅店，旁邊也有人坐著；旁邊的人這一回合才站起來的，下一回合就停
                var alone = Chats(o) && !(InTavern(o) && Folk().Any(p => p != o && InTavern(p) && Math.Max(Math.Abs(p.X - o.X), Math.Abs(p.Y - o.Y)) <= 2));
                Assert.False(alone && lonely.Contains(o));
                if (alone) lonely.Add(o); else lonely.Remove(o);
            }
            if (g.Now.TurnOfDay == 20 * Calendar.TurnsPerHour)
            {
                seated = Folk().Count(InTavern);
                chatting = Folk().Count(Chats);
                // 聊到一半存讀檔照樣聊
                Assert.Equal(chatting, ConditionTests.Reload(g).Zone.Creatures.Count(Chats));
            }
        }
        // 做完之後最多再停 10 回合才收拾
        Assert.InRange(longest, 2 * Calendar.TurnsPerHour, 5 * Calendar.TurnsPerHour + 10);
        Assert.True(seated >= 5, $"{seated}");
        Assert.True(chatting >= 2, $"{chatting}");
        // 最晚十點離開旅店，家在另一頭的要走完整張地圖
        for (var i = 0; i < Zone.Width; i++) g.Wait();
        Assert.DoesNotContain(Folk(), o => Outside(g, o));
    }

    [Fact]
    public void 旅店沒位子時_直接回家_不到廣場聊天()
    {
        var g = new GameState(4);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        foreach (var chair in g.Zone.AllObjects().Where(o => o.Blueprint == VillageBuilder.TavernChair).ToList()) g.Zone.Remove(chair);
        g.Actions.PassAlone(g.Player, g.Now.TurnsUntilNight, ActionManager.ActionCost);
        while (g.Now.TurnOfDay < 21 * Calendar.TurnsPerHour) g.Wait();
        Assert.All(g.Zone.Creatures.Where(o => o.Blueprint == "Villager"), o =>
        {
            Assert.False(Outside(g, o), $"{o.X},{o.Y}");
            Assert.False(Chats(o));
        });
    }

    [Fact]
    public void 白天回家坐下的人_之後還會再出門()
    {
        var g = new GameState(4);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        var chair = g.Zone.AllObjects().First(o => o.Blueprint == "Chair");
        var who = g.Zone.Creatures.First(o => o.Blueprint == "Villager");
        g.Zone.TryMove(who, chair.X, chair.Y);
        who.ApplyEffect(new SittingEffect { ChairX = chair.X, ChairY = chair.Y });
        for (var i = 0; i < 300 && !who.HasEffect<WorkingEffect>() && !InTavern(who); i++) g.Wait();
        Assert.True(g.Now.IsDay);
        Assert.True(who.HasEffect<WorkingEffect>() || InTavern(who));
    }
}
