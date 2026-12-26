using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民的關係（G7）：配偶、戀人、朋友、對頭兩邊互相，家人搬去真的村子；對話問家人、查看看得到
public class RelationsTests
{
    public RelationsTests() => TestData.Load();

    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.HasPart<Talker>()).ToList();
    private static string You(string id, params (string, string)[] with) => Speech.Say(id, null, with);

    [Fact]
    public void 一村有四種關係_兩邊互相_家人搬去真的村子()
    {
        for (var seed = 0; seed < 6; seed++)
        {
            var g = new GameState(seed);
            var people = Folk(g);
            var byId = people.ToDictionary(o => o.Id);
            var kinds = new Dictionary<string, int> { ["Spouse"] = 0, ["Lover"] = 0, ["Friend"] = 0, ["Rival"] = 0 };
            foreach (var o in people)
            {
                var r = o.GetPart<Relations>()!;
                foreach (var (kind, id) in new[] { ("Spouse", r.Spouse), ("Lover", r.Lover), ("Friend", r.Friend), ("Rival", r.Rival) })
                {
                    if (id.Length == 0) continue;
                    kinds[kind]++;
                    var other = byId[int.Parse(id)].GetPart<Relations>()!;
                    var back = kind switch { "Spouse" => other.Spouse, "Lover" => other.Lover, "Friend" => other.Friend, _ => other.Rival };
                    Assert.Equal(o.Id.ToString(), back);
                }
                if (r.KinName.Length > 0)
                {
                    Assert.Contains((r.KinX, r.KinY), g.World.Villages);
                    Assert.NotEqual((g.Zone.WX, g.Zone.WY), (r.KinX, r.KinY));
                }
            }
            Assert.All(kinds.Values, n => Assert.True(n > 0));
        }
    }

    [Fact]
    public void 問家人講得出名字與在哪_聊過天才有關係可看()
    {
        var g = new GameState(4);
        var who = Folk(g).First(o => Relations.Of(g, o).Count > 0);
        Assert.False(who.GetPart<Person>()!.Met);
        var talk = new Conversation(g, who);
        Assert.Contains(talk.Options, o => o.Label == You("you.family"));
        talk.Options.Single(o => o.Label == You("you.family")).Do();
        Assert.DoesNotMatch(@"[{}]", talk.Text);
        var kin = Relations.Of(g, who);
        foreach (var r in kin)
        {
            Assert.Contains(r.Name, talk.Text);
            Assert.True(r.Where == "村裡中央" || (r.Where.StartsWith("村裡") && r.Where.EndsWith("邊")) || g.World.Villages.Any(v => g.VillageName(v.x, v.y) == r.Where));
        }
        Assert.True(who.GetPart<Person>()!.Met);
    }

    [Fact]
    public void 關係跟著存檔走()
    {
        var g = new GameState(5);
        var path = Path.Combine(Path.GetTempPath(), $"fe-relations-{Guid.NewGuid()}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            static string Dump(List<GameObject> folk) => string.Join("|", folk.Select(o =>
            {
                var r = o.GetPart<Relations>();
                return $"{o.Id}:{r?.Spouse},{r?.Lover},{r?.Friend},{r?.Rival},{r?.KinName},{r?.KinX},{r?.KinY}";
            }));
            Assert.Equal(Dump(Folk(g)), Dump(Folk(back)));
        }
        finally { File.Delete(path); }
    }
}
