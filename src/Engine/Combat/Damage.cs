namespace FantasyExploration.Engine;

// 傷害的標記（照 Qud 的 Damage.Attributes）：一份傷害可以同時有好幾個，決定抗性與死因
public static class DamageTags
{
    public const string Fire = "Fire", Heat = "Heat";
    public const string Cold = "Cold", Ice = "Ice", Freeze = "Freeze";
    public const string Acid = "Acid";
    public const string Exhaustion = "Exhaustion";
    public const string Electric = "Electric", Shock = "Shock", Lightning = "Lightning";
    public const string Poison = "Poison", Bleeding = "Bleeding", Asphyxiation = "Asphyxiation";
    public const string Falling = "Falling", Collision = "Collision", Drain = "Drain", Bite = "Bite";
    // 投擲（S9）：投出去的東西帶 Thrown；不是專門投擲物的東西再加 Blunt（算鈍擊）
    public const string Thrown = "Thrown", Blunt = "Blunt";

    // 護甲、閃避、抗性以外的減傷都擋不了；IgnoreResist 是不算抗性
    public const string Unavoidable = "Unavoidable", IgnoreResist = "IgnoreResist";

    // 被彈回來的（ReflectDamage），不會再彈一次
    public const string Reflected = "Reflected";

    // 不是故意的（死因寫「意外」）
    public const string Accidental = "Accidental";
}

// 造成傷害的共同流程（照 Qud 的 Physics.ProcessTakeDamage、DamageResistStatBlueprint.AdjustDamage）：
// 先算抗性，再依序問被打的、攻擊的、武器、最後再問一次被打的，任何一個都可以改數字或回傳 false 取消；
// 然後扣生命，死了就寫訊息、給經驗
public static class Damage
{
    public static readonly (string Stat, string Name, string[] Tags)[] Resistances =
    {
        (Stats.HeatResistance, "抗熱", new[] { DamageTags.Fire, DamageTags.Heat }),
        (Stats.ColdResistance, "抗寒", new[] { DamageTags.Cold, DamageTags.Ice, DamageTags.Freeze }),
        (Stats.AcidResistance, "抗酸", new[] { DamageTags.Acid }),
        (Stats.ElectricResistance, "抗電", new[] { DamageTags.Electric, DamageTags.Shock, DamageTags.Lightning }),
    };

    // 對 target 造成傷害，回傳實際扣了多少。report 在扣生命之前呼叫（傷害已經算定），訊息才會排在「死了」前面
    public static int Deal(GameObject target, int amount, GameObject? attacker = null, IEnumerable<string>? tags = null,
        GameObject? weapon = null, Action<int>? report = null)
    {
        var all = tags?.ToHashSet() ?? new HashSet<string>();
        amount = target.TakesNoDamage ? 0 : Resist(target, amount, all);
        if (!Ask<BeforeApplyDamageEvent>(target) || (attacker != null && !Ask<DealingDamageEvent>(attacker))
            || (weapon != null && weapon != attacker && !Ask<DealingDamageEvent>(weapon)) || !Ask<LateBeforeApplyDamageEvent>(target))
            amount = 0;
        amount = Math.Max(0, amount);
        report?.Invoke(amount);
        if (amount == 0) return 0;

        target.SplitForDamage();
        var zone = target.Zone;
        var (x, y) = (target.X, target.Y);
        target.LastDamageTags = all;
        var e = TakeDamageEvent.FromPool();
        e.Attacker = attacker!;
        e.Damage = amount;
        target.FireEvent(e);
        e.Return();
        var game = zone?.World?.Game;
        // 受傷的數字只記看得到的生物
        if (game != null && zone == game.Zone && target.IsCreature && (target == game.Player || game.Visible[x, y]))
            game.Hurts.Add(new HurtMark(target, x, y, amount, target.GetStat(Stats.Hitpoints)?.BaseValue ?? 0));
        if (zone != null && attacker != null) game?.PropertyHit(target, attacker, all.Contains(DamageTags.Accidental), (zone, x, y));
        if (target.IsDead) game?.Died(target, attacker, zone);
        else if (game != null && target == game.Player) game.CheckLowHpWarning();
        return amount;

        bool Ask<T>(GameObject o) where T : DamageStepEvent<T>, new()
        {
            var step = DamageStepEvent<T>.FromPool();
            (step.Target, step.Attacker, step.Weapon, step.Tags, step.Damage) = (target, attacker, weapon, all, amount);
            var ok = o.FireEvent(step);
            amount = step.Damage;
            step.Return();
            return ok;
        }
    }

