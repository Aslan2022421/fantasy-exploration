namespace FantasyExploration.Engine;

// 走不開與數值下降的狀態（U3，出處：本機 Qud 2.0.213 的 Effects 同名類別）

// 卡住（Stuck）：想走開或近戰攻擊時擲力量，沒過就用掉那次行動、留在原地，過了就脫困。時間到、換區也脫困。
// 穿著塗了油的東西（標籤 Greased）不會卡住（Qud 的 Greased）
public sealed class StuckEffect : Effect, IHandle<LeavingCellEvent>, IHandle<StartingAttackEvent>, IHandle<EndTurnEvent>
{
    public int SaveTarget { get; set; } = 15;

    // 黏在哪一樣東西上（編號）：它沒了、不在旁邊了就脫困（Qud 的 DependsOn）；0 是沒有
    public int HeldBy { get; set; }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (HeldBy != 0 && Parent.Zone is { } zone && !GameState.Neighbors(Parent.X, Parent.Y).Append((Parent.X, Parent.Y))
                .Any(c => zone.ObjectsAt(c.Item1, c.Item2).Any(o => o.Id == HeldBy))) Parent.RemoveEffect(this);
        return true;
    }

    public override string Name => "卡住";
    public override string Details => "走開或攻擊之前要先掙脫。";
    public override string StartText => "卡住了！";
    public override string EndText => "脫困了。";
    public override EffectKind Kind => EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("☼", DfColor.White);
    public override bool BlocksMoving => true;
    public override bool EndsOnZoneChange => true;

    protected override bool Fits(GameObject target) => !target.HasEffect<StuckEffect>() && target.GetPart<Body>()?.Wears("Greased") != true;

    public bool HandleEvent(LeavingCellEvent e) => Struggle(e.Rng);
    public bool HandleEvent(StartingAttackEvent e) => Struggle(e.Rng);

    private bool Struggle(Random rng)
    {
        if (!SavingThrow.Make(Parent, Stats.Strength, SaveTarget, rng, vs: "Stuck"))
        {
            Parent.Say($"{Parent.Name}掙脫不開。");
            return false;
        }
        Parent.RemoveEffect(this);
        // 掙脫後網就破了（G6）：把黏住自己的那張蛛網從那一區拿掉
        if (HeldBy != 0 && Parent.Zone is { } zone)
            foreach (var c in GameState.Neighbors(Parent.X, Parent.Y).Append((Parent.X, Parent.Y)))
                if (zone.ObjectsAt(c.Item1, c.Item2).FirstOrDefault(o => o.Id == HeldBy && o.HasPart<Web>()) is { } web)
                {
                    zone.Remove(web);
                    if (Parent == Parent.FindGame()?.Player) Parent.FindGame()!.Log.Add("網破了。");
                    break;
                }
        return true;
    }
}

// 動不了（Immobilized）：不能走開、不能自己從倒地站起，攻擊與用東西照常；每次想走時擲敏捷，過了就掙脫。
// LinkedToProne：讓人扶起來就跟著解除
public sealed class ImmobilizedEffect : Effect, IHandle<LeavingCellEvent>
{
    public int SaveTarget { get; set; } = 20;
    public bool LinkedToProne { get; set; } = true;

    public override string Name => "動不了";
    public override string Details => "不能走開，也不能自己站起來。想走時有機會掙脫。";
    public override string StartText => "動不了了！";
    public override string EndText => "又能走動了。";
    public override EffectKind Kind => EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("∟", DfColor.DarkGray);
    public override bool CountsDown => false;
    public override bool BlocksMoving => true;

    protected override bool Fits(GameObject target) => !target.HasEffect<ImmobilizedEffect>();

    public bool HandleEvent(LeavingCellEvent e)
    {
        if (!SavingThrow.Make(Parent, Stats.Agility, SaveTarget, e.Rng, vs: "Immobilization"))
        {
            Parent.Say($"{Parent.Name}掙脫不開。");
            return false;
        }
        Parent.RemoveEffect(this);
        return true;
    }
}

// 混亂（Confused）：閃避值、心靈護甲各減 Level，感知、智力、魅力各減 MentalPenalty；亂走的部分在 GameState.Stumble。
// 已經混亂不再掛；清醒時忘了原本在追誰
public sealed class ConfusedEffect : Effect
{
    public int Level { get; set; } = 1;
    public int MentalPenalty { get; set; }

    public override string Name => "混亂";
    public override string Details => $"閃避值與心靈護甲 -{Level}{(MentalPenalty > 0 ? $"，感知、智力、魅力 -{MentalPenalty}" : "")}。行動常常不聽使喚。";
    public override string StartText => "混亂了！";
    public override string EndText => "不再混亂了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new(null, DfColor.LightRed);

    protected override bool Fits(GameObject target) => !target.HasEffect<ConfusedEffect>();

