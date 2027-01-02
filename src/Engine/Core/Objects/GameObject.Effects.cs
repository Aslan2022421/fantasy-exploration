namespace FantasyExploration.Engine;

// 身上的狀態效果（照 Qud 的 GameObject.ApplyEffect、RemoveEffect、CleanEffects）
public sealed partial class GameObject
{
    public IEnumerable<Effect> Effects => parts.OfType<Effect>();

    public T? GetEffect<T>() where T : Effect => GetPart<T>();
    public bool HasEffect<T>() where T : Effect => GetPart<T>() != null;

    // 掛上一個效果；這種東西不會中、有零件拒絕、或併進原有的那一個，都不會再掛上去。回傳有沒有起作用
    public bool ApplyEffect(Effect effect)
    {
        if (IsDead && IsCreature || !effect.CanAffect(this)) return false;
        var e = CanApplyEffectEvent.FromPool();
        e.Effect = effect;
        var allowed = FireEvent(e);
        e.Return();
        if (!allowed) return false;
        if (!effect.Merge(this)) return true;
        AddPart(effect);
        effect.OnApply();
        FindGame()?.EffectApplied(this, effect);
        if (effect.StartText != "") Say(Name + effect.StartText, badFor: effect.Kind.HasFlag(EffectKind.Negative));
        if (effect.Kind.HasFlag(EffectKind.Negative)) FindGame()?.InterruptedBy(this, effect);
        return true;
    }

    // 有效果讓牠不能行動
    public bool CannotAct => Effects.Any(e => e.BlocksAction);

    // 打中牠的穿透多多少，近戰、弓箭、投擲都算
    public int PenetrationTaken => Effects.Sum(e => e.PenetrationTaken);

    // 牠近戰、射箭的命中多多少
    public int ToHitFromEffects => Effects.Sum(e => e.ToHit);

    // 走得動：不是長在地上的、沒有不能行動、也沒有走不開（照 Qud 的 IsMobile）
    public bool IsMobile => !(IsCompanion && IsOverburdened) && !Rooted && !Effects.Any(e => e.BlocksAction || e.BlocksMoving);

    // 中毒、生病時不會自然回血
    public bool HealsNaturally => !Effects.Any(e => e.StopsHealing);

    // 治療（自然回血以外的，照 Qud 的 Heal）：中毒、生病時只有一半，捨去小數。回傳實際回了幾點
    public int Heal(int amount)
    {
        if (!HealsNaturally) amount /= 2;
        if (amount <= 0 || GetStat(Stats.Hitpoints) is not { Penalty: > 0 } hp) return 0;
        var healed = Math.Min(amount, hp.Penalty);
        hp.Penalty -= healed;
        return healed;
    }

    // 丟掉下一次行動（照 Qud 的 ForfeitTurn）：攢好的能量歸零
    internal void ForfeitTurn()
    {
        if (GetStat(Stats.Energy) is { } energy) energy.BaseValue = Math.Min(energy.BaseValue, 0);
    }

    public void RemoveEffect(Effect effect)
    {
        if (!parts.Contains(effect)) return;
        effect.Unshift();
        RemovePart(effect);
        if (effect.EndText != "") Say(Name + effect.EndText, goodFor: effect.Kind.HasFlag(EffectKind.Negative) || effect is ProneEffect);
        effect.OnRemove();
    }

    // 治療之類：解除符合條件的全部效果，回傳解除了幾個
    public int RemoveEffects(Func<Effect, bool> match)
    {
        var gone = Effects.Where(match).ToList();
        foreach (var e in gone) RemoveEffect(e);
        return gone.Count;
    }

    // 修好（照 Qud 的 RepairedEvent）：壞掉、生鏽一起解除，在背包裡就跟一樣的併成一疊。回傳有沒有東西要修；
    // 生命不會補回來（Qud 也沒有）
    public bool Repair()
    {
        if (RemoveEffects(e => e is BustedEffect) == 0) return false;
        if (Holder?.GetPart<Inventory>() is { } bag && bag.Objects.Remove(this)) bag.Add(this);
        return true;
    }

    // 過了一回合：會自己倒數的各少 1，歸零的拿掉
    internal void CountDownEffects() => CountDown(1, e => e.CountsDown);

    // 那一區停住 turns 回合之後又開始跑
    internal void ThawEffects(int turns) => CountDown(turns, e => e.CountsWhileSuspended);

    private void CountDown(int turns, Func<Effect, bool> which)
    {
        if (!HasPart<Effect>()) return;
        foreach (var e in Effects.ToList())
        {
            if (which(e) && e.Duration is > 0 and not Effect.Indefinite) e.Duration = Math.Max(0, e.Duration - turns);
            if (e.Duration <= 0) RemoveEffect(e);
        }
    }

    // 寫一行訊息；冒險者看不到這裡就不寫。對牠好或壞的照 GameState.ColorFor 上色
    public void Say(string message, bool goodFor = false, bool badFor = false)
    {
        if (Zone?.World?.Game is { } game && Zone == game.Zone && (this == game.Player || game.Visible[X, Y])) 
            game.AddLine(LogColor.Mark(game.ColorFor(goodFor ? this : null, badFor ? this : null), message));
    }
}
