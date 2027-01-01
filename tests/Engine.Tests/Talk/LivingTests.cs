using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 問這裡靠什麼過日子（Conversation.Living）
public class LivingTests
{
    public LivingTests() => TestData.Load();

    private static string Ask => Speech.Say("you.living", null);

    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.HasPart<Talker>() && !o.IsDead && !o.IsCompanion).ToList();

    // 問這一區第一個知道的人；沒有人知道是 null
    private static string? Answer(GameState g)
    {
        foreach (var o in Folk(g))
        {
            var c = new Conversation(g, o);
            if (c.Options.FirstOrDefault(r => r.Label == Ask) is not { } row) continue;
            row.Do();
            return c.Text;
        }
        return null;
    }

    private static string Expected(ZoneManager zm, Settlement s, string kind)
    {
        var thing = GameObjectFactory.NameOf(VillageTrades.ProductOf(zm, s.Home.x, s.Home.y, kind));
        return kind switch
        {
            "種藥草" => $"種藥草啊。你聞聞看，到處都是{thing}的味道。",
            "種菜" => "種菜，種的是蘆葦根。一整天腳都泡在水裡。",
            "種水果" => "種水果，香蕉最多。吃到後來，看到都怕。",
            "種麥" => "種麥。收成了就磨成麵粉。",
            "捕魚" => "捕魚啊。這裡什麼不多，就是魚多。",
            "養豬" => "養豬。風往這邊吹的時候，你就知道了。",
            "打獵" => $"打獵。這裡冷，{thing}賣得掉，自己也穿得到。",
            "伐木" => "砍樹。附近的樹多到砍不完。",
            "採礦" => $"挖礦，大家都是去挖{thing}的。",
            _ => "採毒腺，賣給人家做藥。手腳要輕，弄破就糟了。",
        };
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每個聚落問得到_講的是中心抽到的維生_礦坑的方向真的有礦()
    {
        var kinds = new HashSet<string>();
        var pits = 0;
        foreach (var seed in new[] { 1, 2 })
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                var s = g.World.SettlementAt(v.x, v.y)!;
                var kind = VillageTrades.LivelihoodOf(g.World, v.x, v.y);
                if (Answer(g) is not { } text)
                {
                    // 9 區都蓋滿的沒有田也沒有礦坑，不說
                    Assert.True(kind is "種藥草" or "種菜" or "種麥" or "採礦" && ZoneManager.OutskirtsOf(s).Count == 0, $"{seed} {v} {kind}");
                    continue;
                }
                var lines = text.Split('\n');
                Assert.Equal(kind == null ? "沒什麼特別的，過得去就是了。" : Expected(g.World, s, kind), lines[0]);
                Assert.DoesNotMatch("[{}]", text);
                if (kind != null) kinds.Add(kind);
                var pit = lines.SingleOrDefault(l => l.StartsWith("礦坑？"));
                Assert.Equal(kind == "採礦", pit != null);
                if (pit == null) continue;
                pits++;
                Assert.Contains(ZoneManager.OutskirtsOf(s), p => pit.Contains($"往{GameState.Compass(p.x - v.x, p.y - v.y)}走")
                    && g.World.GetZone(p.x, p.y, Zone.SurfaceZ).AllObjects().Any(o => o.GetPart<OreRock>()?.Ore == VillageTrades.ProductOf(g.World, v.x, v.y, "採礦")));
            }
        }
        Assert.True(kinds.Count >= 5 && pits > 0, $"{string.Join("、", kinds)}，礦坑 {pits}");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 大聚落旁邊幾區與郊外問到的一樣_市集的外地人沒有這個話題()
    {
        var (sides, markets) = (0, 0);
        var g = new GameState(1);
        foreach (var s in g.World.Villages.Select(v => g.World.SettlementAt(v.x, v.y)!).Where(s => s.Size == SettlementSize.Large || s.Size == SettlementSize.Medium).ToList())
        {
            g.GoTo(s.Home.x, s.Home.y);
            if (Answer(g)?.Split('\n')[0] is not { } first) continue;
            foreach (var p in s.Zones.Skip(1).Concat(ZoneManager.OutskirtsOf(s).Take(3)))
            {
                g.GoTo(p.x, p.y);
                if (s.Markets.Contains(p))
                {
                    markets++;
                    Assert.All(Folk(g).Where(o => o.Blueprint.StartsWith("Market")), o => Assert.DoesNotContain(new Conversation(g, o).Options, r => r.Label == Ask));
                }
                else if (Answer(g) is { } there)
                {
                    sides++;
                    Assert.Equal(first, there.Split('\n')[0]);
                }
            }
        }
        Assert.True(sides > 0 && markets > 0, $"{sides} {markets}");
    }

    [Fact]
    public void 磨坊主人與養豬村的肉販講自己村裡的貨()
    {
        var g = new GameState(1);
        var miller = new Conversation(g, g.Zone.Creatures.Single(o => o.Blueprint == "Miller"));
        miller.Options.Single(r => r.Label == Speech.Say("you.goods", null)).Do();
        Assert.Equal("麥子是村子自己種的，在磨坊磨好就送過來。", miller.Text);
        var v = g.World.Villages.First(v => VillageTrades.LivelihoodOf(g.World, v.x, v.y) == "養豬" && VillagePlan.Of(g.World, v.x, v.y).HouseOf("Pigsty") != null
            && g.World.SettlementAt(v.x, v.y)!.Kind == SettlementKind.Village);
        g.GoTo(v.x, v.y);
        var butcher = new Conversation(g, g.Zone.Creatures.First(o => o.Blueprint == "Butcher"));
        butcher.Options.Single(r => r.Label == Speech.Say("you.goods", null)).Do();
        Assert.Equal("豬是村子自己養的，今天早上才殺。", butcher.Text);
    }
}
