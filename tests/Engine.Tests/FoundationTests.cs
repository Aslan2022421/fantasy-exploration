using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// D1 共用的底層：回合結束、能量浮動、抵抗、時刻、傷害、狀態效果、生成表、堆疊、主人、動作
public class FoundationTests
{
    public FoundationTests()
    {
        TestData.Load();
        GameObjectFactory.RegisterParts(typeof(FoundationTests).Assembly);
    }

    // ---- 測試用的零件與效果 ----

    public sealed class TurnCounter : Part, IHandle<EndTurnEvent>
    {
        public int Turns { get; set; }
        public bool HandleEvent(EndTurnEvent e) { Turns++; return true; }
    }

    // 敏捷 -4、移動 -10；再中一次取較久的
    public sealed class SlowEffect : Effect
    {
        public override string Name => "遲緩";
        public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
        public override bool CountsWhileSuspended => true;

        public override bool Merge(GameObject target)
        {
            if (target.GetEffect<SlowEffect>() is not { } old) return true;
            old.Duration = Math.Max(old.Duration, Duration);
            return false;
        }

        public override void OnApply()
        {
            Shift(Stats.Agility, -4);
            Shift(Stats.MoveSpeed, -10);
        }
    }

    // 不能行動
    public sealed class FrozenStiff : Effect, IHandle<BeginTakeActionEvent>
    {
        public override string Name => "僵住";
        public bool HandleEvent(BeginTakeActionEvent e) => false;
    }

    public sealed class Immune : Part, IHandle<CanApplyEffectEvent>
    {
        public bool HandleEvent(CanApplyEffectEvent e) => e.Effect is not SlowEffect;
    }

    public sealed class HalfDealt : Part, IHandle<DealingDamageEvent>
    {
        public bool HandleEvent(DealingDamageEvent e) { e.Damage /= 2; return true; }
    }

