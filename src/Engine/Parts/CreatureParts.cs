namespace FantasyExploration.Engine;

// 大腦（照 Qud 的 Brain）：敵不敵對、友不友好（都不是就是中立）、看多遠；敵對的看得到冒險者就追過去打，看不到就隨意走動。
// Group 是「同一群」的記號（村民和村長同一個村子）：群內的人會跟著翻臉、會擋住同伴的箭線；空字串表示沒有群
public sealed class Brain : Part
{
    public bool Hostile { get; set; }
    public bool Friendly { get; set; }
    public int SightRadius { get; set; } = 8;
    public bool Wanders { get; set; } = true;
    public string Group { get; set; } = "";
}

// 近戰武器（生物天生的爪牙也用這個，照 Qud 的 MeleeWeapon）：命中加值、穿透加值、力量修正最多算到多少、
// 每穿透一次的傷害範圍。天生武器的力量上限是 1000，等於不限。判定見 MeleeCombat
public sealed class MeleeWeapon : Part
{
    public string Verb { get; set; } = "打";
    public int HitBonus { get; set; }
    public int PenBonus { get; set; }
    public int MaxStrengthBonus { get; set; } = 1000;
    public int MinDamage { get; set; } = 1;
    public int MaxDamage { get; set; } = 2;
}

// 死了在原地留下屍體（照 Qud 的 Corpse）：屍體照 CorpseBlueprint 生，名稱是「某某的屍體」，顏色跟著死者
public sealed class Corpse : Part, IHandle<DeathEvent>
{
    public string CorpseBlueprint { get; set; } = "Corpse";

    public bool HandleEvent(DeathEvent e)
    {
        var zone = Parent.Zone;
        if (zone == null || !GameObjectFactory.Has(CorpseBlueprint)) return true;
        var corpse = GameObjectFactory.Create(CorpseBlueprint);
        var r = corpse.GetPart<Render>();
        if (r != null)
        {
            r.DisplayName = Parent.Name + "的屍體";
            r.Color = Parent.GetPart<Render>()?.Color ?? r.Color;
        }
        zone.Add(corpse, Parent.X, Parent.Y);
        return true;
    }
}

// 樓梯：往下或往上通到同一個位置的另一層（照 Qud 的 StairsDown、StairsUp）
public sealed class StairsDown : Part { }
public sealed class StairsUp : Part { }
