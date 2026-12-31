using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 哥布林的委託：都在郊外，不是偷了東西就是來偵查地形；附近有巢穴才有，解決後隔 30 天
public class GoblinErrandTests
{
    public GoblinErrandTests() => TestData.Load();

    private static bool IsTheft(Quest q) => q.Kind == QuestKind.Fetch;
    private static bool IsScouting(Quest q) => q is { Kind: QuestKind.Slay, Story: Quest.Scouting };

    // 找一個剛好有人託這種事的村子，冒險者就在那裡
    private static (GameState g, Quest q) Offered(Func<Quest, bool> wanted)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Where(v => g.World.Lairs.All.Any(l => l.Owner == "Goblin" && Math.Max(Math.Abs(l.WX - v.x), Math.Abs(l.WY - v.y)) <= 4)).ToList())
            {
                g.GoTo(v.x, v.y);
                if (g.OfferQuest(wanted) is { } q) return (g, q);
            }
        }
        throw new InvalidOperationException("找不到託這種事的村子");
    }

    private static Zone Hunted(GameState g, Quest q)
    {
        var at = q.HuntZone.Split('.').Select(int.Parse).ToArray();
        return g.World.GetZone(at[0], at[1], at[2]);
    }

    private static List<GameObject> Pack(GameState g, Quest q) => Hunted(g, q).Creatures.Where(o => o.Tags.GetValueOrDefault(GameState.IntruderTag) == q.Id.ToString()).ToList();


    private static Conversation Pick(Conversation c, string id, params (string, string)[] with)
    {
        c.Options.Single(o => o.Label == Speech.Say(id, null, with)).Do();
        return c;
    }

    // 走進那一區撿起來
    private static void Fetch(GameState g, Quest q)
    {
        var there = Hunted(g, q);
        var item = there.AllObjects().Single(o => o.Tags.GetValueOrDefault("Quest") == q.Id.ToString());
        Assert.Equal(q.TargetName, item.Name);
        g.GoTo(there.WX, there.WY);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, item.X, item.Y);
        g.PickUp(item);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 哥布林的事都在地表的郊外_沒有巢穴就不託()
    {
        var (theft, scouting) = (0, 0);
        for (var seed = 1; seed <= 6; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                for (var i = 0; i < 6; i++)
                {
                    var q = g.OfferQuest(o => IsTheft(o) || IsScouting(o));
                    if (q != null)
                    {
                        if (IsTheft(q)) theft++; else scouting++;
                        // 偷東西的由失主開口，偵查的由村長
                        Assert.Equal(IsTheft(q) ? "Villager" : "VillageElder", g.GiverOf(q)!.Blueprint);
                        Assert.Contains("Goblin", g.IntrudersNear());
                        var there = q.HuntZone.Split('.').Select(int.Parse).ToArray();
                        Assert.Equal(Zone.SurfaceZ, there[2]);
                        Assert.Equal(v, g.World.SettlementAt(there[0], there[1])!.Home);
                        if (g.World.SettlementAt(v.x, v.y)!.Zones.Count < 9) Assert.Null(g.World.HomeOf(there[0], there[1]));
                        Assert.DoesNotContain("洞", q.Text + q.Place + q.Title);
                        Assert.Contains(q.Place, q.Text);
                    }
                    // 哥布林單純跑進來的那一種不再有
                    Assert.DoesNotContain(g.OffersHere, o => o is { Kind: QuestKind.Slay, Target: "Goblin", Story: "" });
                    g.Offers.Clear();
                    g.Quests.Add(new Quest { GiverZone = g.Zone.Id, TurnedIn = true });
                }
            }
        }
        Assert.True(theft > 5 && scouting > 5, $"{theft}、{scouting}");
        Assert.InRange(theft / (double)(theft + scouting), 0.3, 0.7);
    }

    [Theory]
    [InlineData("冒險者")]
    [InlineData("村民")]
    [InlineData("流血")]
    public void 偷東西_誰打倒的都會掉出來_撿回去交得了(string who)
    {
        var (g, q) = Offered(IsTheft);
        var home = (g.Zone.WX, g.Zone.WY);
        var talk = Pick(new Conversation(g, g.GiverOf(q)!), "you.help");
        Assert.Contains(q.TargetName, talk.Text);
        Assert.Contains(q.Place, talk.Text);
        Assert.DoesNotMatch("[{}洞]", talk.Text);
        Pick(talk, "you.accept");
        // 讀檔之後照樣做得完
        g = ConditionTests.Reload(g);
        q = g.CurrentQuest!;
        var pack = Pack(g, q);
        Assert.Equal(q.Thieves, pack.Count);
        Assert.Single(pack, o => o.GetPart<Inventory>()!.Objects.Any(i => i.Tags.GetValueOrDefault("Quest") == q.Id.ToString()));
        var killer = who == "冒險者" ? g.Player : who == "村民" ? g.Zone.Creatures.First(o => o.Blueprint == "Villager") : null;
        foreach (var o in pack) Damage.Deal(o, 1000, killer);
        Assert.False(q.Ready);
        Fetch(g, q);
        Assert.True(q.Ready);
        g.GoTo(home.WX, home.WY);
        talk = new Conversation(g, g.GiverOf(q)!);
        Assert.Equal(TalkAct.Reward, talk.Options[0].Act);
        Assert.NotEqual("", g.TurnInQuest(q));
        Assert.DoesNotContain(g.Bag.Objects, o => o.HasTag("Quest"));
        Assert.Contains(g.Chronicle(), e => e.Text.EndsWith($"找回了{q.TargetName}。"));
        CoolsDown(g);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 偵查地形_處理掉就能回報(bool mine)
    {
        var (g, q) = Offered(IsScouting);
        var talk = Pick(new Conversation(g, g.GiverOf(q)!), "you.help");
        Assert.Contains(q.Place, talk.Text);
        Assert.DoesNotMatch("[{}洞]", talk.Text);
        Pick(talk, "you.accept");
        g = ConditionTests.Reload(g);
        q = g.CurrentQuest!;
        var pack = Pack(g, q);
        Assert.Equal(q.Need, pack.Count);
        var killer = mine ? g.Player : g.Zone.Creatures.First(o => o.Blueprint == "Villager");
        foreach (var o in pack) Damage.Deal(o, 1000, killer);
        Assert.True(q.Ready);
        talk = Pick(new Conversation(g, g.GiverOf(q)!), "you.done.scout", ("foe", q.TargetName));
        Assert.Equal(Speech.Raw("done.scout").Single(), talk.Text);
        Assert.NotEqual("", g.TurnInQuest(q));
        CoolsDown(g);
    }

    // 解決後三十天內狼與哥布林都不會再有，剛好滿三十天才有
    private static void CoolsDown(GameState g)
    {
        Assert.Empty(g.IntrudersNear());
        var deed = g.Deeds.Last(d => d.Kind is DeedKind.Slay or DeedKind.Fetch);
        deed.Turn -= GameState.IntruderDays * Calendar.TurnsPerDay - 1;
        Assert.Empty(g.IntrudersNear());
        deed.Turn -= 1;
        Assert.Contains("Goblin", g.IntrudersNear());
    }

    // 同伴接任務時的感想，每一種任務、每一種脾氣都有
    [Fact]
    public void 同伴的感想每一種都有()
    {
        foreach (var word in new[] { "slay", "scout", "fetch", "site" })
        {
            Assert.Equal(3, Speech.Raw($"mate.quest.{word}").Count());
            Assert.All(Speech.Raw($"mate.quest.{word}"), t => Assert.DoesNotContain("洞", t));
        }
    }
}