    // 傷害 ×（100−抗性）÷ 100：正的捨去小數，抗性不到 100 至少受 1 點；負的加重、進位。碰到兩種抗性就各乘一次
    public static int Resist(GameObject target, int amount, IReadOnlySet<string> tags)
    {
        if (tags.Contains(DamageTags.IgnoreResist)) return amount;
        foreach (var (stat, _, kinds) in Resistances)
        {
            var r = target.Stat(stat);
            if (amount <= 0 || r == 0 || !kinds.Any(tags.Contains)) continue;
            var scaled = amount * (100 - r) / 100.0;
            amount = r > 0 ? (int)Math.Floor(scaled) : (int)Math.Ceiling(scaled);
            if (r is > 0 and < 100) amount = Math.Max(1, amount);
        }
        return amount;
    }

    // 死因：照標記，前面的先算（順序照 Qud）；沒有對得上的標記就是「被某某殺死」
    public static string DeathCause(IReadOnlySet<string> tags, GameObject? killer)
    {
        var by = killer?.Name;
        var accident = tags.Contains(DamageTags.Accidental) ? "意外" : "";
        (string Tag, string Verb)[] passive =
        {
            (DamageTags.Fire, "燒死"), (DamageTags.Heat, "烤死"), (DamageTags.Cold, "凍死"), (DamageTags.Ice, "凍死"),
            (DamageTags.Freeze, "凍死"), (DamageTags.Electric, "電死"), (DamageTags.Shock, "電死"), (DamageTags.Lightning, "電死"),
            (DamageTags.Acid, "溶解"), (DamageTags.Poison, "毒死"),
        };
        foreach (var (tag, verb) in passive)
            if (tags.Contains(tag)) return $"{accident}被{by}{verb}";
        if (tags.Contains(DamageTags.Bleeding)) return by == null ? "流血至死" : $"因為{by}而流血至死";
        if (tags.Contains(DamageTags.Asphyxiation)) return by == null ? "窒息而死" : $"因為{by}而窒息";
        if (tags.Contains(DamageTags.Drain)) return $"被{by}吸乾生命";
        if (tags.Contains(DamageTags.Collision)) return $"{accident}被{by}撞死";
        if (tags.Contains(DamageTags.Falling)) return "摔死";
        if (tags.Contains(DamageTags.Exhaustion)) return "累死";
        if (tags.Contains(DamageTags.Bite)) return $"被{by}咬死";
        return by == null ? "你死了" : $"{accident}被{by}殺死";
    }
}

// 扣生命之前問的幾道；Damage 可以改，Tags 是這份傷害的標記
public abstract class DamageStepEvent<T> : MinEvent<T> where T : DamageStepEvent<T>, new()
{
    public GameObject Target { get; set; } = null!;
    public GameObject? Attacker { get; set; }
    public GameObject? Weapon { get; set; }
    public IReadOnlySet<string> Tags { get; set; } = new HashSet<string>();
    public int Damage { get; set; }

    public override void Reset()
    {
        Target = null!;
        Attacker = Weapon = null;
        Tags = new HashSet<string>();
        Damage = 0;
    }
}

// 送給被打的（最先、最後各一次），以及攻擊的與武器
public sealed class BeforeApplyDamageEvent : DamageStepEvent<BeforeApplyDamageEvent> { }
public sealed class DealingDamageEvent : DamageStepEvent<DealingDamageEvent> { }
public sealed class LateBeforeApplyDamageEvent : DamageStepEvent<LateBeforeApplyDamageEvent> { }
