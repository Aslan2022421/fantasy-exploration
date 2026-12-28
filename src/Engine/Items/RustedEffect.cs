namespace FantasyExploration.Engine;

// 生鏽（D7-4，照 Qud 的 Rusted）：只有金屬的東西（標籤 Metal）會。名字加「（生鏽）」、價值剩 1%、不能裝備，畫成暗紅色；
// 再鏽一次就變成灰。要讓東西生鏽叫 GameState.Rust，它會處理一疊、卸下與第二次；修好叫 GameObject.Repair
public sealed class RustedEffect : BustedEffect
{
    public override string Name => "生鏽";
    public override string Details => "不能裝備，功能停掉了。再鏽一次就會變成灰。";
    public override EffectMark? Mark => new(null, DfColor.Red, Always: true);

    // 上過漆的不會生鏽（ModLacquered）
    protected override bool Fits(GameObject target) => CanRust(target) && !target.IsRusted;

    public static bool CanRust(GameObject o) => !o.IsCreature && o.BlueprintTag("Metal") != null && !ItemMods.Has(o, ItemMods.Lacquered);
}

// 打中就可能讓對方身上的金屬生鏽（照 Qud 的 RustOnHit）：掛在生物或武器上。每次打中做 Amount 次，每次有 Chance（%）
// 從背包與身上均抽一樣東西，抽到不會生鏽的就算了
public sealed class RustOnHit : Part, IHandle<AttackHitEvent>
{
    public int Chance { get; set; } = 15;
    public string Amount { get; set; } = "1";

    public bool HandleEvent(AttackHitEvent e)
    {
        if (e.Target.FindGame() is not { } game) return true;
        for (var times = Dice.Roll(Amount, e.Rng); times > 0; times--)
        {
            if (e.Rng.Next(100) >= Chance) continue;
            var carried = (e.Target.GetPart<Body>()?.Equipped.Values.Distinct() ?? Enumerable.Empty<GameObject>())
                .Concat(e.Target.GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>()).ToList();
            if (carried.Count > 0) game.Rust(carried[e.Rng.Next(carried.Count)]);
        }
        return true;
    }
}
