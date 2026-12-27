namespace FantasyExploration.Engine;

// 液體碰到身體與東西（照 Qud 的 LiquidVolume.ProcessContact、ProcessExposure 與 BaseLiquid.ObjectEnteredCell）
public sealed partial class LiquidVolume
{
    // 滑倒與黏住的難度最高到多少
    public const int HardestSave = 24;

    // 身體算幾個部位：沾得住多少、怎麼分到各部位用。遠程、投擲、身邊那幾格不是身體
    private static readonly string[] BodyParts = Body.Slots
        .Where(s => s.Type != "Missile" && s.Id is not (Body.ThrownSlot or Body.FloatingSlot)).Select(s => s.Id).ToArray();

    // 沾得到的：生物與拿得起來的東西；牆、家具、地面不沾
    internal static bool Wets(GameObject o) => o.IsCreature ? !o.IsDead : o.GetPart<Physics>()?.Takeable == true;

    // 照比例平均；混了好幾種時最少算 1（Qud 的 GetLiquidFluidity 這一類都這樣算）
    internal int Mean(Func<Liquid, int> of)
    {
        var parts = Parts;
        if (parts.Count == 1) return of(parts[0].Liquid);
        var sum = parts.Sum(p => of(p.Liquid) * p.Permille);
        return sum == 0 ? 0 : sum < 0 ? sum / Whole : Math.Max(sum / Whole, 1);
    }

    // 某種成分有幾份
    private int AmountOf(int permille) => (int)((long)Volume * permille / Whole);

    // 踩上去會滑、會黏的難度：份數越多越難，越往上加得越慢
    public int SlipDifficulty(Liquid l, int permille) => Math.Min(HardestSave, l.SlipBase + (int)Liquid.DiminishingReturns(AmountOf(permille), l.SlipScale));
    public int StickDifficulty(Liquid l, int permille) => Math.Min(HardestSave, l.StickBase + (int)Liquid.DiminishingReturns(AmountOf(permille), l.StickScale));

    // 會不會滑：到了涉水的深度就不滑，黏怪這類（標籤 Slimewalking）不怕滑也不怕黏
    private bool SlipsOn(Liquid l) => IsPool && l.Slippery && Volume < WadingDepth;
    private static bool SureFooted(GameObject o) => o.BlueprintTag("Slimewalking") != null;

    // 有東西踩進這一灘：每種成分各自看會不會滑、會不會黏。回傳踩到哪一種滑了（滑一格由 GameState 做）
    internal Liquid? StepOn(GameObject o, Random rng)
    {
        if (!IsPool || Empty || SureFooted(o)) return null;
        Liquid? slipped = null;
        foreach (var (l, permille) in Parts)
        {
            if (SlipsOn(l) && !SavingThrow.Make(o, Stats.Agility, SlipDifficulty(l, permille), rng, vs: "Slip")) slipped ??= l;
            else if (l.Sticky)
            {
                // 力量、敏捷取高的那一項
                var stat = o.StatMod(Stats.Agility) > o.StatMod(Stats.Strength) ? Stats.Agility : Stats.Strength;
                var difficulty = StickDifficulty(l, permille);
                if (!SavingThrow.Make(o, stat, difficulty, rng, vs: "Stuck"))
                    o.ApplyEffect(new StuckEffect { Duration = l.StickTurns, SaveTarget = difficulty, HeldBy = Parent.EnsureId() });
            }
        }
        return slipped;
    }

    // 尋路時多難走（BaseLiquid.GetNavigationWeight）；smart 是冒險者與聰明的生物
    internal int NavigationWeight(GameObject mover, bool smart)
    {
        var most = 0;
        foreach (var (l, permille) in Parts)
        {
            var w = 0;
            if (l.Filthy) w = smart ? 3 : 2;
            else if (SureFooted(mover) || !(l.Slippery || l.Sticky)) w = 0;
            else if (smart && SlipsOn(l)) w = Math.Max(SlipDifficulty(l, permille) / 3, 2);
            else if (smart && l.Sticky) w = Math.Max(StickDifficulty(l, permille) / 2, 2);
            else w = 2;
            most = Math.Max(most, w);
        }
        return most;
    }

    // ---- 沾上 ----

    // 最多能沾到多少份（GetMaximumLiquidExposure）：生物是力量＋體質＋部位數，東西照重量
    public static int Exposure(GameObject o) => o.IsCreature
        ? Math.Max(o.Stat(Stats.Strength) + o.Stat(Stats.Constitution) + (o.HasPart<Body>() ? BodyParts.Length : 0), 1)
        : (int)Math.Round(Math.Max(Liquid.DiminishingReturns((o.GetPart<Physics>()?.Weight ?? 0) * o.Count, 1), 1));

    internal int Holdable(GameObject o) => Exposure(o) * Mean(l => l.Adsorbence) / 100;

    // 回合結束時還站在、放在這一灘裡的
    private void TouchHere(Random rng)
    {
        if (Empty || Parent.Zone is not { IsWorldMap: false } zone || zone.ObjectsAt(Parent.X, Parent.Y) is not { Count: > 1 } here) return;
        List<GameObject>? wet = null;
        foreach (var o in here)
            if (o != Parent && Wets(o)) (wet ??= new()).Add(o);
        foreach (var o in wet ?? new()) Contact(o, rng);
    }