    public override void OnApply()
    {
        Shift(Stats.DV, -Level);
        Shift(Stats.MA, -Level);
        foreach (var stat in new[] { Stats.Perception, Stats.Intelligence, Stats.Charisma }) Shift(stat, -MentalPenalty);
    }

    public override void OnRemove()
    {
        if (Parent.GetPart<Brain>() is { } brain) brain.ForgetTargets();
    }
}

// 發抖（Shaken）：閃避值減 Level；又中時時間、等級取較大的
public sealed class ShakenEffect : Effect
{
    public int Level { get; set; } = 1;

    public override string Name => "發抖";
    public override string Details => $"閃避值 -{Level}。";
    public override string StartText => "發抖了。";
    public override string EndText => "不再發抖了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<ShakenEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        old.Unshift();
        old.Level = Math.Max(old.Level, Level);
        old.OnApply();
        return false;
    }

    public override void OnApply() => Shift(Stats.DV, -Level);
}

// 羞恥（Shamed）：閃避值、感知、魅力、命中減 Penalty，迅捷減 SpeedPercent %。預設值照 Qud；已經有就不再掛
public sealed class ShamedEffect : Effect
{
    public int Penalty { get; set; } = 4;
    public int SpeedPercent { get; set; } = 10;

    public override string Name => "羞恥";
    public override string Details => $"閃避值、命中、感知、魅力 -{Penalty}，迅捷 -{SpeedPercent}%。";
    public override int ToHit => -Penalty;
    public override string StartText => "羞恥得抬不起頭。";
    public override string EndText => "不再羞恥了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new(";", DfColor.Red);

    protected override bool Fits(GameObject target) => !target.HasEffect<ShamedEffect>();

    public override void OnApply()
    {
        foreach (var stat in new[] { Stats.DV, Stats.Perception, Stats.Charisma }) Shift(stat, -Penalty);
        Shift(Stats.Speed, -Parent.Stat(Stats.Speed) * SpeedPercent / 100);
    }
}

// 跛腳（Hobbled）：移動速度減半；又中取較久的
public sealed class HobbledEffect : Effect
{
    public override string Name => "跛腳";
    public override string Details => "移動速度減半。";
    public override string StartText => "跛腳了！";
    public override string EndText => "不再跛腳了。";
    public override EffectKind Kind => EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("☼", DfColor.Red);

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<HobbledEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }

    public override void OnApply() => Shift(Stats.MoveSpeed, -Parent.Stat(Stats.MoveSpeed) / 2);
}

// 失明（Blind）：冒險者什麼都看不到（GameState.UpdateFov），命中與閃避不變；又中取較久的
public sealed class BlindEffect : Effect
{
    public override string Name => "失明";
    public override string Details => "什麼都看不到。";
    public override string StartText => "失明了！";
    public override string EndText => "又看得見了。";
    public override EffectKind Kind => EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<BlindEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }

    public override void OnApply() => Parent.FindGame()?.SightChanged(Parent);
    public override void OnRemove() => Parent.FindGame()?.SightChanged(Parent);
}

// 破甲，掛在生物身上的（ShatterArmor）：護甲值減 Penalty；又中時扣的加上去、時間取較久的。沒有護甲的不會中
public sealed class ShatterArmorEffect : Effect
{
    public int Penalty { get; set; } = 1;

    public override string Name => "破甲";
    public override string Details => $"護甲值 -{Penalty}。";
    public override string StartText => "的護甲破了！";
    public override string EndText => "的護甲復原了。";
    public override EffectKind Kind => EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("X", DfColor.LightBlue);

    protected override bool Fits(GameObject target) => target.ArmorValue > 0;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<ShatterArmorEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        old.Unshift();
        old.Penalty += Penalty;
        old.OnApply();
        return false;
    }

    public override void OnApply() => Shift(Stats.AV, -Penalty);
}

// 破甲，掛在那件護甲上的（ShatteredArmor）：那一件的護甲值減 Amount，最多減到 0；又中時加上去、時間取較久的
public sealed class ShatteredArmorEffect : Effect
{
    public int Amount { get; set; } = 1;

    public override string Name => "破甲";
    public override string Details => $"這件護甲的護甲值 -{Amount}。";

    protected override bool Fits(GameObject target) => target.WornArmorValue > 0 && !ItemMods.Has(target, ItemMods.Sturdy);

    public override bool Merge(GameObject target)
    {
        var old = target.GetEffect<ShatteredArmorEffect>();
        Amount = Math.Min(Amount, target.WornArmorValue);
        if (old == null) return true;
        old.Amount += Amount;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }

    public override void OnApply()
    {
        if (Parent.FindGame() is { } game && Parent.Holder == game.Player)
            game.Log.Add($"你的{Parent.FullName}破了，護甲值 -{Amount}。");
    }
}
