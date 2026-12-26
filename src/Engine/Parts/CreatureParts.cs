using System.Globalization;

namespace FantasyExploration.Engine;

// 大腦（照 Qud 的 Brain）：屬於哪一派、記著誰的恩怨、會不會閒晃。敵不敵對問 GameState 的 IsHostile、FeelingOf。
// 藍圖標籤 Restless 是每次無聊都去閒晃，Wanderer 是隨便亂走幾步（StrollSteps 是還要走幾步）的那一型，不管 Wanders。
// Faction 是派系的編號（Factions），空字串是沒有派系，對誰都是 0；Calm 是溫和（好感 −50～−1 當 0），Aggressive 是好戰（好感不到 50 一律最多 −50）。
// TargetId 是正在追殺誰（編號，看不到也照樣追；0 是沒有），Waiting 是打完之後接著打的；Locked 是目標就是冒險者；LostCount 是距離超過 80 累計幾次；
// ChaseTurns 是鎖定後沒打到目標、一直在追的行動次數；PathFails 是連續幾次找不到路；WaitTurns 是還要原地等幾次行動；
// Errand 是正要去做的閒事（GameState.VillageLife），ErrandX／ErrandY 是在哪一格；WanderX／WanderY 是正在閒晃的目標格，HomeX／HomeY 是出生的那一格（不閒晃的會走回去），-1 表示沒有
public sealed class Brain : Part, IHandle<TookDamageEvent>
{
    public string Faction { get; set; } = "";
    public bool Calm { get; set; }
    public bool Aggressive { get; set; }
    public int SightRadius { get; set; } = 8;
    public bool Wanders { get; set; } = true;

    // 冒險者當目標時記這個數，不用編號
    public const int PlayerTarget = -1;
    public int TargetId { get; set; }

    // 第 22 版以前的存檔只存 Locked，讀進來就是在追冒險者
    public bool Locked
    {
        get => TargetId == PlayerTarget;
        set
        {
            if (value) TargetId = PlayerTarget;
            else if (Locked) TargetId = 0;
        }
    }

    // 等候名單，存檔用：編號用 ; 分開
    private readonly List<int> waiting = new();
    public string Waiting
    {
        get => string.Join(';', waiting);
        set
        {
            waiting.Clear();
            waiting.AddRange(value.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse));
        }
    }

    public void Queue(int id)
    {
        if (id != TargetId && !waiting.Contains(id)) waiting.Add(id);
    }

    // 等候名單的第一個；沒有是 0
    public int Dequeue()
    {
        if (waiting.Count == 0) return 0;
        var id = waiting[0];
        waiting.RemoveAt(0);
        return id;
    }

    // 忘了在追誰
    public void ForgetTargets()
    {
        waiting.Clear();
        TargetId = LostCount = ChaseTurns = PathFails = WaitTurns = 0;
    }

    public int LostCount { get; set; }
    public int ChaseTurns { get; set; }
    public int PathFails { get; set; }
    public int WaitTurns { get; set; }
    public int WanderX { get; set; } = -1;
    public int WanderY { get; set; } = -1;
    public int HomeX { get; set; } = -1;
    public int HomeY { get; set; } = -1;
    public int StrollSteps { get; set; }
    public string Errand { get; set; } = "";
    public int ErrandX { get; set; } = -1;
    public int ErrandY { get; set; } = -1;

    private readonly List<Opinion> opinions = new();

    // 恩怨，存檔用：「對誰:種類:幾倍:第幾回合」用 ; 分開
    public string Opinions
    {
        get => string.Join(';', opinions.Select(o => FormattableString.Invariant($"{o.Target}:{o.Kind}:{o.Magnitude}:{o.Turn}")));
        set
        {
            opinions.Clear();
            foreach (var p in value.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')))
                opinions.Add(new Opinion(int.Parse(p[0]), Enum.Parse<OpinionKind>(p[1]), double.Parse(p[2], CultureInfo.InvariantCulture), long.Parse(p[3])));
        }
    }

    // 對 other 的恩怨合計；過期的不算
    public int OpinionOf(GameObject other, long now) =>
        other.Id == 0 ? 0 : opinions.Where(o => o.Target == other.Id && !o.Expired(now)).Sum(o => o.Points);

    public bool HasOpinion(GameObject other, OpinionKind kind) => other.Id != 0 && opinions.Any(o => o.Target == other.Id && o.Kind == kind);

    // 被誰意外傷過幾次，存檔用：「誰:幾次」用 ; 分開
    private readonly Dictionary<int, int> mishaps = new();
    public string Mishaps
    {
        get => string.Join(';', mishaps.Select(m => $"{m.Key}:{m.Value}"));
        set
        {
            mishaps.Clear();
            foreach (var p in value.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':'))) mishaps[int.Parse(p[0])] = int.Parse(p[1]);
        }
    }

    // 被 attacker 意外傷過幾次；hurt 是這次也算
    public int CountMishap(GameObject attacker, bool hurt)
    {
        var id = attacker.EnsureId();
        var times = mishaps.GetValueOrDefault(id) + (hurt ? 1 : 0);
        if (hurt) mishaps[id] = times;
        return times;
    }

    // 記一筆恩怨：同一種再發生就累加到上限，時間重新算；還在間隔內的不算（Brain.AddOpinion）
    public void AddOpinion(GameObject other, OpinionKind kind, long now, double magnitude = 1)
    {
        opinions.RemoveAll(o => o.Expired(now));
        var id = other.EnsureId();
        var (_, limit, cooldown) = Opinion.Rule(kind);
        if (opinions.FirstOrDefault(o => o.Target == id && o.Kind == kind) is not { } old)
        {
            opinions.Add(new Opinion(id, kind, Math.Min(limit, magnitude), now));
            return;
        }
        if (now - old.Turn < cooldown) return;
        opinions.Remove(old);
        opinions.Add(old with { Magnitude = Math.Min(limit, old.Magnitude + magnitude), Turn = now });
    }

    // 對 other 的壞印象全部忘掉（Brain.Forgive）
    public void Forgive(GameObject other)
    {
        if (other.Id != 0) opinions.RemoveAll(o => o.Target == other.Id && o.Points < 0);
    }

    // 被打立刻回神，不再等
    public bool HandleEvent(TookDamageEvent e)
    {
        WaitTurns = 0;
        return true;
    }
}

