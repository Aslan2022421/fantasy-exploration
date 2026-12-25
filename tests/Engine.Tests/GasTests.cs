using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 氣體與噴孢菇（Gas、SporePuffer、SporesEffect）
public class GasTests
{
    public GasTests() => TestData.Load();

    private static GameObject Cloud(GameState g, int dx, int dy, int density = 100, int creator = 0)
    {
        Gas.Release("SporeCloud", g.Zone, g.Player.X + dx, g.Player.Y + dy, density, creator, DfColor.Yellow, new Random(1));
        return g.Zone.ObjectsAt(g.Player.X + dx, g.Player.Y + dy).Last();
    }

    private static List<Gas> Clouds(GameState g) => g.Zone.AllObjects().Select(o => o.GetPart<Gas>()).Where(p => p != null).Select(p => p!).ToList();
    private static int Hurt(GameObject o) => o.GetStat(Stats.Hitpoints)!.Penalty;

    // 真的噴孢菇，照原本的派系
    private static GameObject Puffer(GameState g, int dx, int dy)
    {
        var o = GameObjectFactory.Create("PuffMushroom");
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    [Fact]
    public void 濃度每回合少一到三_分出去的不會憑空變多_最後散光()
    {
        var g = ConditionTests.Field();
        Cloud(g, 15, 0);
        var most = 0;
        for (var turn = 1; turn <= 400 && Clouds(g).Count > 0; turn++)
        {
            var (before, count) = (Clouds(g).Sum(c => c.Density), Clouds(g).Count);
            g.Wait();
            var after = Clouds(g).Sum(c => c.Density);
            // 淡到 10 以下的整團散掉，所以下限再寬一點
            Assert.InRange(before - after, 0, count * (3 + Gas.ThinDensity));
            most = Math.Max(most, Clouds(g).Count);
        }
        Assert.Empty(Clouds(g));
        Assert.InRange(most, 2, 60);
    }

    [Fact]
    public void 同一格只有一團_不同顏色的不合併()
    {
        var g = ConditionTests.Field();
        Cloud(g, 15, 0, 5000);
        var most = 0;
        for (var i = 0; i < 60; i++)
        {
            g.Wait();
            most = Math.Max(most, Clouds(g).Count);
            Assert.All(Clouds(g).GroupBy(c => (c.Parent.X, c.Parent.Y)), at => Assert.Single(at));
        }
        Assert.True(most > 3);

        var other = Cloud(g, 15, 0, 5000);
        other.GetPart<Render>()!.Color = DfColor.LightBlue;
        g.Wait();
        Assert.Equal(2, Clouds(g).Count(c => (c.Parent.X, c.Parent.Y) == (g.Player.X + 15, g.Player.Y)));
    }

    [Fact]
    public void 牆與關著的門擋得住_開著的門擋不住()
    {
        var g = ConditionTests.Field();
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                if ((dx, dy) != (0, 0)) g.Zone.Add(GameObjectFactory.Create((dx, dy) == (1, 0) ? "Door" : "HouseWall"), g.Player.X + 15 + dx, g.Player.Y + dy);
        var cloud = Cloud(g, 15, 0, 5000);
        for (var i = 0; i < 100; i++) g.Wait();
        Assert.Equal(cloud, Assert.Single(Clouds(g)).Parent);
        g.Zone.ObjectsAt(g.Player.X + 16, g.Player.Y).Select(o => o.GetPart<Door>()).First(d => d != null)!.Set(true);
        for (var i = 0; i < 100; i++) g.Wait();
        Assert.Contains(Clouds(g), c => c.Parent.X >= g.Player.X + 16);
    }

    [Fact]
    public void 站在孢子裡每回合受一點_走開之後二到五回合才停()
    {
        var g = ConditionTests.Field();
        var goat = ConditionTests.Put(g, "Goat", 15, 0, hostile: false);
        goat.ApplyEffect(new ParalyzedEffect { Duration = Effect.Indefinite });
        var cloud = Cloud(g, 15, 0, 5000);
        for (var i = 1; i <= 10; i++)
        {
            g.Wait();
            Assert.InRange(Hurt(goat), i - 1, i);
        }
        Assert.Contains("沾滿孢子", goat.Effects.Select(e => e.Name));
        foreach (var c in Clouds(g)) g.Zone.Remove(c.Parent);
        var before = Hurt(goat);
        for (var i = 0; i < 12; i++) g.Wait();
        Assert.False(goat.HasEffect<SporesEffect>());
        Assert.InRange(Hurt(goat) - before, 1, 5);
    }

    [Fact]
    public void 走進孢子馬上沾上_蘑菇與噴的那一隻不會()
    {
        var g = ConditionTests.Field();
        Cloud(g, 1, 0);
        g.PlayerStep(1, 0);
        Assert.True(g.Player.HasEffect<SporesEffect>());
        Assert.Contains(g.Log, l => l.Contains("你被孢子傷到，受到 1 點傷害。"));

        var (puffer, man) = (Puffer(g, 15, 0), Puffer(g, 20, 0));
        g.Zone.Remove(man);
        man = GameObjectFactory.Create("MushroomMan");
        g.Zone.Add(man, g.Player.X + 20, g.Player.Y);
        Cloud(g, 15, 0, 5000);
        Cloud(g, 20, 0, 5000);
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Equal((0, 0), (Hurt(puffer), Hurt(man)));
    }

    [Fact]
    public void 旁邊有不友好的才噴_八格各一團_隔二十一到二十六回合再噴()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var puffer = Puffer(g, 2, 0);
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Empty(Clouds(g));
        Assert.Equal(Attitude.Neutral, g.AttitudeOf(puffer, g.Player));

        g.Zone.TryMove(g.Player, puffer.X - 1, puffer.Y);
        g.Zone.Add(GameObjectFactory.Create("HouseWall"), puffer.X + 1, puffer.Y);
        var puffs = new List<int>();
        for (var turn = 1; turn <= 200; turn++)
        {
            var before = puffer.GetPart<SporePuffer>()!.Cooldown;
            g.Wait();
            if (puffer.GetPart<SporePuffer>()!.Cooldown <= before) continue;
            puffs.Add(turn);
            if (puffs.Count > 1) continue;
            // 有牆的那一格也有；放完的同一回合就開始分給旁邊，濃度不會都是 100
            Assert.All(GameState.Neighbors(puffer.X, puffer.Y), p => Assert.Contains(Clouds(g), c => (c.Parent.X, c.Parent.Y) == p));
            Assert.InRange(Clouds(g).Sum(c => c.Density), 776, 792);
            Assert.All(Clouds(g), c => Assert.Equal((puffer.Id, DfColor.Yellow), (c.CreatorId, c.Parent.GetPart<Render>()!.Color)));
        }
        Assert.InRange(puffs.Count, 7, 10);
        Assert.All(puffs.Zip(puffs.Skip(1), (a, b) => b - a), gap => Assert.InRange(gap, 21, 26));
        Assert.True(Hurt(g.Player) > 50);
        Assert.Contains(g.Log, l => l.Contains("你被噴孢菇的孢子傷到，受到 1 點傷害。"));
        // 只會噴，不打人
        Assert.DoesNotContain(g.Log, l => l.Contains("碰中") || l.Contains("沒碰"));
    }

