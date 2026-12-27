namespace FantasyExploration.Engine;

// 混亂時的畫面（R11）：只是畫面，地形、物品、走路與存檔都用真的；效果結束就恢復
public sealed partial class GameState
{
    public bool Confused => Player.HasEffect<ConfusedEffect>();

    // 畫面上的名字：混亂時同一個名字長度一樣的亂字，解開就恢復；真正的名字不動
    public string ShownName(string name) => !Confused ? name : Gibberish(name);

    // 物品在畫面上的名字（背包、裝備、交易、附近物品）；查看照真的寫
    public string ShownName(GameObject o) => ShownName(DisplayName(o));

    // 混亂時那一格畫什麼：real 是真的最上面那一樣。地形、水、植物換成同一區別格（Zone.ScrambledCell）的；
    // 生物、可以撿的東西、家具、門、樓梯這些照真的畫
    public GameObject? ConfusedLook(int x, int y, GameObject? real)
    {
        if (real is { IsLandscape: false }) return real;
        var (sx, sy) = Zone.ScrambledCell(x, y);
        return Zone.ObjectsAt(sx, sy).Where(o => o.IsLandscape).MaxBy(o => o.GetPart<Render>()?.RenderLayer ?? -1) ?? real;
    }

    // 同一個名字每次一樣的亂字：由名字的雜湊挑字
    private static string Gibberish(string name)
    {
        const string pool = "▓▒░#%&@$?!*+=~^<>/\\|";
        if (name.Length == 0) return name;
        var h = 2166136261u;
        foreach (var c in name) h = (h ^ c) * 16777619u;
        var chars = new char[name.Length];
        for (var i = 0; i < chars.Length; i++)
        {
            h ^= h << 13;
            h ^= h >> 17;
            h ^= h << 5;
            chars[i] = pool[(int)(h % (uint)pool.Length)];
        }
        return new string(chars);
    }
}
