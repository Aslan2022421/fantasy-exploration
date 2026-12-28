namespace FantasyExploration.Engine;

// 一格裡的一團氣體（照本機 Qud 2.0.213 的 XRL.World.Parts.Gas）：每回合結束變淡，有時分一些到旁邊，淡了就散掉。
// 噴孢菇的孢子是現在唯一的一種，碰到的作用（GasFungalSpores）也寫在這裡。
// 簡化：會滲過牆的（Seeping）、不會變淡的（Stable）、等級、風都沒有做；有第二種氣體時再把作用拆成自己的零件
public sealed class Gas : Part, IHandle<EndTurnEvent>
{
    // 濃度到這裡以下就不再變淡，改成每回合有機率整團散掉（ProcessGasBehavior）
    public const int ThinDensity = 10, VanishPercent = 50;

    // 每回合有多少機率往旁邊分；分的時候挑 1～4 次方向，每次分 1～30（不超過剩下的濃度）
    public const int SpreadPercent = 25, MostSpreads = 4, MostSpread = 30;

    // 沾上孢子持續幾回合（GasFungalSpores.ApplyGas）
    public const int LeastTurns = 2, MostTurns = 5;

    // 藍圖標籤：不怕孢子（Qud 的 ImmuneToFungus）
    public const string ImmuneTag = "ImmuneToFungus";

    // 地圖上輪流畫的四個字，一秒一輪，每一團錯開（Gas.Render）
    public static readonly string[] Glyphs = { "░", "▒", "▓", "█" };
    public int GlyphOffset() => glyphOffset;
    private readonly int glyphOffset = Random.Shared.Next(Glyphs.Length);

    public int Density { get; set; } = 100;

    // 誰噴的（編號）；牠自己不受影響
    public int CreatorId { get; set; }
    public GameObject? Creator => CreatorId == 0 ? null : Parent.Zone?.CreatureWithId(CreatorId);

    public bool HandleEvent(EndTurnEvent e)
    {
        Tick(e.Rng);
        return true;
    }

    // 過 turns 回合。不只一回合時（冒險者在世界地圖上趕路）只分一次，其餘的只算變淡
    internal void Tick(Random rng, int turns = 1)
    {
        if (Parent.Zone is not { } zone) return;
        if (Density > ThinDensity)
        {
            Density -= rng.Next(1, 4);
            if (rng.Next(100) < SpreadPercent) Spread(zone, rng);
        }
        if (turns > 1) Density -= rng.Next(turns, turns * 3 + 1);
        if (Density <= 0 || (Density <= ThinDensity && rng.Next(100) < VanishPercent))
        {
            zone.Remove(Parent);
            return;
        }
        foreach (var o in zone.ObjectsAt(Parent.X, Parent.Y).Where(o => o.IsCreature).ToList()) Touch(o, rng);
    }

    // 往隨機方向分：牆、關著的門、樹擋得住，不出這一區。那一格有同一種就併進去，沒有才另成一團
    private void Spread(Zone zone, Random rng)
    {
        var around = GameState.Directions;
        for (var left = rng.Next(1, MostSpreads + 1); left > 0 && Density > 0; left--)
        {
            var (dx, dy) = around[rng.Next(around.Length)];
            int x = Parent.X + dx, y = Parent.Y + dy;
            if (!Zone.Inside(x, y) || zone.BlocksGas(x, y)) continue;
            var amount = rng.Next(1, Math.Min(Density, MostSpread) + 1);
            Density -= amount;
            if (zone.ObjectsAt(x, y).Select(o => o.GetPart<Gas>()).FirstOrDefault(SameKind) is { } there)
            {
                there.Density += amount;
                if (there.CreatorId == 0) there.CreatorId = CreatorId;
            }
            else Release(Parent.Blueprint, zone, x, y, amount, CreatorId, Color, rng);
        }
    }

    // 同一種而且同色才併在一起（IsGasMergeable）
    private bool SameKind(Gas? other) => other != null && other.Parent.Blueprint == Parent.Blueprint && other.Color == Color;

    private DfColor Color => Parent.GetPart<Render>()!.Color;

    // 在一格放出一團
    public static void Release(string blueprint, Zone zone, int x, int y, int density, int creator, DfColor color, Random rng)
    {
        var cloud = GameObjectFactory.Create(blueprint, rng);
        var gas = cloud.GetPart<Gas>()!;
        (gas.Density, gas.CreatorId) = (density, creator);
        cloud.GetPart<Render>()!.Color = color;
        zone.Add(cloud, x, y);
    }

    // 有東西走進來，或每回合結束還待在裡面：沾上孢子。
    // 沒做：Qud 接著擲體質（難度 10），沒過就感染，2400～3600 回合後在身上長出真菌；解藥要的液體與佔住裝備欄的部位都還沒有
    internal void Touch(GameObject who, Random rng)
    {
        if (Affects(who)) who.ApplyEffect(new SporesEffect { Duration = rng.Next(LeastTurns, MostTurns + 1), Owner = Creator });
    }

    private static readonly SporesEffect Sample = new();

    // 噴孢菇自己不怕（SporePuffer 擋掉 ApplySpores）
    private bool Affects(GameObject who) => who is { IsCreature: true, IsDead: false } && (CreatorId == 0 || who.Id != CreatorId)
        && who.GetStat(Stats.Constitution) != null && !who.HasPart<SporePuffer>() && who.BlueprintTag(ImmuneTag) == null && Sample.CanAffect(who);

    // 尋路時多難走（GasFungalSpores 的 GetNavigationWeightEvent、GetAdjacentNavigationWeightEvent）：智力 7 以上的看濃度，不怕的不避；
    // 其他的一律 10。隔壁那一格也稍微避開
    internal int WeightFor(GameObject mover, bool beside)
    {
        if (mover.GetStat(Stats.Intelligence) is { Value: <= 6 }) return beside ? 2 : 10;
        if (!Affects(mover)) return 0;
        var density = Stepped(Density);
        return beside ? Math.Min(density / 10 + 4, 16) : Math.Min(density / 2 + 20, 80);
    }

    // 濃度取 5 的倍數，餘 2 以上進位（IComponent.StepValue）
    private static int Stepped(int value) => value % 5 is var rest && rest >= 2 ? value - rest + 5 : value - rest;
}

// 沾滿孢子（照 Qud 的 SporeCloudPoison）：每回合結束受 1 點傷害。又沾上就重算剩幾回合
public sealed class SporesEffect : WoundEffect, IHandle<EndTurnEvent>
{
    // 孢子的等級是 1，傷害是「1 與等級取小的」
    public const int DamageEachTurn = 1;

    public override string Name => "沾滿孢子";
    public override string Details => $"每回合受 {DamageEachTurn} 點傷害。";
    public override EffectKind Kind => EffectKind.Metabolic | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("α", DfColor.LightMagenta);

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<SporesEffect>() is not { } old) return true;
        (old.Duration, old.Owner) = (Duration, Owner);
        return false;
    }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Duration > 0) Hurt(DamageEachTurn, Owner is { } who ? $"被{who.PlainName}的孢子傷到" : "被孢子傷到", DamageTags.Poison);
        return true;
    }
}
