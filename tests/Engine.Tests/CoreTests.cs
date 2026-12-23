using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class CoreTests
{
    public CoreTests() => TestData.Load();

    private sealed class HalveDamage : Part, IHandle<TakeDamageEvent>
    {
        public bool HandleEvent(TakeDamageEvent e) { e.Damage /= 2; return true; }
    }

    // 只有 Active 時才要聽受傷事件
    private sealed class Toggle : Part, IHandle<TakeDamageEvent>
    {
        public bool Active { get; set; }
        public int Seen { get; private set; }
        public override bool WantEvent(int id) => Active && base.WantEvent(id);
        public bool HandleEvent(TakeDamageEvent e) { Seen++; return true; }
    }

    private static void Hit(GameObject o, int damage)
    {
        var e = TakeDamageEvent.FromPool();
        e.Attacker = o;
        e.Damage = damage;
        o.FireEvent(e);
        e.Return();
    }

    [Fact]
    public void 事件依掛上的順序經過要聽的零件_生命記在減損()
    {
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.RemovePart(wolf.GetPart<Physics>()!);
        wolf.AddPart(new HalveDamage());
        wolf.AddPart(new Physics());
        Hit(wolf, 6);
        var hp = wolf.GetStat(Stats.Hitpoints)!;
        Assert.Equal(3, hp.Penalty);
        Assert.Equal(5, hp.Value);
    }

    [Fact]
    public void WantEvent_改了之後清快取才生效()
    {
        var o = new GameObject { Blueprint = "test" };
        var t = o.AddPart(new Toggle());
        Hit(o, 1);
        Assert.Equal(0, t.Seen);
        t.Active = true;
        o.FlushWantEventCache();
        Hit(o, 1);
        Assert.Equal(1, t.Seen);
    }

    [Fact]
    public void 事件物件放回池子後清空_下次拿到同一個()
    {
        var a = TakeDamageEvent.FromPool();
        a.Damage = 9;
        a.Return();
        var b = TakeDamageEvent.FromPool();
        Assert.Same(a, b);
        Assert.Equal(0, b.Damage);
        b.Return();
    }

    [Fact]
    public void 不同種事件編號不同()
    {
        Assert.NotEqual(TakeDamageEvent.TypeID, DeathEvent.TypeID);
        Assert.NotEqual(EnteringCellEvent.TypeID, ObjectCreatedEvent.TypeID);
    }

    [Fact]
    public void 藍圖繼承_同名零件覆寫屬性_移除零件_數值合併()
    {
        var wolf = GameObjectFactory.Create("Wolf");
        Assert.Equal("狼", wolf.Name);
        Assert.Equal("Beasts", wolf.GetPart<Brain>()!.Faction);
        Assert.Equal(100, wolf.Stat(Stats.MoveSpeed)); // 藍圖沒寫，用一般生物的（Qud 的野狗也是）
        Assert.Equal(2, wolf.Stat(Stats.AV));
        Assert.Equal(100, wolf.Stat(Stats.Speed));
        Assert.Equal(8, wolf.Stat(Stats.Hitpoints));
        Assert.True(wolf.IsCreature);
        var me = GameObjectFactory.Create("Adventurer");
        Assert.Null(me.GetPart<Brain>());
        Assert.Null(me.GetPart<Corpse>());
        Assert.True(me.HasTag("Player"));
    }

    [Fact]
    public void 打死之後離開地圖並留下有名字的屍體()
    {
        var z = new Zone();
        var wolf = GameObjectFactory.Create("Wolf");
        z.Add(wolf, 3, 3);
        Hit(wolf, 100);
        Assert.Null(wolf.Zone);
        var left = Assert.Single(z.ObjectsAt(3, 3));
        Assert.Equal("狼的屍體", left.Name);
    }

    [Fact]
    public void 傷勢文字照剩下的生命比例()
    {
        var o = GameObjectFactory.Create("Adventurer");
        var hp = o.GetStat(Stats.Hitpoints)!;
        hp.BaseValue = 16;
        hp.Penalty = 0;
        Assert.Equal("完好", o.WoundLevel);
        hp.Penalty = 1;
        Assert.Equal("輕傷", o.WoundLevel);
        hp.Penalty = 6;
        Assert.Equal("受傷", o.WoundLevel);
        hp.Penalty = 11;
        Assert.Equal("重傷", o.WoundLevel);
        hp.Penalty = 14;
        Assert.Equal("瀕死", o.WoundLevel);
    }

    [Fact]
    public void 隨機地面字照亂數挑_同一個種子一樣()
    {
        var a = GameObjectFactory.Create("DirtMarks", new Random(3)).GetPart<Render>()!.RenderString;
        var b = GameObjectFactory.Create("DirtMarks", new Random(3)).GetPart<Render>()!.RenderString;
        Assert.Equal(a, b);
        Assert.Contains(a, ".,`'");
    }
}
