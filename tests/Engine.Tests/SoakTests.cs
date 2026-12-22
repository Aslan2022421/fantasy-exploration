using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 全部狀態與習性混在一起跑：不出錯、數值最後都退得回來、存檔讀檔接得上
public class SoakTests
{
    public SoakTests() => TestData.Load();

    private static Effect Any(Random r, GameObject player, int kind) => kind switch
    {
        0 => new StunEffect { Duration = r.Next(1, 6) },
        1 => new ParalyzedEffect { Duration = r.Next(1, 6) },
        2 => new ExhaustedEffect { Duration = r.Next(1, 4) },
        3 => new DazedEffect { Duration = r.Next(1, 9) },
        4 => new ProneEffect { Voluntary = r.Next(3) == 0 },
        5 => new BleedingEffect { DamageDice = "1d2", Stacks = r.Next(2) == 0, Owner = player },
        6 => new PoisonedEffect { Duration = r.Next(1, 9), DamageDice = "1d3", Level = 2 },
        7 => new StuckEffect { Duration = r.Next(1, 12) },
        8 => new ImmobilizedEffect { SaveTarget = 12 },
        9 => new ConfusedEffect { Duration = r.Next(1, 12), Level = 2, MentalPenalty = 3 },
        10 => new TerrifiedEffect { Duration = r.Next(1, 9), Source = player },
        11 => new ShakenEffect { Duration = r.Next(1, 9), Level = r.Next(1, 5) },
        12 => new ShamedEffect { Duration = r.Next(1, 9) },
        13 => new HobbledEffect { Duration = r.Next(1, 9) },
        14 => new BlindEffect { Duration = r.Next(1, 9) },
        15 => new ShatterArmorEffect { Duration = r.Next(1, 9) },
        _ => new AsleepEffect { Duration = r.Next(1, 30) },
    };

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    public void 全部混在一起跑五百回合(int seed)
    {
        var g = new GameState(seed);
        var r = new Random(seed);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        for (var i = 0; i < 6; i++)
        {
            var o = GameObjectFactory.Create(i % 2 == 0 ? "Wolf" : "Goblin", r);
            o.GetStat(Stats.Hitpoints)!.BaseValue = 200;
            if (i % 3 == 0) o.AddPart(new SelfPreservation());
            if (i % 3 == 1) o.AddPart(new KeepDistance());
            if (i % 3 == 2) o.AddPart(new Flocks());
            var (x, y) = GameSpot(g, o, r);
            g.Zone.Add(o, x, y);
        }
        var all = g.Zone.AllObjects().Where(o => o.IsCreature).ToList();
        var before = all.ToDictionary(o => o, ConditionTests.Numbers);
        for (var turn = 0; turn < 500; turn++)
        {
            if (turn < 400)
            {
                var o = all[r.Next(all.Count)];
                if (!o.IsDead) o.ApplyEffect(Any(r, o == g.Player ? all.First(c => c != o) : g.Player, r.Next(17)));
            }
            if (r.Next(3) == 0) g.Wait(); else g.PlayerStep(r.Next(-1, 2), r.Next(-1, 2) is 0 ? 1 : 0);
            if (g.LevelUps.Count > 0) g.LevelUps.Clear();
        }
        Assert.False(g.PlayerDead);
        var back = ConditionTests.Reload(g);
        Assert.Equal(ConditionTests.Numbers(g.Player), ConditionTests.Numbers(back.Player));
        back.Wait();
        foreach (var o in all.Where(o => !o.IsDead && o != g.Player))
        {
            o.RemoveEffects(_ => true);
            o.RemoveEffects(_ => true);
            Assert.Equal(before[o], ConditionTests.Numbers(o));
        }
    }

    private static (int x, int y) GameSpot(GameState g, GameObject o, Random r)
    {
        for (;;)
        {
            var (x, y) = (r.Next(Zone.Width), r.Next(Zone.Height));
            if (g.Zone.CanEnter(o, x, y)) return (x, y);
        }
    }
}