    [Fact]
    public void 友好的不噴_同是蘑菇的不噴_別的生物靠近也噴()
    {
        var g = ConditionTests.Field();
        g.Reputations["Fungi"] = 1000;
        var puffer = Puffer(g, 1, 0);
        var man = GameObjectFactory.Create("MushroomMan");
        g.Zone.Add(man, puffer.X + 1, puffer.Y);
        man.ApplyEffect(new ParalyzedEffect { Duration = Effect.Indefinite });
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal(Attitude.Friendly, g.AttitudeOf(puffer, g.Player));
        Assert.Empty(Clouds(g));
        var goat = ConditionTests.Put(g, "Goat", 1, 1, hostile: false);
        goat.ApplyEffect(new ParalyzedEffect { Duration = Effect.Indefinite });
        g.Wait();
        Assert.NotEmpty(Clouds(g));
    }

    [Fact]
    public void 尋路繞過孢子與噴孢菇_不怕的直接走過去()
    {
        var g = ConditionTests.Field();
        var goat = ConditionTests.Put(g, "Goat", 10, 0, hostile: false);
        goat.GetStat(Stats.Intelligence)!.BaseValue = 10;
        var (x, y) = (goat.X, goat.Y);
        (int, int)? Way(GameObject o) => Pathfinder.To(g.Zone, o, x + 6, y);
        int WeightAt(int dx, int dy) => g.Zone.NavWeight(goat, x + dx, y + dy);
        Assert.Equal((1, 0), Way(goat));
        var cloud = Cloud(g, 11, 0, 62);
        // 濃度 62 進位成 65：65 ÷ 2 ＋ 20；隔壁 65 ÷ 10 ＋ 4
        Assert.Equal((52, 10, 0), (WeightAt(1, 0), WeightAt(2, 0), WeightAt(3, 0)));
        Assert.NotEqual((1, 0), Way(goat));
        goat.GetStat(Stats.Intelligence)!.BaseValue = 6;
        Assert.Equal((10, 2), (WeightAt(1, 0), WeightAt(2, 0)));
        goat.GetStat(Stats.Intelligence)!.BaseValue = 10;
        new Brain().AddOpinion(goat, OpinionKind.Attack, 0);
        cloud.GetPart<Gas>()!.CreatorId = goat.Id;
        Assert.Equal((0, (1, 0)), (WeightAt(1, 0), Way(goat)));
        g.Zone.Remove(cloud);

        Puffer(g, 12, 1);
        Assert.Equal((97, 0), (WeightAt(1, 0), WeightAt(0, 0)));
        Assert.NotEqual((1, 0), Way(goat));
    }

