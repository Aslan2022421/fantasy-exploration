using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 有名字的巨獸（G17）：每個世界幾隻、住在獨居據點、英雄的名字與稱號、殺過幾個人、村長的任務、打倒後的傳聞
public class GreatBeastTests
{
    public GreatBeastTests() => TestData.Load();

    [Fact]
    public void 每個世界有幾隻有名字的巨獸_住在獨居據點_同樣的種子算出來一樣()
    {
        for (var seed = 0; seed < 8; seed++)
        {
            var zm = new ZoneManager(seed);
            var beasts = GreatBeasts.Of(zm);
            // 候選是獨居的九頭蛇與山丘巨人據點；有幾處就挑幾隻，最多 PerWorld 隻（R23 改聚落位置後種子 6 剛好沒有這種據點）
            var solo = zm.Lairs.All.Count(l => l.Solitary && l.Owner is "Hydra" or "HillGiant");
            Assert.Equal(Math.Min(GreatBeasts.PerWorld, solo), beasts.Count);
            Assert.Equal(beasts.Count, beasts.Select(b => b.Name).Distinct().Count());
            foreach (var b in beasts)
            {
                Assert.True(b.Lair.Solitary);
                Assert.Contains(b.Lair.Owner, new[] { "Hydra", "HillGiant" });
                Assert.Contains(GameObjectFactory.NameOf(b.Lair.Owner), b.Name);
                Assert.InRange(b.Kills, 3, 12);
            }
            var again = GreatBeasts.Of(new ZoneManager(seed));
            Assert.Equal(beasts.Select(b => (b.LairId, b.Name, b.Kills)), again.Select(b => (b.LairId, b.Name, b.Kills)));
        }
    }

    [Fact]
    public void 巢穴主人出生的時候套上名字與顏色_隻數還是照獨居的_不是英雄()
    {
        var zm = new ZoneManager(3);
        var beast = GreatBeasts.Of(zm).First();
        var owner = zm.GetZone(beast.Lair.WX, beast.Lair.WY, beast.Lair.Bottom).Creatures.Single(o => o.HasTag(LairBuilder.OwnerTag));
        Assert.Equal(beast.LairId, owner.Tags[GreatBeasts.Tag]);
        Assert.Equal(beast.Name, owner.GetPart<Render>()!.DisplayName);
        Assert.Equal(DfColor.LightMagenta, owner.GetPart<Render>()!.Color);
        Assert.False(Heroes.Is(owner));
    }

    // 接下的時候同伴說一句，之後問他也答得出來
    [Theory]
    [InlineData(Temper.Warm)]
    [InlineData(Temper.Timid)]
    [InlineData(Temper.Cool)]
    public void 帶著同伴接下巨獸任務_同伴有話說(Temper temper)
    {
        var (g, q, _) = GreatOffer(needNearVillage: false);
        var mate = g.Zone.Creatures.First(o => o.Blueprint == "Villager" && o.Id != q.GiverId);
        g.Join(mate);
        g.Zone.Remove(g.Player);
        var spot = GameState.Neighbors(mate.X, mate.Y).First(p => g.Zone.CanEnter(g.Player, p.x, p.y));
        g.Zone.Add(g.Player, spot.x, spot.y);
        Person.Of(mate).Temper = temper;
        var line = Speech.Say("mate.quest.great", Person.Of(mate), ("foe", q.TargetName));
        g.AcceptQuest(q);
        Assert.Contains(g.Log, l => l.Contains(line));
        var talk = new Conversation(g, mate);
        talk.Options.Single(o => o.Label == Speech.Say("you.mate.quest", null, ("title", q.Title))).Do();
        Assert.Equal(line, talk.Text);
    }

    // 每一種任務，三種脾氣的同伴都有話說
    [Fact]
    public void 每一種任務同伴都有感想()
    {
        foreach (var word in new[] { "slay", "scout", "great", "fetch", "site", "letter", "goods", "parcel", "gather" })
            Assert.Equal(3, Speech.Raw($"mate.quest.{word}").Count());
    }

    private static GameObject Elder(GameState g) => g.Zone.Creatures.Single(o => o.GetPart<Talker>() is { QuestGiver: true });
    private static string You(string id) => Speech.Say(id, null);

    // 第一個任務之後才會託巨獸的事：找一局村長剛好說得出來的
    private static (GameState Game, Quest Quest, GreatBeast Beast) GreatOffer(bool needNearVillage)
    {
        for (var seed = 0; seed < 400; seed++)
        {
            var zm = new ZoneManager(seed);
            var g = new GameState(seed);
            // 打得過的人才會被託
            g.Player.GetStat(Stats.Level)!.BaseValue = 30;
            g.Quests.Add(new Quest { Id = 1, GiverZone = g.Zone.Id, Kind = QuestKind.Site, TargetName = "某地", SiteId = "0.0", Need = 1, Progress = 1, TurnedIn = true });
            if (g.OfferQuest(o => o.Word == "great") is not { } q) continue;
            var b = GreatBeasts.Find(g.World, q.SiteId)!;
            if (needNearVillage && !g.World.Villages.Any(v => Math.Max(Math.Abs(v.x - b.Lair.WX), Math.Abs(v.y - b.Lair.WY)) <= GameState.NewsZones)) continue;
            return (g, q, b);
        }
        throw new InvalidOperationException("找不到村長托巨獸任務的世界");
    }

