namespace FantasyExploration.Engine;

// 效果的性質（照 Qud 的 Effect.TYPE_*）：決定哪些東西會中，以及能不能靠治療解除
[Flags]
public enum EffectKind
{
    None = 0,
    Mental = 1,         // 要有腦
    Metabolic = 2,      // 要會進食
    Respiratory = 4,    // 要會呼吸
    Circulatory = 8,    // 要有血
    Movement = 16,      // 要有能動的身體
    Negative = 32,
    Removable = 64,
}

// 地圖上的記號：Glyph 是 null 表示只換顏色；Always 是一直換，不是每 60 格畫面閃一小段
public readonly record struct EffectMark(string? Glyph, DfColor Color, bool Always = false);

// 狀態效果（照 Qud 的 Effect）。它也是零件：掛在物件上、聽事件、公開屬性自動存檔，跟其他零件一樣。
// 新效果：class XxxEffect : Effect，覆寫 Name、Details、Kind；要改數值在 OnApply 裡呼叫 Shift，拿掉時會自動退回；
// 要讓牠不能動，覆寫 BlocksAction；每次輪到自己要做的事（擲抵抗、扣血）處理 TurnStartingEvent。掛上去用 GameObject.ApplyEffect
public abstract class Effect : Part
{
    public const int Indefinite = 9999;

    // 剩幾回合；Indefinite 不會減
    public int Duration { get; set; } = 1;

    // 改了哪些數值、改多少（「Agility:-4;MoveSpeed:-10」），存檔用
    public string Shifts { get; set; } = "";

    // 名字是空的就不顯示
    public abstract string Name { get; }
    public virtual string Details => "";
    public virtual EffectKind Kind => EffectKind.None;
    public virtual EffectMark? Mark => null;

    // 每次輪到自己行動之前少 1（沒有腦的東西在回合結束少 1）；自己寫倒數的效果改成 false
    public virtual bool CountsDown => true;

    // 冒險者不在、那一區停住的回合，回來時要不要一次扣掉
    public virtual bool CountsWhileSuspended => false;

    // ---- 掛著的時候身體怎麼樣；各處只問 GameObject 的 CannotAct、IsMobile、DodgeValue，不認個別效果 ----

    // 不能行動：輪到牠就跳過（ActionManager），也不能說話
    public virtual bool BlocksAction => false;

    // 走不開（人還能動）：跟牠換位置、扶不扶得起來都看這個；想走的時候能不能掙脫寫在 LeavingCellEvent
    public virtual bool BlocksMoving => false;

    // 換了一區就解除（卡住的東西留在原地）
    public virtual bool EndsOnZoneChange => false;

    // 閃避值當 0
    public virtual bool ZeroesDodge => false;

    // 打中牠的穿透加值與上限多多少（睡著）
    public virtual int PenetrationTaken => 0;

    // 牠近戰、射箭的命中多多少（可以是負的，照 Qud 的 GetToHitModifierEvent）
    public virtual int ToHit => 0;

    // 不自然回血，其他治療只有一半（中毒、生病）
    public virtual bool StopsHealing => false;

    // 掛上、拿掉時寫在名字後面的一句（「狼」＋「昏迷了！」）；空的就不寫
    public virtual string StartText => "";
    public virtual string EndText => "";

    // 種類以外的條件，例如沒有腳的不會倒
    protected virtual bool Fits(GameObject target) => true;

    // 正要掛到 target 上。已經有同一種時怎麼疊由各效果決定：改原有的那一個並回傳 false，就不會再掛一個
    public virtual bool Merge(GameObject target) => true;

    // 剛掛上、剛拿掉（讀檔放回來時不會呼叫）
    public virtual void OnApply() { }
    public virtual void OnRemove() { }

    // 改一項數值，效果消失時自動退回；同一項再改一次就累加
    protected void Shift(string stat, int amount)
    {
        if (amount == 0 || Parent.GetStat(stat) is not { } s) return;
        Add(s, amount);
        var all = ParseShifts();
        all[stat] = all.GetValueOrDefault(stat) + amount;
        Shifts = string.Join(';', all.Where(kv => kv.Value != 0).Select(kv => $"{kv.Key}:{kv.Value}"));
    }

    internal void Unshift()
    {
        foreach (var (stat, amount) in ParseShifts())
            if (Parent.GetStat(stat) is { } s) Add(s, -amount);
        Shifts = "";
    }

    private static void Add(Statistic s, int amount) => s.Bonus += amount;

    private Dictionary<string, int> ParseShifts() => Shifts.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split(':')).ToDictionary(p => p[0], p => int.Parse(p[1]));

    // 這種東西會不會中（照 Qud 的 Effect.CanEffectTypeBeAppliedTo）
    internal bool CanAffect(GameObject o) => Fits(o) && KindFits(o);

    private bool KindFits(GameObject o) =>
        (Kind & (EffectKind.Mental | EffectKind.Metabolic | EffectKind.Respiratory | EffectKind.Circulatory | EffectKind.Movement)) == 0
        || (o.IsCreature
            && !(Kind.HasFlag(EffectKind.Mental) && o.HasTag("Mindless"))
            && !(Kind.HasFlag(EffectKind.Metabolic) && o.HasTag("NoMetabolism"))
            && !(Kind.HasFlag(EffectKind.Respiratory) && o.HasTag("Breathless"))
            && !(Kind.HasFlag(EffectKind.Circulatory) && o.HasTag("Bloodless")));
}

// 要掛上一個效果之前：送給要中的東西，零件回傳 false 就掛不上
public sealed class CanApplyEffectEvent : MinEvent<CanApplyEffectEvent>
{
    public Effect Effect { get; set; } = null!;
    public override void Reset() => Effect = null!;
}
