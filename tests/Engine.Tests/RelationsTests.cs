using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民的關係：配偶、戀人、朋友、對頭兩邊互相；R24 拿掉問家人與搬去別村的家人，舊存檔裡的家人也不再顯示
public class RelationsTests
{
    public RelationsTests() => TestData.Load();

    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.HasPart<Talker>()).ToList();
    private static string You(string id, params (string, string)[] with) => Speech.Say(id, null, with);

    [Fact]
    public void 一村有四種關係_兩邊互相_沒有搬去別村的家人()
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
                Assert.Equal("", r.KinName);
            }
            Assert.All(kinds.Values, n => Assert.True(n > 0));
        }
    }

    // 市集與村莊都一樣：兩個人之間最多一種關係，有配偶的沒有戀人
    [Fact]
    [Trait("Speed", "Slow")]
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

    // R24：沒有「家裡還有什麼人？」這個話題；配偶與戀人照看得到，舊存檔的家人不顯示
    [Fact]
    public void 沒有問家人的話題_舊存檔的家人不顯示()
    {
        var g = new GameState(4);
        var seen = new HashSet<string>();
        foreach (var who in Folk(g))
        {
            var talk = new Conversation(g, who);
            Assert.DoesNotContain(talk.Options, o => o.Label.Contains("家裡還有什麼人"));
            var r = who.GetPart<Relations>()!;
            // 舊存檔裡可能還留著家人欄位
            r.KinName = "阿大";
            r.KinX = g.World.Villages[1].x;
            r.KinY = g.World.Villages[1].y;
            var all = Relations.Of(who);
            Assert.DoesNotContain(all, x => x.Kind == Relations.KinKind);
            foreach (var rel in all)
            {
                seen.Add(rel.Kind);
                Assert.Matches("^村裡(中央|[東西南北]{1,2}邊)$", rel.Where);
                Assert.Equal((1, 1), (rel.Text.Count(c => c == '（'), rel.Text.Count(c => c == '）')));
            }
        }
        Assert.Contains(Relations.SpouseKind, seen);
        Assert.Contains(Relations.LoverKind, seen);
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
