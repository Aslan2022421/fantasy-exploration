namespace FantasyExploration.Engine;

// 生物的體溫（自訂）：平常 25，夾在 −10000～10000。第一次改變時才掛上這個零件，
// 所以物品、地板、植物沒有體溫、不會燒，舊存檔裡的生物也用預設 25。
// 每回合結束往 25 靠近；外來的加熱加完超過 50 才乘（100−抗熱）%。體溫 350 以上就著火，低於 350 就熄
public sealed class Thermal : Part, IHandle<EndTurnEvent>
{
    public const int Normal = 25, Min = -10000, Max = 10000, BurningAt = 350;
    public const int WarmThreshold = 50, CoolWithin = 5, CoolPercent = 2, MinCool = 5;

    public int Temperature { get; set; } = Normal;

    // 這一回合冷卻前的體溫：著火傷害要用回合開始的體溫算，才不會剛好 350 度冷卻後就沒傷
    internal int BeforeCool { get; private set; } = Normal;

    // 現在幾度；沒有這個零件就是平常的 25
    public static int Of(GameObject o) => o.GetPart<Thermal>()?.Temperature ?? Normal;

    // 直接改體溫（不經抗熱：熾血藥水、拍火、打滾、過量用），第一次改變才掛上零件
    public static void Change(GameObject o, int delta)
    {
        if (!o.IsCreature || o.IsDead || delta == 0) return;
        var thermal = o.GetPart<Thermal>() ?? o.AddPart(new Thermal());
        thermal.Temperature = Math.Clamp(thermal.Temperature + delta, Min, Max);
        thermal.SyncFire();
    }

    // 拍火、打滾：降溫但不低於 25
    public static void Cool(GameObject o, int amount) => Change(o, -Math.Min(amount, Math.Max(0, Of(o) - Normal)));

    // 外來的加熱（營火、地上的火把、拿火把打人、噴火機關）：熾血藥水藥效中全擋掉；
    // 加完超過 50 才乘（100−抗熱）%，正的捨去小數、負的進位；抗熱 100 是 0
    public static void Heat(GameObject o, int amount)
    {
        if (!o.IsCreature || o.IsDead || amount <= 0 || o.HasEffect<BlazeEffect>()) return;
        if (Of(o) + amount > WarmThreshold)
        {
            var r = o.Stat(Stats.HeatResistance);
            if (r >= 100) amount = 0;
            else if (r > 0) amount = Math.Max(0, (int)Math.Floor(amount * (100 - r) / 100.0));
            else if (r < 0) amount = (int)Math.Ceiling(amount * (100 - r) / 100.0);
        }
        if (amount > 0) Change(o, amount);
    }

    // 體溫 350 以上就著火，低於 350 就熄
    internal void SyncFire()
    {
        if (Parent.IsDead) return;
        if (Temperature >= BurningAt)
        {
            if (!Parent.HasEffect<BurningEffect>()) Parent.ApplyEffect(new BurningEffect { Duration = Effect.Indefinite });
        }
        else if (Parent.GetEffect<BurningEffect>() is { } burning) Parent.RemoveEffect(burning);
    }

    // 每回合結束往 25 靠近：差距在 5 以內不動，不然靠近差距的 2%（捨去），最少 5
    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.IsDead) return true;
        BeforeCool = Temperature;
        var gap = Temperature - Normal;
        if (Math.Abs(gap) > CoolWithin)
        {
            var step = Math.Max(MinCool, Math.Abs(gap) * CoolPercent / 100);
            Temperature = Math.Clamp(Temperature - Math.Sign(gap) * step, Min, Max);
        }
        SyncFire();
        return true;
    }
}
