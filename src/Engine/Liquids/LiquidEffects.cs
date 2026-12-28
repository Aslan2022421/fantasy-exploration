namespace FantasyExploration.Engine;

// 沾在身上、東西上的液體（照 Qud 的 LiquidCovered、LiquidStained）：裡面是哪些成分、幾份
public abstract class LiquidEffect : Effect
{
    // 沒有上限的容器，不掛在任何東西上，只拿來算混合與份數
    public LiquidVolume Liquid { get; } = new() { MaxVolume = int.MaxValue };

    // 存檔用
    public int Volume { get => Liquid.Volume; set => Liquid.Volume = value; }
    public string Contents { get => Liquid.Contents; set => Liquid.Contents = value; }

    protected LiquidEffect() => Duration = Indefinite;
    public override bool CountsDown => false;

    // 一疊拆成兩疊：照數量分（WasUnstackedFrom）；分到 0 份的就乾了
    internal static void Divide(GameObject taken, GameObject left)
    {
        foreach (var mine in taken.Effects.OfType<LiquidEffect>().ToList())
        {
            if (left.Effects.FirstOrDefault(e => e.GetType() == mine.GetType()) is not LiquidEffect other) continue;
            var whole = other.Volume;
            mine.Volume = whole * taken.Count / (taken.Count + left.Count);
            other.Volume = whole - mine.Volume;
            if (mine.Volume <= 0) taken.RemovePart(mine);
            if (other.Volume <= 0) left.RemovePart(other);
        }
    }

    // 乾了、洗掉之後，背包裡跟一樣的併回一疊
    public override void OnRemove()
    {
        if (Parent.Holder?.GetPart<Inventory>() is { } bag && bag.Objects.Contains(Parent) && Parent.MergeInto(bag.Objects) != null) bag.Objects.Remove(Parent);
    }
}

// 沾著：每回合每一份各自滴到地上、乾掉、染在東西上，或洗掉一份染上的，沒了就消失。
// FromCell 是還站在沾到的那一灘裡，不會乾也不會再多沾；著火的人沾到會降溫（樹液反而更旺），火把沾到不易燃的會熄
public sealed class LiquidCoveredEffect : LiquidEffect, IHandle<EndTurnEvent>
{
    public bool FromCell { get; set; }

    public override string Name => Short;
    public override string Details => $"身上有 {Volume} 份{Liquid.LiquidName}，會慢慢滴掉、乾掉，也可以用水清潔。{(Liquid.Mean(l => l.Combustibility) >= 50 ? "著火時會燒得更旺。" : "")}";

    // 沾著別的東西時閃它的顏色；只有水不閃
    public override EffectMark? Mark => Liquid.Primary is { Cleans: false } p ? new(null, p.Color) : null;

    internal string Short => Liquid.Primary is not { } p ? "" : Liquid.Parts.Count == 1 && p.Smeared != "" ? p.Smeared : $"沾著{Liquid.LiquidName}";

    // 從 from 取 amount 份沾到 o 身上；已經沾著的就混在一起，超過沾得住的流到地上
    public static void Cover(GameObject o, LiquidVolume from, int amount, bool fromCell = false)
    {
        if (!LiquidVolume.Wets(o)) return;
        var fresh = new LiquidCoveredEffect { FromCell = fromCell };
        if (fresh.Liquid.Take(from, amount) <= 0) return;
        fresh.Liquid.Chill(o);
        if (o.GetEffect<LiquidCoveredEffect>() is not { } cover)
        {
            o.ApplyEffect(fresh);
            cover = fresh;
        }
        else
        {
            cover.Liquid.Take(fresh.Liquid, fresh.Volume);
            cover.FromCell &= fromCell;
            cover.Spill(cover.Volume - cover.Liquid.Holdable(o));
        }
        o.GetPart<Torch>()?.GotWet();
    }

    // 濺到血這類：憑空多出來的
    public static void Cover(GameObject o, string contents, int amount) => Cover(o, new LiquidVolume { MaxVolume = int.MaxValue, Contents = contents, Volume = amount }, amount);

    // 滴到腳下（在背包裡就是主人腳下）
    internal void Spill(int amount)
    {
        if (amount <= 0) return;
        if (Parent?.GroundSpot() is { } at) at.zone.Spill(Liquid, amount, at.x, at.y);
        else Liquid.Use(amount);
    }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.GroundSpot() is not { } at) return true;
        Liquid.Chill(Parent);
        if (Parent.IsDead && Parent.IsCreature) return true;
        var pool = at.zone.PoolAt(at.x, at.y);
        if (FromCell && pool?.Contents == Contents) return true;
        FromCell = false;
        var stained = Parent.GetEffect<LiquidStainedEffect>();
        var drip = Liquid.Mean(l => l.Fluidity);
        var stain = Parent.IsCreature ? 0 : Liquid.Mean(l => l.Staining);
        var cleanse = stained != null ? Liquid.Mean(l => l.Cleansing) : 0;
        var dry = pool?.Volume >= LiquidVolume.WadingDepth ? 0 : Liquid.Mean(l => l.Evaporativity);
        int drips = 0, stains = 0, dries = 0, cleansed = 0;
        for (var i = 0; i < Volume; i++)
        {
            if (e.Rng.Next(100) < cleanse) cleansed++;
            if (e.Rng.Next(100) < drip) drips++;
            else if (e.Rng.Next(100) < stain) stains++;
            else if (e.Rng.Next(100) < dry) dries++;
        }
        // 在世界地圖上趕路：一格是好幾個時辰，全都乾了（Qud 一次算完）
        if (at.zone.IsWorldMap)
        {
            var parts = drip + stain + cleanse + dry;
            (stains, drips, dries) = (parts > 0 ? Volume * stain / parts : 0, Volume, 0);
        }
        Liquid.Lose(dries, l => l.Evaporativity);
        var left = Liquid.Lose(stains, l => l.Staining);
        Spill(Math.Min(drips, Volume));
        if (left.Volume > 0) LiquidStainedEffect.Stain(Parent, left);
        if (cleansed > 0) stained!.Cleanse(cleansed);
        if (Volume <= 0) Parent.RemoveEffect(this);
        return true;
    }
}

// 染上：只有東西會，不會自己掉，要用水清潔（沾著水時也會慢慢洗掉）。沾著同一種液體時看不出來
public sealed class LiquidStainedEffect : LiquidEffect
{
    public override string Name => Short;
    public override string Details => "用水清潔就洗得掉。";
    internal string Short => Liquid.Primary is not { } p || Parent?.GetEffect<LiquidCoveredEffect>()?.Liquid.Parts.Any(x => x.Liquid == p) == true ? "" : $"染了{p.DisplayName}";

    public static void Stain(GameObject o, LiquidVolume from)
    {
        if (o.GetEffect<LiquidStainedEffect>() is { } old)
        {
            old.Liquid.Take(from, from.Volume);
            return;
        }
        var fresh = new LiquidStainedEffect();
        fresh.Liquid.Take(from, from.Volume);
        o.ApplyEffect(fresh);
    }

    internal void Cleanse(int amount)
    {
        Liquid.Use(amount);
        if (Volume <= 0) Parent.RemoveEffect(this);
    }
}