    // 有名字的巨獸難度「難」以上不託：1 級的冒險者一直遇不到，等級夠了才有
    [Fact]
    [Trait("Speed", "Slow")]
    public void 打不過的巨獸不託()
    {
        int Offered(int level)
        {
            var beasts = 0;
            for (var seed = 0; seed < 25; seed++)
            {
                var g = new GameState(seed);
                g.Player.GetStat(Stats.Level)!.BaseValue = level;
                for (var i = 0; i < 8; i++)
                {
                    if (g.OfferQuest(o => o.Word == "great") is { } q)
                    {
                        beasts++;
                        Assert.True(Difficulty.Value(g.Player, GameObjectFactory.Create(q.Target)) < Difficulty.Hard);
                    }
                    g.Quests.Add(new Quest { GiverZone = g.Zone.Id, TurnedIn = true });
                    g.Offers.Clear();
                }
            }
            return beasts;
        }
        Assert.Equal(0, Offered(1));
        Assert.True(Offered(30) > 0);
    }

    [Fact]
    public void 拒絕過巨獸_下次改託別的事()
    {
        var (g, q, _) = GreatOffer(needNearVillage: false);
        var elder = Elder(g);
        void Pick(Conversation c, string id) => c.Options.Single(o => o.Label == You(id)).Do();
        var talk = new Conversation(g, elder);
        Pick(talk, "you.help");
        Assert.Contains(q.TargetName, talk.Text);
        Pick(talk, "you.refuse");
        // 村長那裡換成別的事或沒有事；存檔讀檔也記得，問幾次都一樣
        Pick(talk, "you.help");
        Assert.DoesNotContain(q.TargetName, talk.Text);
        Assert.DoesNotContain(g.OffersHere, o => o.Word == "great");
        Assert.NotEmpty(g.OffersHere);
        Assert.Equal(g.OffersHere.Select(o => (o.Text, o.GiverId)), ConditionTests.Reload(g).OffersHere.Select(o => (o.Text, o.GiverId)));
    }

    [Fact]
    public void 村長說得出巨獸的名字_住在哪_殺過幾個人()
    {
        var (g, q, b) = GreatOffer(needNearVillage: false);
        var c = new Conversation(g, Elder(g));
        c.Options.Single(o => o.Label == You("you.help")).Do();
        Assert.DoesNotMatch(@"[{}]", c.Text);
        Assert.Contains(b.Name, c.Text);
        Assert.Contains($"{b.Kills}", c.Text);
        Assert.Contains(q.Place, c.Text);
        Assert.Contains("邊", q.Place);
        var harm = You("you.harm.great");
        Assert.Contains(c.Options, o => o.Label == harm);
        c.Options.Single(o => o.Label == harm).Do();
        Assert.DoesNotMatch(@"[{}]", c.Text);
        Assert.Contains($"{b.Kills}", c.Text);
    }

    [Fact]
    public void 打倒帶名字的那一隻才算_日誌與附近村子的傳聞都是牠的名字()
    {
        var (g, q, b) = GreatOffer(needNearVillage: true);
        g.AcceptQuest(g.CurrentQuest ?? q);
        Assert.Same(q, g.CurrentQuest);
        // 村民會幫忙，先清場；放在冒險者旁邊打
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        var foe = GameObjectFactory.Create(b.Blueprint);
        foe.GetStat(Stats.Hitpoints)!.BaseValue = 1;
        foe.RemovePart(foe.GetPart<MeleeWeapon>()!);
        foe.Tags[LairBuilder.Tag] = q.SiteId;
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(foe, g.Player.X + dx, g.Player.Y + dy);
        for (var n = 0; n < 200 && !foe.IsDead; n++) g.ForceAttack(dx, dy);
        Assert.True(foe.IsDead);
        Assert.True(q.Ready);
        Assert.Contains(g.Deeds, d => d.Kind == DeedKind.Big && d.Foe == b.Name);
        Assert.Contains(g.Chronicle(), e => e.Text.EndsWith($"打倒了{b.Name}。"));

        // 離據點最近的村子的人會提起（照新聞傳播的回合與距離）
        var village = g.World.Villages.OrderBy(v => Math.Max(Math.Abs(v.x - b.Lair.WX), Math.Abs(v.y - b.Lair.WY))).First();
        if ((g.Zone.WX, g.Zone.WY) != village) g.GoTo(village.x, village.y);
        var away = Math.Max(Math.Abs(b.Lair.WX - g.Zone.WX), Math.Abs(b.Lair.WY - g.Zone.WY));
        g.Actions.Segments += (away + 1L) * GameState.NewsTurnsPerZone * ActionManager.SegmentsPerTurn;
        var someone = g.Zone.Creatures.First(o => o != g.Player && o.HasPart<Person>());
        var news = g.NewsFor(Person.Of(someone));
        Assert.Contains(news, n => n.Deed.Kind == DeedKind.Big && n.Deed.Foe == b.Name);
    }
}
