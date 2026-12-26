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

    // 市集與村莊都一樣：兩個人之間最多一種關係，有配偶的沒有戀人
    [Fact]
    public void 同一個人不會又是朋友又是對頭_有配偶的不配戀人()
    {
        var checkedPeople = 0;
        for (var seed = 0; seed < 6; seed++)
        {
            var zm = new ZoneManager(seed);
            var places = zm.Villages.Take(8).ToList();
            if (zm.Villages.Select(v => zm.SettlementAt(v.x, v.y)?.Market).FirstOrDefault(m => m != null) is { } market) places.Add((market.x, market.y));
            foreach (var r in places.SelectMany(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ).Creatures).Select(o => o.GetPart<Relations>()).OfType<Relations>())
            {
                var others = new[] { r.Spouse, r.Lover, r.Friend, r.Rival }.Where(id => id.Length > 0).ToList();
                Assert.Equal(others.Count, others.Distinct().Count());
                Assert.False(r.Spouse.Length > 0 && r.Lover.Length > 0);
                checkedPeople++;
            }
        }
        Assert.True(checkedPeople > 200, $"{checkedPeople}");
    }

    [Fact]
    public void 問家人講得出名字與在哪_聊過天才有關係可看()
    {
        var g = new GameState(4);
        var seen = new HashSet<string>();
        foreach (var who in Folk(g))
        {
            Assert.False(who.GetPart<Person>()!.Met);
            var talk = new Conversation(g, who);
            Assert.True(who.GetPart<Person>()!.Met);
            var all = Relations.Of(who);
            var (family, others) = (all.Where(r => r.IsFamily).ToList(), all.Where(r => !r.IsFamily).ToList());
            Assert.All(others, r => Assert.Contains(r.Kind, new[] { Relations.FriendKind, Relations.RivalKind }));

            // 家人只講配偶、戀人、搬走的家人；朋友與對頭是另一個話題，沒有就不列
            talk.Options.Single(o => o.Label == You("you.family")).Do();
            Check(talk.Text, family, others);
            if (family.Count == 0) Assert.Equal(Speech.Say("family.none", who.GetPart<Person>()), talk.Text);
            Assert.Equal(others.Count > 0, talk.Options.Any(o => o.Label == You("you.friends")));
            if (others.Count == 0) continue;
            talk.Options.Single(o => o.Label == You("you.friends")).Do();
            Check(talk.Text, others, family);
        }
        Assert.Equal(5, seen.Count);

        void Check(string text, List<Relative> told, List<Relative> kept)
        {
            // 說話的方式：沒有括號，也不講幾格
            Assert.DoesNotMatch(@"[{}（）]|\d|格", text);
            foreach (var r in told)
            {
                seen.Add(r.Kind);
                Assert.Contains(r.Name, text);
                Assert.Contains(r.Where, text);
                Assert.Matches(r.Kind == Relations.KinKind ? "^[東西南北]{1,2}邊的村子$" : "^村裡(中央|[東西南北]{1,2}邊)$", r.Where);
                // 查看視窗的那一行只有一層括號
                Assert.Equal((1, 1), (r.Text.Count(c => c == '（'), r.Text.Count(c => c == '）')));
            }
            Assert.All(kept.Where(k => told.All(t => t.Name != k.Name)), r => Assert.DoesNotContain(r.Name, text));
        }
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
