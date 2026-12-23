namespace FantasyExploration.Engine;

// 認得哪些東西（照 Qud 的 Examiner）：理解度照藍圖記，整局共用、只升不降；以及不認得的藥水是什麼顏色的瓶子
public sealed partial class GameState
{
    // 藍圖 → 理解度；跟著存檔走。沒有的是 0
    public Dictionary<string, int> Understanding { get; } = new();

    public int UnderstandingOf(string blueprint) => Understanding.GetValueOrDefault(blueprint);

    private static int ComplexityOf(string blueprint) => GameObjectFactory.Template(blueprint)?.GetPart<Examiner>()?.Complexity ?? 0;

    public bool Understands(string blueprint) => UnderstandingOf(blueprint) >= ComplexityOf(blueprint);

    // 理解度升到 level（最多到複雜度）；不會降
    public void Understand(string blueprint, int level = int.MaxValue) =>
        Understanding[blueprint] = Math.Max(UnderstandingOf(blueprint), Math.Min(level, ComplexityOf(blueprint)));

    // 一種東西現在該寫什麼名字（裝備組這類只有藍圖、沒有東西的地方用）
    public string NameOf(string blueprint) => GameObjectFactory.Template(blueprint)?.GetPart<Examiner>() is { } e && !Understands(blueprint)
        ? e.AliasIn(this) : GameObjectFactory.NameOf(blueprint);

    // 還沒放進世界的東西（任務報酬）先認得是哪一局，名字才寫得出來
    private void Introduce(GameObject o)
    {
        if (o.GetPart<Examiner>() is { } e) e.Game = this;
    }

    // 瓶子的顏色照世界種子洗牌，第幾種藥拿第幾個，同一局不變，所以不用存檔。
    // 改這份清單的順序或數量會換掉進行中的存檔裡瓶子的顏色
    private static readonly (string Name, DfColor Color)[] BottleColors =
    {
        ("紅色", DfColor.Red), ("藍色", DfColor.Blue), ("綠色", DfColor.Green), ("黃色", DfColor.Yellow), ("紫色", DfColor.Magenta), ("青色", DfColor.Cyan),
        ("白色", DfColor.White), ("棕色", DfColor.Brown), ("灰色", DfColor.LightGray), ("粉紅色", DfColor.LightRed), ("淺綠色", DfColor.LightGreen),
    };
    private const int BottleSalt = 0x707;
    private (string Name, DfColor Color)[]? bottles;

    public (string Name, DfColor Color) BottleOf(TonicKind kind)
    {
        if (bottles == null)
        {
            bottles = BottleColors.ToArray();
            new Random(World.WorldSeed ^ BottleSalt).Shuffle(bottles);
        }
        return bottles[(int)kind];
    }

    // 商人幫忙認（照 Qud 的 TradeUI.DoVendorExamine）：有在補貨的商人都會，看得懂複雜度 3 以下的
    public const int VendorIdentifyLevel = 3;

    public bool CanIdentify(GameObject trader, GameObject item) =>
        trader.HasPart<Restocker>() && item.GetPart<Examiner>() is { Understood: false, Complexity: <= VendorIdentifyLevel };

    // 收幾枚：複雜度加難度算出來，至少 2
    public static int IdentifyCost(GameObject item)
    {
        double c = item.GetPart<Examiner>() is { } e ? e.Complexity + e.Difficulty : 0;
        return (int)Math.Max(2, -0.0667 + 1.24 * c + 0.0967 * c * c + 0.0979 * c * c * c);
    }

    // 付錢請商人認；不花時間。回傳有沒有成
    public bool PayToIdentify(GameObject trader, GameObject item)
    {
        if (PlayerDead || !CanTrade(trader, out _) || !CanIdentify(trader, item)) return false;
        var cost = IdentifyCost(item);
        if (Coins < cost)
        {
            Log.Add($"你的錢幣不夠，還差 {cost - Coins} 枚。");
            return false;
        }
        MoveCurrency(cost, Bag, trader.GetPart<Inventory>()!);
        var before = item.PlainName;
        Understand(item.Blueprint);
        Log.Add($"你付了 {cost} 枚錢幣，{trader.Name}認出{before}是{item.PlainName}。");
        return true;
    }
}
