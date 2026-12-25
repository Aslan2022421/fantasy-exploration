namespace FantasyExploration.Engine;

// 裝著液體的東西（照 Qud 的 LiquidVolume）：容器，或地上的一灘（MaxVolume 是 -1，沒有上限）。
// Volume 是幾份；Contents 是成分與千分比（「Water:750;Salt:250」），加起來一定是 1000。
// StartVolume 是生出來時擲的份數；CanSeal 的容器可以封口，封起來就不能喝、倒、裝。
// 碰到身體時怎麼滑、怎麼沾在 LiquidVolume.Contact.cs
public sealed partial class LiquidVolume : Part, IHandle<ObjectCreatedEvent>, IHandle<EndTurnEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const int Open = -1;
    private const int Whole = 1000;

    public int MaxVolume { get; set; } = 64;
    public int Volume { get; set; }
    public string Contents { get; set; } = "";
    public string StartVolume { get; set; } = "";
    public bool CanSeal { get; set; }
    public bool Sealed { get; set; }

    // 用不完的（井）：不會少、不會乾，也倒不進去，名字不跟著液體改
    public bool Endless { get; set; }

    // 濺出來就留著的一灘（血跡、黏怪死後的）：只有一種成分時不會乾，混了別的才會。
    // Qud 倒在地上的會混進地面的鹽所以會乾，生成的一灘是純的、CanEvaporate 就不讓它乾；我們的地面沒有鹽，改用這個分開
    public bool Lasting { get; set; }

    public bool IsPool => MaxVolume == Open;
    public bool Empty => Volume <= 0;
    public int Room => IsPool ? int.MaxValue : MaxVolume - Volume;

    // 成分，多的在前。尋路每一格都要問，Contents 沒變就用上次拆好的
    private static readonly List<(Liquid Liquid, int Permille)> None = new();
    private List<(Liquid Liquid, int Permille)> known = None;
    private string knownFrom = "";
    public IReadOnlyList<(Liquid Liquid, int Permille)> Parts
    {
        get
        {
            if (Empty) return None;
            if (!ReferenceEquals(knownFrom, Contents))
                (known, knownFrom) = (Parse().Select(kv => (Engine.Liquid.Get(kv.Key), kv.Value)).OrderByDescending(p => p.Value).ToList(), Contents);
            return known;
        }
    }

    public Liquid? Primary => Parts is { Count: > 0 } p ? p[0].Liquid : null;
    public bool IsPure(string liquid) => !Empty && Parse() is { Count: 1 } only && only.ContainsKey(liquid);

    public double Weight => Volume * Average(l => l.Weight);
    public double Value => Volume * Average(l => l.Value);
    public bool Dangerous => Parts.Any(p => p.Liquid.Dangerous);

    // 混了別的就把次要成分的形容詞寫在前面
    public string LiquidName => Parts is not { Count: > 0 } p ? "" :
        string.Concat(p.Skip(1).Select(x => x.Liquid.Adjective).Where(a => a != "")) is { Length: > 0 } a ? $"{a}的{p[0].Liquid.DisplayName}" : p[0].Liquid.DisplayName;

    // 接在容器名字後面：「［水 32 份］」「［空］」
    public string Suffix => $"［{(Empty ? "空" : $"{LiquidName} {Volume} 份")}{(Sealed ? "，封口" : "")}］";

    private double Average(Func<Liquid, double> of) => Parts.Sum(p => of(p.Liquid) * p.Permille) / Whole;

    private Dictionary<string, int> Parse() => Contents.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => p.Split(':')).ToDictionary(p => p[0], p => int.Parse(p[1]));

    // 從 source 倒 amount 份進來，照份數混合；裝不下、不夠的部分不倒。回傳倒了幾份
    public int Take(LiquidVolume source, int amount)
    {
        if (Endless) return 0;
        amount = Math.Min(amount, source.Endless ? Room : Math.Min(source.Volume, Room));
        if (amount <= 0) return 0;
        var mine = Empty ? new() : Parse();
        var theirs = source.Parse();
        var mixed = new Dictionary<string, int>();
        foreach (var name in mine.Keys.Union(theirs.Keys))
        {
            var part = (int)(((long)mine.GetValueOrDefault(name) * Volume + (long)theirs.GetValueOrDefault(name) * amount) / (Volume + amount));
            // 倒進來的成分再少也算有（Qud 的 MixWith）
            if (part < 1 && theirs.ContainsKey(name)) part = 1;
            if (part > 0) mixed[name] = part;
        }
        SetContents(mixed);
        Volume += amount;
        source.Use(amount);
        Changed();
        return amount;
    }

    // 少掉 gone 份，每種成分照 weight 分攤（容易乾的先少）；回傳少掉的那些，一灘用光就消失
    internal LiquidVolume Lose(int gone, Func<Liquid, int> weight)
    {
        gone = Math.Min(gone, Volume);
        var lost = new LiquidVolume { MaxVolume = int.MaxValue };
        var parts = Parts;
        var total = parts.Sum(p => (double)weight(p.Liquid) * p.Permille);
        if (gone <= 0 || total <= 0) return lost;
        var taken = parts.ToDictionary(p => p.Liquid.Name, p => Math.Min((long)p.Permille * Volume, (long)(gone * (double)Whole * weight(p.Liquid) * p.Permille / total)));
        var left = parts.ToDictionary(p => p.Liquid.Name, p => (int)((long)p.Permille * Volume - taken[p.Liquid.Name]));
        if (taken.Values.Any(v => v > 0))
        {
            lost.SetContents(taken.Where(p => p.Value > 0).ToDictionary(p => p.Key, p => (int)p.Value));
            lost.Volume = gone;
        }
        foreach (var name in left.Where(p => p.Value <= 0).Select(p => p.Key).ToList()) left.Remove(name);
        if (gone < Volume && left.Count > 0) SetContents(left);
        Use(gone);
        return lost;
    }

    // 用掉幾份；用光就清掉成分，地上的那一灘就消失
    public void Use(int amount)
    {
        if (Endless) return;
        Volume = Math.Max(0, Volume - amount);
        if (Empty) Contents = "";
        if (Empty && IsPool) Parent.Zone?.Remove(Parent);
        else Changed();
    }

    // 補到加起來剛好 1000：照比例放大，差的零頭算在最多的那一種
    private void SetContents(Dictionary<string, int> parts)
    {
        var sum = parts.Values.Sum();
        var scaled = parts.ToDictionary(p => p.Key, p => Math.Max(1, (int)((long)p.Value * Whole / sum)));
        var most = scaled.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).First().Key;
        scaled[most] += Whole - scaled.Values.Sum();
        Contents = string.Join(';', scaled.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}:{p.Value}"));
    }

    public void Refresh() => Changed();

    // 地上的一灘照裡面最多的那種液體取名字、顏色
    private void Changed()
    {
        if (!IsPool || Endless || Primary is not { } p || Parent.GetPart<Render>() is not { } r) return;
        r.DisplayName = $"一灘{LiquidName}";
        r.Color = p.Color;
        // 夠深要涉水的畫 ≈（跟水塘、河水一樣）
        r.RenderString = Volume >= WadingDepth ? "≈" : "~";
    }

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        if (StartVolume != "" && Contents != "")
        {
            Volume = Math.Clamp(Dice.Roll(StartVolume, e.Rng), 0, IsPool ? int.MaxValue : MaxVolume);
            if (Empty) Contents = "";
        }
        Changed();
        return true;
    }

    // 壞掉的容器每回合漏 1 份到地上（在背包裡就漏在腳下，D7-3）
    public bool HandleEvent(EndTurnEvent e)
    {
        if (Endless) return true;
        if (!IsPool)
        {
            if (Parent.IsBroken && !Empty && Parent.GroundSpot() is { } at) at.zone.Spill(this, 1, at.x, at.y);
            return true;
        }
        TouchHere(e.Rng);
        // 蒸發（照 Qud 的 ProcessTurns）：只有地上、還沒到涉水深度的；每一份各自擲一次，容易乾的成分先少
        if (Volume >= WadingDepth || Empty || (Lasting && Parts.Count == 1)) return true;
        var percent = Mean(l => l.Evaporativity);
        if (percent > 0) Lose(Enumerable.Range(0, Volume).Count(_ => e.Rng.Next(100) < percent), l => l.Evaporativity);
        return true;
    }

    public const int WadingDepth = 200, SwimmingDepth = 2000;

    // ---- 動作 ----

    public const string Drink = "Drink", Pour = "Pour", Fill = "Fill", Collect = "CollectLiquid", Seal = "Seal", Drain = "Drain", Clean = "CleanWithLiquid";

    public bool HandleEvent(GetActionsEvent e)
    {
        if (CanSeal) e.Add(new ObjectAction(Seal, 'S', Sealed ? "打開封口" : "封口"));
        if (Sealed) return true;
        if (!Empty)
        {
            e.Add(new ObjectAction(Drink, 'D', "喝") { TouchesOwned = true, Warning = Dangerous && e.Game.Options.AskBeforeDangerousLiquid ? $"真的要喝{LiquidName}嗎？"
                : e.Game.Player.GetPart<Stomach>()?.NearlyFull == true ? "再喝會喝過頭，可能會吐。還要喝嗎？" : "" });
            if (IsPool) e.Add(new ObjectAction(Collect, 'C', "裝起來") { TouchesOwned = true, Use = Endless });
            else e.Add(new ObjectAction(Pour, 'P', "倒"));
            if (CanClean && e.Game.AnythingToClean) e.Add(new ObjectAction(Clean, 'N', "清潔") { TouchesOwned = true });
        }
        if (!IsPool && Room > 0) e.Add(new ObjectAction(Fill, 'F', "裝"));
        if (!Empty && !IsPool && Parent.HasTag("Drain")) e.Add(new ObjectAction(Drain, 'R', "放掉") { Warning = "真的要把裡面的液體全部放掉嗎？" });
        return true;
    }

    // 倒、裝要先選對象與份數，由畫面問完再呼叫 GameState.PourLiquid
    public bool HandleEvent(PerformActionEvent e)
    {
        switch (e.Command)
        {
            case Seal:
                Sealed = !Sealed;
                e.Game.Log.Add(Sealed ? $"你封起{Parent.Name}。" : $"你打開{Parent.Name}的封口。");
                e.Energy = ActionManager.ActionCost;
                break;
            case Drink:
                e.Game.DrinkFrom(this);
                break;
            case Collect:
                e.Game.CollectFrom(this);
                break;
            case Clean:
                e.Game.CleanWith(this);
                break;
            case Drain:
                e.Game.PourOnGround(this, Volume, Parent.Zone != null ? (Parent.X, Parent.Y) : (e.Game.Player.X, e.Game.Player.Y));
                break;
        }
        return true;
    }
}
