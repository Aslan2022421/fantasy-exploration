using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 各國的歷史：三段照先後、提到的國家都真的有、不說出原因、問村民會記進日誌
public class NationHistoryTests
{
    public NationHistoryTests() => TestData.Load();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 一國三段_年份照先後_在古國滅亡之後_不說出原因()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var w = new ZoneManager(seed);
            var fallen = w.Ruins.Kingdoms.Max(k => k.Fallen);
            foreach (var c in w.Cards!.Nations)
            {
                var facts = w.History!.Of[c.Nation.Id];
                Assert.Equal(3, facts.Count);
                Assert.All(facts, f => Assert.True(f.Group == c.Nation.Name && f.Text.EndsWith('。') && !f.Text.Contains("。。") && !f.Text.Contains('{') && !f.Text.Contains("和的"), f.Text));
                Assert.True(fallen < facts[0].Year && facts[0].Year < facts[1].Year && facts[1].Year < facts[2].Year && facts[2].Year < Calendar.FirstYear);
                Assert.DoesNotContain(c.Cause.Text, facts[2].Text);
            }
            Assert.Equal(w.Facts.Count(), w.Facts.Select(f => f.Id).Distinct().Count());
        }
    }

    [Fact]
    public void 問村民這個國家的往事_記進日誌()
    {
        var g = new GameState(3);
        var who = g.Zone.Creatures.First(o => o.GetPart<Talker>() is { QuestGiver: false });
        var talk = new Conversation(g, who);
        talk.Options.First(o => o.Label == "你是哪裡人？").Do();
        var name = g.World.NationAt(g.Zone.WX, g.Zone.WY).Name;
        talk.Options.First(o => o.Label == $"{name}以前發生過什麼事？").Do();
        Assert.Contains(g.World.History!.Of[g.World.NationAt(g.Zone.WX, g.Zone.WY).Id][1].Told, talk.Text);
        Assert.DoesNotMatch(@"\d+ 年，", talk.Text);
        Assert.Contains(g.KnownHistory, h => h.Group == name);
    }
}
