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
        return true;
    }

    public void RemoveEffect(Effect effect)
    {
        if (!parts.Contains(effect)) return;
        effect.Unshift();
        RemovePart(effect);
        effect.OnRemove();
    }

    // 治療之類：解除符合條件的全部效果，回傳解除了幾個
    public int RemoveEffects(Func<Effect, bool> match)
    {
        var gone = Effects.Where(match).ToList();
        foreach (var e in gone) RemoveEffect(e);
        return gone.Count;
    }

    // 過了一回合：會自己倒數的各少 1，歸零的拿掉
    internal void CountDownEffects() => CountDown(1, e => e.CountsDown);

    // 那一區停住 turns 回合之後又開始跑
    internal void ThawEffects(int turns) => CountDown(turns, e => e.CountsWhileSuspended);

    private void CountDown(int turns, Func<Effect, bool> which)
    {
        foreach (var e in Effects.ToList())
        {
            if (which(e) && e.Duration is > 0 and not Effect.Indefinite) e.Duration = Math.Max(0, e.Duration - turns);
            if (e.Duration <= 0) RemoveEffect(e);
        }
    }

    // 寫一行訊息；冒險者看不到這裡就不寫
    public void Say(string message)
    {
        if (Zone?.World?.Game is { } game && Zone == game.Zone && (this == game.Player || game.Visible[X, Y])) game.Log.Add(message);
    }
}
