namespace FantasyExploration.Engine;

// 大腦（照 Qud 的 Brain）：敵不敵對、友不友好（都不是就是中立）、會不會閒晃。
// 藍圖標籤 Restless 是每次無聊都去閒晃，Wanderer 是隨便亂走幾步（StrollSteps 是還要走幾步）的那一型，不管 Wanders。
// Group 是「同一群」的記號（村民和村長同一個村子）：群內的人會跟著翻臉、會擋住同伴的箭線；空字串表示沒有群。
// Locked 是鎖定冒險者了（看不到也照樣追）、LostCount 是距離超過 80 累計幾次；
// ChaseTurns 是鎖定後沒打到冒險者、一直在追的行動次數；PathFails 是連續幾次找不到路；WaitTurns 是還要原地等幾次行動；
// WanderX／WanderY 是正在閒晃的目標格，HomeX／HomeY 是出生的那一格（不閒晃的會走回去），-1 表示沒有
public sealed class Brain : Part, IHandle<TookDamageEvent>
{
    public bool Hostile { get; set; }
    public bool Friendly { get; set; }
    public int SightRadius { get; set; } = 8;
    public bool Wanders { get; set; } = true;
    public string Group { get; set; } = "";
    public bool Locked { get; set; }
    public int LostCount { get; set; }
    public int ChaseTurns { get; set; }
    public int PathFails { get; set; }
    public int WaitTurns { get; set; }
    public int WanderX { get; set; } = -1;
    public int WanderY { get; set; } = -1;
    public int HomeX { get; set; } = -1;
    public int HomeY { get; set; } = -1;
    public int StrollSteps { get; set; }

    // 被打立刻回神，不再等
    public bool HandleEvent(TookDamageEvent e)
    {
        WaitTurns = 0;
        return true;
    }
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

    // 屍體多重；照 Qud 的同類（狗 10、山羊 40、鬣狗人 40、人形 80）
    public int Weight { get; set; } = 5;

    // 留下屍體的機率（百分比，T4；照 Qud 的 Dog 100、Goat 10、Snapjaw 90、BaseHumanoid 90）
    public int Chance { get; set; } = 100;

    public bool HandleEvent(DeathEvent e)
    {
        var zone = Parent.Zone;
        if (zone == null || !GameObjectFactory.Has(CorpseBlueprint)) return true;
        // 被燒死（Fire、Heat）的不留屍體
        if (Parent.LastDamageTags.Contains(DamageTags.Fire) || Parent.LastDamageTags.Contains(DamageTags.Heat)) return true;
        var rng = zone.World?.Game?.Actions.Rng ?? Random.Shared;
        if (Chance <= 0 || (Chance < 100 && rng.Next(100) >= Chance)) return true;
        var corpse = GameObjectFactory.Create(CorpseBlueprint);
        var r = corpse.GetPart<Render>();
        if (r != null)
        {
            r.DisplayName = Parent.Name + "的屍體";
            r.Color = Parent.GetPart<Render>()?.Color ?? r.Color;
        }
        if (corpse.GetPart<Physics>() is { } body) body.Weight = Weight;
        zone.Drop(corpse, Parent.X, Parent.Y);
        return true;
    }
}

// 樓梯：往下或往上通到同一個位置的另一層（照 Qud 的 StairsDown、StairsUp）
public sealed class StairsDown : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction("Descend", 'A', "下樓") { Reach = 0, Use = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == "Descend") e.Game.Climb(down: true);
        return true;
    }
}

public sealed class StairsUp : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction("Ascend", 'A', "上樓") { Reach = 0, Use = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == "Ascend") e.Game.Climb(down: false);
        return true;
    }
}