    public sealed class Untouchable : Part, IHandle<LateBeforeApplyDamageEvent>
    {
        public bool HandleEvent(LateBeforeApplyDamageEvent e) => false;
    }

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static T Roundtrip<T>(GameState g, Func<GameState, T> read)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-d1-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            return read(SaveGame.Load(path)!);
        }
        finally { File.Delete(path); }
    }

    // ---- 時間 ----

    [Fact]
    public void 每回合結束通知一次_連背包裡的也有()
    {
        var g = Quiet(5);
        var onMap = g.Zone.ObjectsAt(0, 0)[0].AddPart(new TurnCounter());
        var item = GameObjectFactory.Create("Club");
        var carried = item.AddPart(new TurnCounter());
        g.Bag.Objects.Add(item);
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Equal(5, onMap.Turns);
        Assert.Equal(5, carried.Turns);
    }

    [Fact]
    public void 世界地圖趕路也照樣一回合通知一次()
    {
        var g = Quiet(5);
        var c = g.Player.AddPart(new TurnCounter());
        Assert.True(g.TravelTo(g.Zone.WX + 1, g.Zone.WY));
        Assert.Equal(100, c.Turns);
        Assert.Equal(100, g.TurnsSurvived);
    }

    [Fact]
    public void 能量在九成到一成一之間浮動_平均不變()
    {
        var am = new ActionManager { Rng = new Random(1) };
        var costs = Enumerable.Range(0, 5000).Select(_ => am.Vary(1000)).ToList();
        Assert.Equal(900, costs.Min());
        Assert.Equal(1100, costs.Max());
        Assert.InRange(costs.Average(), 995, 1005);
        Assert.Equal(1000, new ActionManager().Vary(1000));
    }

    [Fact]
    public void 曆法_時刻_月份與特別的五天()
    {
        var start = new Calendar(Calendar.StartTurnOfDay);
        Assert.Equal((1001, 1, 1, "06:30", true), (start.Year, start.Month, start.Day, start.TimeText, start.IsDay));
        Calendar Day(int day, int turn = 0) => new((long)day * Calendar.TurnsPerDay + turn);
        Assert.Equal((6, 30), (Day(179).Month, Day(179).Day));
        Assert.Equal((0, 1), (Day(180).Month, Day(180).Day));
        Assert.Equal((0, 5), (Day(184).Month, Day(184).Day));
        Assert.Equal((7, 1), (Day(185).Month, Day(185).Day));
        Assert.Equal((12, 30, 1001), (Day(364).Month, Day(364).Day, Day(364).Year));
        Assert.Equal((1, 1, 1002), (Day(365).Month, Day(365).Day, Day(365).Year));
        Assert.False(Day(0, 249).IsDay);
        Assert.True(Day(0, 250).IsDay);
        Assert.True(Day(0, 912).IsDay);
        Assert.False(Day(0, 913).IsDay);
        Assert.Equal((0, 1, 10), (Day(0, 25).Period, Day(0, 26).Period, Day(0, 1176).Period));
    }

    [Fact]
    public void 開局是早上六點半_過50回合多一小時()
    {
        var g = Quiet(5);
        Assert.Equal("06:30", g.Now.TimeText);
        for (var i = 0; i < 50; i++) g.Wait();
        Assert.Equal("07:30", g.Now.TimeText);
        Assert.Equal(g.Now, Roundtrip(g, b => b.Now));
    }

    // ---- 抵抗與傷害 ----

    [Theory]
    [InlineData(16, 11, 0.50)]  // 1d20 ≥ 11
    [InlineData(20, 11, 0.60)]  // 修正 +2
    [InlineData(16, 40, 0.05)]  // 只有擲出 20
    [InlineData(40, 1, 0.95)]   // 擲出 1 一定不過
    public void 抵抗判定的機率(int toughness, int difficulty, double expected)
    {
        var o = GameObjectFactory.Create("Villager");
        o.GetStat(Stats.Toughness)!.BaseValue = toughness;
        var rng = new Random(3);
        var made = Enumerable.Range(0, 20000).Count(_ => SavingThrow.Make(o, Stats.Toughness, difficulty, rng));
        Assert.InRange(made / 20000.0, expected - 0.015, expected + 0.015);
    }

    [Theory]
    [InlineData(50, 5, 2)]
    [InlineData(90, 3, 1)]     // 抗性不到 100 至少受 1 點
    [InlineData(100, 50, 0)]
    [InlineData(-50, 3, 5)]    // 負的加重、進位
    public void 抗性照百分比減(int resistance, int damage, int expected)
    {
        var o = GameObjectFactory.Create("Villager");
        o.GetStat(Stats.HeatResistance)!.BaseValue = resistance;
        Assert.Equal(expected, Damage.Resist(o, damage, new HashSet<string> { DamageTags.Fire }));
        Assert.Equal(damage, Damage.Resist(o, damage, new HashSet<string> { DamageTags.Cold }));
        Assert.Equal(damage, Damage.Resist(o, damage, new HashSet<string> { DamageTags.Fire, DamageTags.IgnoreResist }));
    }

    [Fact]
    public void 扣血前攻擊的與被打的都能改或取消()
    {
        var target = GameObjectFactory.Create("Villager");
        var attacker = GameObjectFactory.Create("Wolf");
        attacker.AddPart(new HalfDealt());
        Assert.Equal(4, Damage.Deal(target, 8, attacker));
        Assert.Equal(11, target.Stat(Stats.Hitpoints));
        target.AddPart(new Untouchable());
        Assert.Equal(0, Damage.Deal(target, 8));
        Assert.Equal(11, target.Stat(Stats.Hitpoints));
    }

    [Fact]
    public void 死因照傷害的標記寫()
    {
        var wolf = GameObjectFactory.Create("Wolf");
        string Cause(GameObject? by, params string[] tags) => Damage.DeathCause(tags.ToHashSet(), by);
        Assert.Equal("被狼殺死", Cause(wolf));
        Assert.Equal("你死了", Cause(null));
        Assert.Equal("被狼燒死", Cause(wolf, DamageTags.Fire));
        Assert.Equal("被凍死", Cause(null, DamageTags.Cold));
        Assert.Equal("因為狼而流血至死", Cause(wolf, DamageTags.Bleeding));
        Assert.Equal("意外被狼殺死", Cause(wolf, DamageTags.Accidental));

        var g = Quiet(5);
        Damage.Deal(g.Player, 1000, wolf, new[] { DamageTags.Poison });
        Assert.Equal("被狼毒死", g.DeathCause);
    }

    [Fact]
    public void 冒險者用效果之類間接打死的也給經驗()
    {
        var g = Quiet(5);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, 2, 2);
        Damage.Deal(wolf, 100, g.Player, new[] { DamageTags.Poison });
        Assert.Equal(25, g.Xp);
        Assert.Contains("狼死了。", g.Log);
    }

    // ---- 狀態效果 ----

    [Fact]
    public void 效果改的數值_消失時全部退回()
    {
        var o = GameObjectFactory.Create("Villager");
        Assert.True(o.ApplyEffect(new SlowEffect { Duration = 2 }));
        Assert.Equal((12, 90), (o.Stat(Stats.Agility), o.Stat(Stats.MoveSpeed)));
        // 疊加由效果自己定：這一個取較久的，不會再扣一次
        Assert.True(o.ApplyEffect(new SlowEffect { Duration = 3 }));
        Assert.Single(o.Effects);
        Assert.Equal(12, o.Stat(Stats.Agility));
        o.RemoveEffect(o.GetEffect<SlowEffect>()!);
        Assert.Equal((16, 100), (o.Stat(Stats.Agility), o.Stat(Stats.MoveSpeed)));
        Assert.False(o.HasEffect<SlowEffect>());
    }

    [Fact]
    public void 拒絕的零件與不會中的東西掛不上()
    {
        var o = GameObjectFactory.Create("Villager");
        o.AddPart(new Immune());
        Assert.False(o.ApplyEffect(new SlowEffect()));
        Assert.True(o.ApplyEffect(new FrozenStiff()));
        // 精神類要有腦
        Assert.False(GameObjectFactory.Create("Table").ApplyEffect(new SlowEffect()));
        var husk = GameObjectFactory.Create("Villager");
        husk.Tags["Mindless"] = "";
        Assert.False(husk.ApplyEffect(new SlowEffect()));
    }

    [Fact]
    public void 效果在自己行動前倒數_沒有期限的不減()
    {
        var g = Quiet(5);
        g.Player.ApplyEffect(new SlowEffect { Duration = 3 });
        g.Wait();
        g.Wait();
        Assert.Equal(1, g.Player.GetEffect<SlowEffect>()!.Duration);
        g.Wait();
        Assert.False(g.Player.HasEffect<SlowEffect>());
        g.Player.ApplyEffect(new SlowEffect { Duration = Effect.Indefinite });
        g.Wait();
        Assert.Equal(Effect.Indefinite, g.Player.GetEffect<SlowEffect>()!.Duration);
    }

    [Fact]
    public void 不能行動的效果會跳過回合_時間照樣走()
    {
        var g = Quiet(5);
        g.Player.ApplyEffect(new FrozenStiff { Duration = 4 });
        g.Wait();
        // 等一回合，加上倒數到 0 之前跳過的 3 次
        Assert.Equal(4, g.TurnsSurvived);
        Assert.False(g.Player.HasEffect<FrozenStiff>());
    }

    [Fact]
    public void 效果存檔再讀回來_退回的數值也對()
    {
        var g = Quiet(5);
        g.Player.ApplyEffect(new SlowEffect { Duration = 20 });
        Roundtrip(g, back =>
        {
            Assert.Equal(20, back.Player.GetEffect<SlowEffect>()!.Duration);
            Assert.Equal(12, back.Player.Stat(Stats.Agility));
            back.Player.RemoveEffects(e => e.Kind.HasFlag(EffectKind.Removable));
            Assert.Equal(16, back.Player.Stat(Stats.Agility));
            return 0;
        });
    }

    [Fact]
    public void 停住的區又開始跑_一次扣掉停住的回合()
    {
        var g = Quiet(5);
        var home = g.Zone;
        var villager = GameObjectFactory.Create("Villager");
        villager.GetPart<Brain>()!.Wanders = false;
        home.Add(villager, 2, 2);
        villager.ApplyEffect(new SlowEffect { Duration = 1000 });
        g.Wait();
        Assert.True(g.TravelTo(home.WX + 1, home.WY));
        Assert.True(g.TravelTo(home.WX, home.WY));
        g.Wait();
        Assert.InRange(villager.GetEffect<SlowEffect>()!.Duration, 790, 845);
    }

    // ---- 生成表與階級 ----

    [Fact]
    public void 生成表提到的藍圖與表都存在() => Assert.Empty(Populations.MissingReferences());

    [Fact]
    public void 挑一個照權重_每項各自判斷照機率()
    {
        Populations.LoadXml("""
            <populations>
              <population Name="T pick"><group Style="pickone">
                <object Blueprint="Club" Weight="30" /><object Blueprint="BronzeDagger" Weight="10" Number="2-4" />
              </group></population>
              <population Name="T each"><object Blueprint="Club" Chance="25" /><table Name="T pick" Number="2" /></population>
            </populations>
            """);
        var rng = new Random(4);
        var picks = Enumerable.Range(0, 8000).Select(_ => Assert.Single(Populations.Roll("T pick", rng))).ToList();
        Assert.InRange(picks.Count(p => p.Blueprint == "Club") / 8000.0, 0.73, 0.77);
        Assert.Equal(new[] { 2, 3, 4 }, picks.Where(p => p.Blueprint == "BronzeDagger").Select(p => p.Count).Distinct().Order());
        var each = Enumerable.Range(0, 8000).Select(_ => Populations.Roll("T each", rng).Count).ToList();
        Assert.InRange(each.Average(), 2.23, 2.27);
    }

    [Theory]
    [InlineData("5", 5, 5)]
    [InlineData("3d6", 3, 18)]
    [InlineData("1d65-1", 0, 64)]
    [InlineData("2d4+3", 5, 11)]
    [InlineData("5-15", 5, 15)]
    public void 擲骰字串(string text, int min, int max)
    {
        var rng = new Random(2);
        var rolls = Enumerable.Range(0, 5000).Select(_ => Dice.Roll(text, rng)).ToList();
        Assert.Equal((min, max), (rolls.Min(), rolls.Max()));
    }

    [Theory]
    [InlineData(10, 1)]
    [InlineData(15, 1)]
    [InlineData(16, 2)]
    [InlineData(21, 3)]
    [InlineData(49, 8)]
    public void 階級照深度(int z, int tier)
    {
        Assert.Equal(tier, ZoneManager.TierAt(z));
        Assert.Equal(tier * 5, new Zone { Z = z }.Level);
    }

    [Fact]
    public void 沒有那一階的表就用低一階的() => Assert.NotEmpty(Populations.Create("Loot", 8, new Random(1)));

    // ---- 堆疊、重量、價值 ----

    [Fact]
    public void 完全一樣的合成一疊_受傷的不合()
    {
        var bag = new Inventory();
        bag.Add(GameObjectFactory.Create("Club"));
        var pile = bag.Add(GameObjectFactory.Create("Club"));
        Assert.Equal(("棍棒 x2", 2, 10, 4.0), (pile.Name, pile.Count, pile.Weight, pile.Value));
        var dented = GameObjectFactory.Create("Club");
        dented.GetStat(Stats.Hitpoints)!.Penalty = 3;
        bag.Add(dented);
        Assert.Equal(2, bag.Objects.Count);
        bag.Add(GameObjectFactory.Create("BronzeDagger"));
        Assert.Equal(3, bag.Objects.Count);
    }

    [Fact]
    public void 一疊只裝備一個_丟下可以選幾個()
    {
        var g = Quiet(5);
        var clubs = GameObjectFactory.Create("Club");
        clubs.GetPart<Stacker>()!.Count = 5;
        g.Bag.Objects.Add(clubs);
        Assert.True(g.Equip(clubs, Body.Slots.First(s => s.Id == "LeftHand")));
        Assert.Equal((4, 1), (clubs.Count, g.Body.In("LeftHand")!.Count));
        g.Drop(clubs, 3);
        Assert.Equal(1, clubs.Count);
        Assert.Contains("你丟下了棍棒 x3。", g.Log);
        g.Drop(clubs);
        var onGround = Assert.Single(g.Zone.ObjectsAt(g.Player.X, g.Player.Y), o => o.Blueprint == "Club");
        Assert.Equal(4, onGround.Count);
        g.Unequip(Body.Slots.First(s => s.Id == "LeftHand"));
        Assert.Equal(1, Assert.Single(g.Bag.Objects, o => o.Blueprint == "Club").Count);
    }

    [Fact]
    public void 打地上的一疊只傷到一個()
    {
        var g = Quiet(5);
        var clubs = GameObjectFactory.Create("Club");
        clubs.GetPart<Stacker>()!.Count = 3;
        g.Zone.Add(clubs, 2, 2);
        Damage.Deal(clubs, 1000, g.Player);
        Assert.Equal(2, Assert.Single(g.Zone.ObjectsAt(2, 2), o => o.Blueprint == "Club").Count);
    }

    // ---- 別人的東西 ----

    [Fact]
    public void 拿村民箱子裡的東西_看到的人翻臉_拿到手就是自己的()
    {
        var g = Quiet(5);
        var (x, y) = (g.Player.X, g.Player.Y);
        var box = GameObjectFactory.Create("Chest", new Random(1));
        var item = box.GetPart<Inventory>()!.Objects[0];
        box.GetPart<Physics>()!.Owner = item.GetPart<Physics>()!.Owner = "村民";
        g.Zone.Add(box, x, y);
        Assert.False(g.WouldOffend(box));
        var villager = GameObjectFactory.Create("Villager");
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(villager, x + dx, y + dy);
        Assert.True(g.WouldOffend(box));
        g.TakeFrom(box, item);
        Assert.True(villager.GetPart<Brain>()!.Hostile);
        Assert.Equal("", item.Owner);
        Assert.False(g.WouldOffend(box));
    }

    [Fact]
    public void 村莊屋裡的箱子是村民的()
    {
        var g = new GameState(5);
        var chest = g.Zone.AllObjects().First(o => o.Blueprint == "Chest");
        Assert.Equal("村民", chest.Owner);
        Assert.All(chest.GetPart<Inventory>()!.Objects, o => Assert.Equal("村民", o.Owner));
    }

    // ---- 動作 ----

    public sealed class Bell : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
    {
        public int Rung { get; set; }

        public bool HandleEvent(GetActionsEvent e)
        {
            e.Add(new ObjectAction("Ring", 'L', "搖") { Use = true, Default = 5 });
            e.Add(new ObjectAction("Ring", 'Q', "重複的"));
            return true;
        }

        public bool HandleEvent(PerformActionEvent e)
        {
            if (e.Command != "Ring") return true;
            Rung++;
            e.Energy = ActionManager.ActionCost;
            return true;
        }
    }

    [Fact]
    public void 零件自己加動作_同名只留一個_字母撞到往後找()
    {
        var g = Quiet(5);
        var o = GameObjectFactory.Create("Club");
        var bell = o.AddPart(new Bell());
        g.Zone.Add(o, g.Player.X, g.Player.Y);
        var actions = g.ActionsFor(o);
        Assert.Equal(actions.Count, actions.Select(a => a.Key).Distinct().Count());
        Assert.Equal('M', Assert.Single(actions, a => a.Command == "Ring").Key);
        Assert.Equal("搖", g.UseOf(o)!.Text);
        Assert.Contains(o, g.UsableNearby);
        g.Perform(o, "Ring");
        Assert.Equal((1, 1L), (bell.Rung, g.TurnsSurvived));
        // 走遠就做不到
        g.Zone.Remove(o);
        g.Zone.Add(o, (g.Player.X + 40) % Zone.Width, g.Player.Y);
        g.Perform(o, "Ring");
        Assert.Equal(1, bell.Rung);
    }

    // ---- 舊存檔 ----

    [Fact]
    public void 第8版的存檔讀得進來_箭的支數與堆疊補上()
    {
        var g = Quiet(5);
        g.Bag.Objects.Add(GameObjectFactory.Create("Club"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-v8-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            // 照第 8 版的樣子改回去：沒有 Stacker、Commerce，支數在 Ammo，箭叫 StartingArrows，隨機物品用 ItemTag
            var text = File.ReadAllText(path)
                .Replace($"\"FormatVersion\":{SaveGame.FormatVersion}", "\"FormatVersion\":8")
                .Replace("\"Table\":\"Loot\"", "\"ItemTag\":\"Loot\"")
                .Replace("\"Blueprint\":\"WoodenArrow\"", "\"Blueprint\":\"StartingArrows\"")
                .Replace("{\"Type\":\"Ammo\",", "{\"Type\":\"Ammo\",\"Count\":\"13\",\"MinCount\":\"20\",\"MaxCount\":\"20\",");
            text = System.Text.RegularExpressions.Regex.Replace(text, ",\\{\"Type\":\"(Stacker|Commerce)\"[^}]*\\}", "");
            Assert.DoesNotContain("Stacker", text);
            File.WriteAllText(path, text);
            var back = SaveGame.Load(path)!;
            Assert.Equal(13, Assert.Single(back.Bag.Objects, o => o.Blueprint == "WoodenArrow").Count);
            back.Bag.Add(GameObjectFactory.Create("Club"));
            var clubs = Assert.Single(back.Bag.Objects, o => o.Blueprint == "Club");
            Assert.Equal((2, 4.0), (clubs.Count, clubs.Value));
        }
        finally { File.Delete(path); }
    }
}