// 近戰武器（生物天生的爪牙也用這個，照 Qud 的 MeleeWeapon）：命中加值、穿透加值、力量修正最多算到多少、
// 每穿透一次的傷害範圍；兩顆骰以上的（戰鎚的 2d3）寫在 Damage，MinDamage、MaxDamage 跟著它走。
// 天生武器的力量上限是 1000，等於不限。判定見 MeleeCombat
public sealed class MeleeWeapon : Part
{
    // 不是武器的東西拿來打（Qud 的 PhysicalObject）：1d2、不吃力量加成，當棍算
    public static readonly MeleeWeapon Improvised = new() { Verb = "敲", MaxStrengthBonus = 0 };

    public string Verb { get; set; } = "打";
    // 種類（WeaponKinds）；直接問 WeaponKinds.Of，沒寫的它會補
    public WeaponKind Kind { get; set; }
    // 穿透用哪一項屬性；用逗號寫好幾項就取修正最高的。IgnoreStrength 是都不吃（Qud 的 Stat、WeaponIgnoreStrength）
    public string Stat { get; set; } = Stats.Strength;
    public bool IgnoreStrength { get; set; }

    // who 用它時的屬性修正，還沒跟上限比
    public int StatModOf(GameObject who) => IgnoreStrength ? 0
        : Stat.Split(',').Where(s => who.GetStat(s) != null).Select(s => (int?)who.StatMod(s)).Max() ?? 0;

    public int HitBonus { get; set; }
    public int PenBonus { get; set; }
    // 暴擊率多幾個 5%
    public int CritBonus { get; set; }
    public int MaxStrengthBonus { get; set; } = 1000;
    // 一下最多穿透幾次（Qud 的 MaxPenetration）；0 是不限
    public int MaxPenetrations { get; set; }
    // 要兩隻手拿（照 Qud 的 UsesTwoSlots，長矛）
    public bool UsesTwoSlots { get; set; }
    public int MinDamage { get; set; } = 1;
    public int MaxDamage { get; set; } = 2;

    private string damage = "";
    public string Damage
    {
        get => damage;
        set
        {
            damage = value;
            if (value != "") (MinDamage, MaxDamage) = Dice.Range(value);
        }
    }

    // 穿透一次的傷害
    public int RollDamage(Random rng) => damage != "" ? Dice.Roll(damage, rng) : rng.Next(MinDamage, MaxDamage + 1);
}

// 死了在原地留下屍體（照 Qud 的 Corpse）：屍體照 CorpseBlueprint 生，名稱是「某某的屍體」，顏色跟著死者
public sealed class Corpse : Part, IHandle<DeathEvent>
{
    public string CorpseBlueprint { get; set; } = "Corpse";

    // 屍體多重；照 Qud 的同類（狗 10、山羊 40、鬣狗人 40、人形 80）
    public int Weight { get; set; } = 5;

    // 留下屍體的機率（百分比，T4；照 Qud 的 Dog 100、Goat 10、Snapjaw 90、BaseHumanoid 90）
    public int Chance { get; set; } = 100;

    // 屍體切得到哪一種肉（藍圖名）；空的切不到
    public string Meat { get; set; } = "";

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
        var beast = Parent.GetPart<BeastLife>();
        if (corpse.GetPart<Physics>() is { } body) body.Weight = beast is { Young: true } ? Math.Max(1, Weight / 2) : Weight;
        if (Meat != "") corpse.AddPart(new Butcherable { Meat = Meat, Amount = beast is { Young: true } ? 1 : beast != null ? 2 : 1 });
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