    // o 碰到這些液體：沾多少看有多少份，站著先沾到腳上的，水深、倒下就沾得更多；游泳時全身與背包都會溼。
    // poured 是倒在他身上，只用 amount 份。回傳用掉幾份
    internal int Contact(GameObject o, Random rng, bool poured = false, int amount = -1)
    {
        if (Empty || !Wets(o)) return 0;
        if (!poured && o.GetEffect<LiquidCoveredEffect>() is { FromCell: true } same)
        {
            if (same.Contents == Contents) return 0;
            same.FromCell = false;
        }
        var before = Volume;
        if (amount < 0) amount = Volume;
        if (!poured && Volume >= WadingDepth && (Volume >= SwimmingDepth || o.Swims)) Soak(o, amount, rng);
        else if (o.IsCreature) Splash(o, amount, rng, poured);
        else
        {
            var got = poured ? amount : Splashed(0.2, amount, rng);
            Smear(o, Math.Min(got, Holdable(o)), poured);
        }
        return before - Volume;
    }

    // 沾上 most 份；已經沾著一樣的就只補差的
    private void Smear(GameObject o, int most, bool poured)
    {
        if (o.GetEffect<LiquidCoveredEffect>() is { } now && now.Contents == Contents) most -= now.Volume;
        if (most > 0 && !Empty) LiquidCoveredEffect.Cover(o, this, most, fromCell: !poured);
    }

    // 游泳：先是身體，再是身上穿的、背包裡的，直到用掉一半為止
    private void Soak(GameObject o, int amount, Random rng)
    {
        var floor = Volume / 2;
        var got = Math.Min(Math.Min(Exposure(o), floor), amount);
        Smear(o, got, poured: false);
        amount -= got;
        var gear = (o.GetPart<Body>()?.Equipped.Values.Distinct() ?? Enumerable.Empty<GameObject>()).OrderBy(_ => rng.Next());
        var bag = (o.GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>()).Where(i => i.Weight != 0).OrderBy(_ => rng.Next());
        foreach (var item in gear.Concat(bag).ToList())
        {
            if (Volume < floor || amount <= 0) return;
            got = Math.Min(Math.Min(Holdable(item), Volume / 2), amount);
            if (got <= 0) continue;
            Smear(item, got, poured: false);
            amount -= got;
        }
    }

    // 碰到的份數：share 是平常碰得到幾成，越深越多
    private static int Splashed(double share, int amount, Random rng)
    {
        share *= 1 + amount / 300.0;
        var most = share >= 1 ? amount : (int)(amount * share);
        var percent = amount + most;
        if (percent >= 100) return Math.Min(amount, most);
        var got = 0;
        for (var i = 0; i < amount && got < most; i++)
            if (rng.Next(100) < percent) got++;
        return got;
    }

    // 沒游泳的生物：分到各部位，那個部位穿著東西就沾在那件上，剩下的沾在身上
    private void Splash(GameObject o, int amount, Random rng, bool poured)
    {
        var own = poured ? Math.Max(amount / 2, 1) : 0;
        var got = poured ? amount : Splashed(o.HasEffect<ProneEffect>() ? 0.4 : 0.3, amount, rng);
        if (got <= 0) return;
        var holdable = Holdable(o);
        got -= own;
        if (o.GetPart<Body>() is { } body)
        {
            var room = new Dictionary<string, int>();
            var hit = new Dictionary<string, int>();
            var placed = 0;
            void Spread(IEnumerable<string> slots, int count)
            {
                foreach (var slot in slots)
                    room[slot] = body.Equipped.TryGetValue(slot, out var worn) ? Holdable(worn) : Math.Max(Exposure(o) / BodyParts.Length, 1);
                var (total, full) = (room.Values.Sum(), 0);
                full = total - hit.Values.Sum();
                for (; count > 0 && full > 0; count--)
                {
                    var roll = rng.Next(total);
                    var slot = room.First(r => (roll -= r.Value) < 0).Key;
                    if (hit.GetValueOrDefault(slot) >= room[slot]) continue;
                    hit[slot] = hit.GetValueOrDefault(slot) + 1;
                    placed++;
                    full--;
                }
            }
            if (!poured) Spread(new[] { "Feet" }, got);
            var chance = poured ? 100 : (Volume - 100) / 2;
            if (got > placed && chance > 0)
                Spread(BodyParts.Where(s => !room.ContainsKey(s)).ToList(), chance >= 100 ? got : Enumerable.Range(0, got - placed).Count(_ => rng.Next(100) < chance));
            foreach (var (slot, n) in hit)
                if (body.Equipped.TryGetValue(slot, out var worn))
                {
                    got -= n;
                    Smear(worn, n, poured);
                }
        }
        Smear(o, Math.Min(got + own, holdable), poured);
    }

    // 沾著的液體讓體溫往 25 靠（ProcessExposure）：著火時淋水降溫，易燃的（樹液）反而燒得更旺
    internal void Chill(GameObject o)
    {
        if (!o.IsCreature || Empty) return;
        var gap = Thermal.Normal - Thermal.Of(o);
        if (gap == 0) return;
        var burning = o.HasEffect<BurningEffect>();
        var fuel = Mean(l => l.Combustibility);
        var strength = Liquid.DiminishingReturns(Math.Min(Volume, Exposure(o)), 8);
        if (burning && fuel >= 50)
        {
            Thermal.Change(o, (int)(strength * fuel / 50));
            return;
        }
        var change = gap * strength / 4;
        if (Math.Abs(change) > Math.Abs(gap)) change = gap;
        if (burning) change *= (change > 0 ? 100 + fuel : 100 - fuel) / 100.0;
        change *= Mean(l => l.ThermalConductivity) / 100.0;
        Thermal.Change(o, Math.Abs(change) > Math.Abs(gap) ? gap : (int)change);
    }

    // ---- 清潔 ----

    // 拿來清潔行不行（UsableForCleaning）：純的要是水這類，混了別的要夠乾淨
    internal bool CleanEnough => Parts is { Count: > 0 } p && p.Any(x => x.Liquid.Cleans) && (p.Count == 1 || Mean(l => l.Cleansing) >= 2);
    public bool CanClean => !Empty && !Sealed && CleanEnough;
}