    [Fact]
    public void 走開之後不記得那裡有孢子()
    {
        var g = ConditionTests.Field();
        Assert.False(Cloud(g, 3, 0).GetPart<Render>()!.Remembered);
        Assert.True(GameObjectFactory.Create("HouseWall").GetPart<Render>()!.Remembered);
        Assert.False(GameObjectFactory.Create("Goat").GetPart<Render>()!.Remembered);
    }

    [Fact]
    public void 上世界地圖趕路_剛離開那一區的孢子一次變淡()
    {
        var g = ConditionTests.Field();
        g.CanGetLost = false;
        for (var i = 0; i < 8; i++) Cloud(g, 10 + i, 0, 1000);
        var home = g.Zone;
        int Left() => home.AllObjects().Sum(o => o.GetPart<Gas>()?.Density ?? 0);
        Assert.True(g.EnterWorldMap());
        var start = g.TurnsSurvived;
        g.PlayerStep(1, 0);
        var turns = (int)(g.TurnsSurvived - start);
        Assert.InRange(turns, 5, 300);
        Assert.InRange(8000 - Left(), 8 * turns, 8 * (3 * turns + 3));
        // 回來時已經停很久了：停住的回合不補
        for (var i = 0; i < 20; i++) g.PlayerStep(i % 2 == 0 ? 1 : -1, 0);
        var stopped = Left();
        g.PlayerStep(-1, 0);
        Assert.Equal(stopped, Left());
    }

    [Fact]
    public void 存讀檔_濃度與誰噴的都在_冷卻也在()
    {
        var g = ConditionTests.Field();
        var puffer = Puffer(g, 1, 0);
        g.Wait();
        g.Wait();
        var again = ConditionTests.Reload(g);
        string Of(GameState s) => string.Join(' ', Clouds(s).Select(c => $"{c.Parent.X},{c.Parent.Y}:{c.Density}/{c.CreatorId}/{c.Parent.GetPart<Render>()!.Color}").Order());
        Assert.NotEqual("", Of(g));
        Assert.Equal(Of(g), Of(again));
        var read = again.Zone.CreatureWithId(puffer.Id)!;
        Assert.Equal(puffer.GetPart<SporePuffer>()!.Cooldown, read.GetPart<SporePuffer>()!.Cooldown);
        Assert.Equal(g.Player.GetEffect<SporesEffect>()?.Duration, again.Player.GetEffect<SporesEffect>()?.Duration);
        Assert.All(Clouds(again), c => Assert.Equal(read, c.Creator));
    }

    [Fact]
    public void 第四十一版存檔裡的噴孢菇補上會噴()
    {
        var g = ConditionTests.Field();
        var puffer = Puffer(g, 5, 0);
        puffer.RemovePart(puffer.GetPart<SporePuffer>()!);
        var path = Path.Combine(Path.GetTempPath(), $"fe-gas-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            root["FormatVersion"] = 41;
            File.WriteAllText(path, root.ToJsonString());
            var old = SaveGame.Load(path)!;
            Assert.Contains(old.Zone.Creatures, o => o.Blueprint == "PuffMushroom" && o.HasPart<SporePuffer>());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 洞穴裡偶爾長一兩株()
    {
        var rng = new Random(2);
        var rolls = Enumerable.Range(0, 40_000).Select(_ => Populations.Roll("Cave Globals", rng).Sum(p => p.Count)).ToList();
        // 5／130 × 50% × 三分之二
        Assert.InRange(rolls.Count(n => n > 0) / 40_000.0, 0.0105, 0.0152);
        Assert.Equal(2, rolls.Max());
    }
}
