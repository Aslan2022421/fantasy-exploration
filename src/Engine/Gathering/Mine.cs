namespace FantasyExploration.Engine;

// 礦坑的一格（照 v0.1 的 gather.js、objects.json）：一處佔 3×3 格，九格各一個物件，共用同一個 Site；
// 層數、剩幾次、組成九格都存一份，改的時候一起改（GameState.WorkMine）
public sealed class Mine : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Dig = "Mine";

    // 一處的邊長；每層挖幾次；生成時擲幾層
    public const int Size = 3, UsesPerLayer = 4, MinLayers = 3, MaxLayers = 5;

    // 一列一列的字，用 / 分開（藍圖寫）
    public string Pattern { get; set; } = "";

    // 組成有幾種：石礦、晶礦 1～2 種，金屬礦 2～3 種（藍圖寫）
    public string Kinds { get; set; } = "1-2";

    // 哪一處：左上角那一格的 y × 區寬＋x
    public int Site { get; set; }

    // 生成時有幾層；還能挖幾次
    public int Layers { get; set; }
    public int Left { get; set; }

    // 可能出什麼（地形標籤 Mine 的「藍圖名:權重」）；第一次挖時從裡面決定的組成，寫法一樣
    public string Yields { get; set; } = "";
    public string Seam { get; set; } = "";

    // 生成時決定：在哪一處、幾層、可能出什麼
    internal void Open(int site, int layers, string yields) => (Site, Layers, Left, Yields) = (site, layers, layers * UsesPerLayer, yields);

    public bool Untouched => Left == Layers * UsesPerLayer;
    public int LayersLeft => (Left + UsesPerLayer - 1) / UsesPerLayer;

    // 查看時的一句：只寫層數，不寫確切次數
    public string Look => $"還剩{"零一兩三四五"[LayersLeft]}層。";

    // 同一處的每一格
    public List<Mine> Cells => (from dy in Enumerable.Range(0, Size)
        from dx in Enumerable.Range(0, Size)
        from o in Parent.Zone?.ObjectsAt(Site % Zone.Width + dx, Site / Zone.Width + dy) ?? Array.Empty<GameObject>()
        let m = o.GetPart<Mine>()
        where m != null && m.Site == Site
        select m).ToList();

    // 貼著九格的任一格
    public bool Beside(GameObject who) => who.Zone != null && who.Zone == Parent.Zone
        && Cells.Any(c => Math.Max(Math.Abs(c.Parent.X - who.X), Math.Abs(c.Parent.Y - who.Y)) <= 1);

    public static Dictionary<string, int> ParseWeights(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).ToDictionary(t => t[0], t => int.Parse(t[1]));

    public bool HandleEvent(GetActionsEvent e)
    {
        // 貼著其中一格時，選這一處的哪一格都挖得到
        e.Add(new ObjectAction(Dig, 'M', "挖礦") { Use = true, Default = 10, Reach = Beside(e.Game.Player) ? ObjectAction.Anywhere : 1 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Dig && e.Game.WorkMine(this)) e.Energy = ActionManager.ActionCost;
        return true;
    }
}
