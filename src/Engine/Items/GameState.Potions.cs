namespace FantasyExploration.Engine;

// 用藥（照 Qud 的 Tonic）：喝、餵旁邊的人、拿藥打中、丟中都走 UsePotion
public sealed partial class GameState
{
    // 同時有幾種藥效還撐得住；再多就要擲體質，難度 16，每多一種加 3
    public const int TonicCapacity = 1, OverdoseSave = 16, OverdoseSavePerExtra = 3;

    // 讓 subject 中這瓶藥並用掉一瓶，回傳有沒有起作用；沒有作用的（沒有代謝）不會用掉。
    // 冒險者自己用的、看著別人用的，就認得這一種
    internal bool UsePotion(GameObject potion, GameObject actor, GameObject subject)
    {
        if (potion.GetPart<Tonic>() is not { } tonic || subject.IsDead) return false;
        var effect = TonicEffect.Of(tonic.Kind, rng);
        if (effect != null && !Accepts(subject, effect)) return false;

        var before = potion.PlainName;
        if (Witnessed(actor)) Understand(potion.Blueprint);
        Overdose(subject);
        if (effect != null) subject.ApplyEffect(effect);
        else DrinkNectar(subject);
        if (before != potion.PlainName) Log.Add($"你認出{before}是{potion.PlainName}。");
        RemoveOne(potion);
        return true;
    }

    private static bool Accepts(GameObject subject, Effect effect)
    {
        if (!effect.CanAffect(subject)) return false;
        var e = CanApplyEffectEvent.FromPool();
        e.Effect = effect;
        var ok = subject.FireEvent(e);
        e.Return();
        return ok;
    }

    // 身上已經有藥效時再用藥：每一個舊的各擲一次，沒過的那一個過量。新藥照常生效，所以要在掛上新藥之前做
    private void Overdose(GameObject subject)
    {
        var old = subject.Effects.OfType<TonicEffect>().ToList();
        if (old.Count < TonicCapacity) return;
        var difficulty = OverdoseSave + OverdoseSavePerExtra * (old.Count - TonicCapacity);
        foreach (var effect in old)
        {
            if (SavingThrow.Make(subject, Stats.Constitution, difficulty, rng, vs: "Overdose")) continue;
            subject.Say($"{subject.Name}體內的兩種藥起了衝突。", badFor: true);
            effect.Overdose(rng);
        }
    }

    // 古神漿：永久多 1 點屬性點；沒有屬性點的生物喝了沒事
    private void DrinkNectar(GameObject subject)
    {
        if (subject.GetStat(Stats.AP) is { } points) points.BaseValue++;
        if (subject == Player) AddLine($"你嚐到遠古生命的滋味。{LogColor.Mark('C', "你得到 1 點屬性點！")}");
    }

    // 用掉一個：一疊的少一個，最後一個從地上、背包或身上拿掉
    internal static void RemoveOne(GameObject o)
    {
        if (o.GetPart<Stacker>() is { Count: > 1 } pile) pile.Count--;
        else if (o.Zone is { } zone) zone.Remove(o);
        else if (o.Holder is { } holder)
        {
            if (holder.GetPart<Body>() is { } body && body.Equipped.FirstOrDefault(kv => kv.Value == o).Key is { } key) body.Equipped.Remove(key);
            holder.GetPart<Inventory>()?.Objects.Remove(o);
        }
    }

    // 自己喝，回傳花多少能量
    internal int DrinkPotion(GameObject potion)
    {
        var name = potion.PlainName;
        Log.Add($"你喝了{name}。");
        if (!UsePotion(potion, Player, Player)) Log.Add($"{name}對你沒有作用。");
        return ActionManager.ActionCost;
    }

    // 用在 (x, y) 的人身上：要在旁邊、不敵對、而且牠願意；花一個動作
    public void GivePotion(GameObject potion, int x, int y)
    {
        if (PlayerDead || OnWorldMap || !potion.HasPart<Tonic>()) return;
        if (WhyNotGive(potion, x, y, out var subject) is { } why) { Log.Add(why); return; }
        if (potion.Zone != null) Trespass(potion);
        var name = potion.PlainName;
        Log.Add($"你把{name}餵給{subject!.Name}。");
        if (!UsePotion(potion, Player, subject)) Log.Add($"{name}對{subject.Name}沒有作用。");
        Spend(ActionManager.ActionCost);
    }

    private string? WhyNotGive(GameObject potion, int x, int y, out GameObject? subject)
    {
        subject = null;
        if (Math.Max(Math.Abs(x - Player.X), Math.Abs(y - Player.Y)) > 1) return "只能用在旁邊的人身上。";
        if ((x, y) == (Player.X, Player.Y)) return "要自己喝，選「使用」。";
        subject = Zone.Inside(x, y) && Visible[x, y] ? Zone.CreatureAt(x, y) : null;
        if (subject == null) return "那裡沒有人。";
        return IsHostile(subject) || !potion.GetPart<Tonic>()!.WantedBy(subject) ? $"{subject.Name}不想讓你用藥。要用只能拿藥打牠。" : null;
    }

    // 丟中之後：沒穿透護甲就碎了；穿透生物就生效；打到別的東西、對方已經死了、沒有作用的，掉在地上還能撿。回傳藥還在不在
    internal bool ThrownPotionLeft(GameObject thrower, GameObject potion, GameObject victim, int penetrations)
    {
        if (!potion.HasPart<Tonic>()) return true;
        if (penetrations > 0) return !victim.IsCreature || !UsePotion(potion, thrower, victim);
        if (Witnessed(thrower, victim)) Log.Add($"{potion.PlainName}碎了。");
        return false;
    }
}
