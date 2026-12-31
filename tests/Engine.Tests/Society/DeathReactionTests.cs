using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 看到村民死掉的反應（G8）：在場看得到的村民各說一句，配偶、戀人、朋友另有說法，最多三個人
public class DeathReactionTests
{
    public DeathReactionTests() => TestData.Load();

    private static GameState EmptyField(int seed = 5)
    {
        var g = new GameState(seed, openField: true) { UseLight = false };
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        return g;
    }

    private static void Put(GameState g, GameObject o, int x, int y)
    {
        g.Zone.Remove(o);
        g.Zone.Add(o, x, y);
    }

    private static List<string> Reactions(GameState g, int before) =>
        g.Log.Skip(before).Where(l => l.Contains("：「") && l.EndsWith("」")).ToList();

    [Fact]
    public void 看得到的村民會出聲_最多三個人_配偶優先說配偶的話()
    {
        var g = new GameState(5) { UseLight = false };
        var folk = g.Zone.Creatures.Where(o => o.HasPart<Talker>() && o.HasPart<Person>() && o.HasPart<Relations>()).ToList();
        var pair = folk.SelectMany(a => folk.Where(b => a.GetPart<Relations>()!.Spouse == b.Id.ToString()).Select(b => (a, b))).First();
        var others = folk.Where(o => o != pair.a && o != pair.b).Take(4).ToList();
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        Put(g, pair.a, 11, 12);
        Put(g, pair.b, 12, 12);
        for (var i = 0; i < others.Count; i++) Put(g, others[i], 9 + i, 11);
        TestData.Look(g);
        var before = g.Log.Count;
        Damage.Deal(pair.a, 999, g.Player);
        var said = Reactions(g, before);
        Assert.InRange(said.Count, 1, 3);
        var spouse = pair.b.GetPart<Person>()!;
        var dead = pair.a.GetPart<Person>()!;
        Assert.Contains($"{spouse.Name}：「{Speech.Say("death.spouse", spouse, ("dead", dead.Name))}」", said);
    }

    [Fact]
    public void 一般村民照脾氣說不同的話_不在場的不出聲()
    {
        var texts = new List<string>();
        foreach (var temper in new[] { Temper.Warm, Temper.Timid, Temper.Cool })
        {
            var g = EmptyField(6);
            var giver = new GameState(6);
            var pair = giver.Zone.Creatures.Where(o => o.HasPart<Talker>() && o.HasPart<Person>()).Take(2).ToList();
            var dead = pair[0];
            var speaker = pair[1];
            speaker.RemovePart(speaker.GetPart<Relations>()!);
            dead.RemovePart(dead.GetPart<Relations>()!);
            speaker.GetPart<Person>()!.Temper = temper;
            Put(g, dead, 11, 12);
            Put(g, speaker, 12, 12);
            TestData.Look(g);
            var before = g.Log.Count;
            Damage.Deal(dead, 999, g.Player);
            var said = Reactions(g, before);
            Assert.Single(said);
            texts.Add(said[0]);
        }
        Assert.Equal(3, texts.Distinct().Count());
    }
}
