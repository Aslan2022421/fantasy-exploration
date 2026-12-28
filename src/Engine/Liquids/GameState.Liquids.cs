namespace FantasyExploration.Engine;

// 踩到、喝到、濺到液體時發生的事；用水清潔、倒在自己身上
public sealed partial class GameState
{
    // ---- 踩上去 ----

    // 踩滑了、還沒滑出去的（做完這個動作才滑，換位置時兩邊才不會疊在一起）
    private readonly Queue<(GameObject Who, Zone Zone, int X, int Y)> slipping = new();

    // 生物到了新的一格：看會不會滑、會不會黏，再沾到
    internal void SteppedInLiquid(GameObject o)
    {
        if (o.IsDead || o.Zone is not { IsWorldMap: false } zone || zone.PoolAt(o.X, o.Y) is not { } pool) return;
        var name = pool.StepOn(o, rng)?.DisplayName;
        pool.Contact(o, rng);
        if (name == null) return;
        o.Say($"{o.Name}踩到{name}，滑了一下！", badFor: o == Player);
        slipping.Enqueue((o, zone, o.X, o.Y));
    }

    // 踩滑的都滑過去
    internal void SettleSlips()
    {
        while (slipping.TryDequeue(out var slipped)) Slide(slipped);
    }

    // 往隨機一個方向滑一格（Qud 的 Move Forced）；那邊進不去就留在原地。滑過去的那一格也滑就接著滑。
    // 滑出這一區的邊緣不算（Qud 會到隔壁區）
    private void Slide((GameObject Who, Zone Zone, int X, int Y) at)
    {
        var o = at.Who;
        if (o.IsDead || o.Zone != at.Zone || (o.X, o.Y) != (at.X, at.Y) || o.Rooted) return;
        var way = rng.Next(8);
        var (dx, dy) = new[] { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) }[way];
        at.Zone.TryMove(o, o.X + dx, o.Y + dy);
    }

    // 倒在涉水深度的液體裡（ObjectGoingProne）：污泥讓身上的金屬生鏽，抽 3 次、每次 75%
    public const int FallRustTries = 3, FallRustPercent = 75;

    internal void FellInLiquid(GameObject o)
    {
        if (o.Zone?.PoolAt(o.X, o.Y) is not { } pool) return;
        if (pool.Volume >= LiquidVolume.WadingDepth)
            foreach (var (liquid, _) in pool.Parts)
            {
                if (o == Player && liquid.FallText != "") AddLine(LogColor.Mark('r', liquid.FallText));
                if (liquid.Fall != "Rust") continue;
                var metal = (o.GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>()).Concat(o.GetPart<Body>()?.Equipped.Values.Distinct() ?? Enumerable.Empty<GameObject>())
                    .Where(i => i.BlueprintTag("Metal") != null).ToList();
                for (var i = 0; i < FallRustTries && metal.Count > 0; i++)
                {
                    if (rng.Next(100) >= FallRustPercent) continue;
                    var item = metal[rng.Next(metal.Count)];
                    metal.Remove(item);
                    Rust(item);
                }
            }
        pool.Contact(o, rng);
    }

    // ---- 喝 ----

    // 喝下一種成分：喝的人自己起反應，再來是這種液體的效果
    internal void Drink(Liquid liquid, int permille)
    {
        var e = DrankLiquidEvent.FromPool();
        e.Liquid = liquid.Name;
        e.Permille = permille;
        Player.FireEvent(e);
        e.Return();
        DrankEffect(liquid);
    }

    private void DrankEffect(Liquid liquid)
    {
        if (liquid.DrinkText != "") Log.Add(liquid.DrinkText);
        switch (liquid.Drink)
        {
            case "Confuse":
                Player.ApplyEffect(new ConfusedEffect { Duration = Dice.Roll("3d6", rng), Level = 5, MentalPenalty = 7 });
                break;
            case "Poison":
                Player.ApplyEffect(new PoisonedEffect { Duration = Dice.Roll("1d4+4", rng), DamageDice = "(1d2+2)d2", Level = 10 });
                break;
            case "Snack":
                Player.GetPart<Stomach>()?.AddFood(Stomach.SnackFood);
                break;
            case "Wine":
                (Player.GetPart<Alcohol>() ?? Player.AddPart(new Alcohol())).Sip(this);
                break;
            case "Vampire":
                if (Player.HasEffect<VampireEffect>()) Log.Add("你已經是吸血鬼了。");
                else Player.ApplyEffect(new VampireEffect { Duration = Effect.Indefinite });
                break;
        }
    }

    // ---- 流血、濺血 ----

    // 流出來的是什麼：藍圖標籤 BleedLiquid，沒寫是血
    private static string BloodOf(GameObject o) => $"{o.BlueprintTag("BleedLiquid") ?? "Blood"}:1000";

    // 吸血鬼死了留下一灘自己的血（G12）：讓冒險者拿得到，不用剛好打出要害
    internal void SpillVampireBlood(GameObject o, Zone? where)
    {
        if (where is not { IsWorldMap: false } zone || o.BlueprintTag("BleedLiquid") != "VampireBlood") return;
        var splash = GameObjectFactory.Create("BloodSplash", rng);
        var volume = splash.GetPart<LiquidVolume>()!;
        (volume.Contents, volume.Volume) = ("VampireBlood:1000", rng.Next(2, 5));
        volume.Refresh();
        zone.PutPool(splash, o.X, o.Y, rng);
    }

    // 每回合流血（Bleeding.ProcessBleeding）：一半的機率弄髒腳下的東西與自己；沒流進一灘裡就再有 5% 留下一灘
    internal void Bled(GameObject o)
    {
        if (o.Zone is not { IsWorldMap: false } zone) return;
        Bespatter(o, zone, o.X, o.Y, puddlePercent: 5, () => 2);
    }

    // 近戰打中要害（GameObject.Bloodsplatter）：自己與周圍 8 格各自濺到，10% 留下一灘。沒有血、不會濺的不算
    internal void Splatter(GameObject o)
    {
        if (!o.IsCreature || o.BlueprintTag("Bloodless") != null || o.BlueprintTag("NoSplatter") != null || o.Zone is not { IsWorldMap: false } zone) return;
        foreach (var (x, y) in Neighbors(o.X, o.Y).Append((o.X, o.Y)).ToList()) Bespatter(o, zone, x, y, puddlePercent: 10, () => rng.Next(1, 4));
    }

    private void Bespatter(GameObject o, Zone zone, int x, int y, int puddlePercent, Func<int> intoPool)
    {
        var blood = BloodOf(o);
        var mixed = false;
        if (rng.Next(100) < 50)
        {
            foreach (var thing in zone.ObjectsAt(x, y).Where(LiquidVolume.Wets).ToList()) LiquidCoveredEffect.Cover(thing, blood, rng.Next(1, 4));
            if (zone.PoolAt(x, y) is not null)
            {
                var more = new LiquidVolume { MaxVolume = int.MaxValue, Contents = blood, Volume = intoPool() };
                zone.Spill(more, more.Volume, x, y);
                mixed = true;
            }
        }
        if (mixed || rng.Next(100) >= puddlePercent || zone.ObjectsAt(x, y).Any(t => t.HasTag("Wall"))) return;
        var splash = GameObjectFactory.Create("BloodSplash", rng);
        splash.GetPart<LiquidVolume>()!.Contents = blood;
        splash.GetPart<LiquidVolume>()!.Refresh();
        zone.PutPool(splash, x, y, rng);
    }

    // ---- 倒在自己身上、清潔 ----

    // 倒在自己身上：沾得住的留在身上與裝備上，其他流到腳下；不花時間
    public void PourOnSelf(LiquidVolume from, int amount)
    {
        amount = Math.Min(amount, from.Volume);
        if (PlayerDead || from.Sealed || amount <= 0) return;
        Log.Add($"{amount} 份{from.LiquidName}淋了你一身！");
        amount -= from.Contact(Player, rng, poured: true, amount: amount);
        Zone.Spill(from, amount, Player.X, Player.Y);
        SettleFalls();
    }

    private IEnumerable<GameObject> OnMe => Bag.Objects.Concat(Body.Equipped.Values.Distinct()).Prepend(Player);

    // 身上有沒有東西要洗：染到的，或沾著不是乾淨水的（CheckAnythingToClean）
    public bool AnythingToClean => OnMe.Any(o => o.HasEffect<LiquidStainedEffect>()
        || o.GetEffect<LiquidCoveredEffect>() is { } c && (c.Liquid.Parts.Count > 2 || c.Liquid.Parts.Any(p => p.Liquid.DangerousToTouch) || !c.Liquid.CleanEnough));

    // 用 1 份洗掉自己、裝備、背包裡沾到與染到的，流到腳下；花一個動作
    internal void CleanWith(LiquidVolume with)
    {
        if (!with.CanClean) return;
        var washed = new List<string>();
        var dirt = new List<string>();
        foreach (var o in OnMe.ToList())
        {
            if (!o.HasEffect<LiquidEffect>()) continue;
            washed.Add(o == Player ? "自己" : o.PlainName);
            foreach (var e in o.Effects.OfType<LiquidEffect>().ToList())
            {
                dirt.AddRange(e.Liquid.Parts.Where(p => !p.Liquid.Cleans).Select(p => p.Liquid.DisplayName));
                // 染上的洗下來只剩 1 份
                if (e is LiquidStainedEffect) e.Volume = 1;
                Zone.Spill(e.Liquid, e.Volume, Player.X, Player.Y);
                o.RemoveEffect(e);
            }
        }
        if (washed.Count == 0) return;
        with.Use(1);
        var names = string.Join("、", washed.Distinct().Take(3)) + (washed.Distinct().Count() > 3 ? $"等 {washed.Count} 樣" : "");
        Log.Add($"你用水洗掉{names}上的{string.Join("、", dirt.Distinct())}。");
        Spend(ActionManager.ActionCost);
    }
}
