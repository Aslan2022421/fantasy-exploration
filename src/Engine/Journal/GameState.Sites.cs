namespace FantasyExploration.Engine;

// 地圖上的地方：聽說過哪些村莊、一個地方叫什麼、知不知道在哪。據點與遺跡知道了哪幾處在它們自己那一枝
public sealed partial class GameState
{
    // 打聽到的村莊（世界座標），世界地圖上會標出來
    public HashSet<string> KnownVillages { get; } = new();
    internal void MarkVillage(string id) => KnownVillages.Add(id);

    // 打聽附近：最近、還不知道的村莊，記到世界地圖上；都知道了是 null
    public (int x, int y)? HearOfVillage()
    {
        var near = UnheardVillage;
        if (near is { } v) MarkVillage($"{v.x}.{v.y}");
        return near;
    }

    // 還沒聽說過的村莊裡最近的；這一村不算，在它的市集或別的區裡問也一樣
    public (int x, int y)? UnheardVillage => World.Villages.Where(p => p != HomeHere && !KnownVillages.Contains($"{p.x}.{p.y}"))
        .OrderBy(p => Math.Max(Math.Abs(p.x - Zone.WX), Math.Abs(p.y - Zone.WY))).Cast<(int x, int y)?>().FirstOrDefault();

    public bool Knows(Site s) => s.Kind switch
    {
        Site.Village => KnowsVillage(s.WX, s.WY),
        Site.Lair => KnowsLair(s.WX, s.WY),
        _ => KnowsRuin(s.WX, s.WY),
    };

    // 標上世界地圖
    internal void Reveal(Site s)
    {
        if (Knows(s)) return;
        var id = $"{s.WX}.{s.WY}";
        switch (s.Kind)
        {
            case Site.Village: MarkVillage(id); break;
            case Site.Lair: MarkLair(id); break;
            default: MarkRuin(id); break;
        }
    }

    // 說話時怎麼稱呼一個地方。聚落沒有名字，說是哪一國的
    public string SiteName(Site s) => s.Kind switch
    {
        Site.Village => $"{World.NationAt(s.WX, s.WY).Name}的{World.KindName(s.WX, s.WY)}",
        Site.Lair => LairName(World.Lairs.At(s.WX, s.WY)!),
        _ => World.Ruins.At(s.WX, s.WY)!.Name,
    };

    // 佔著那裡的怪物（藍圖名）；村莊沒有
    public string OwnerOf(Site s) => s.Kind switch
    {
        Site.Lair => World.Lairs.At(s.WX, s.WY)!.Owner,
        Site.Ruin => World.Ruins.At(s.WX, s.WY)!.Enemy,
        _ => "",
    };
}
