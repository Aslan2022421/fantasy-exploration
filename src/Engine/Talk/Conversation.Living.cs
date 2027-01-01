namespace FantasyExploration.Engine;

// 問這裡靠什麼過日子（使用者核可的台詞）：講聚落抽到的那一種維生；採礦村講地面上哪裡有礦、挖光了就說到底下找，附近有別的聚落的講那裡靠什麼。
// 維生看聚落中心那一區，旁邊幾區與郊外問到的都一樣。跟實際對不上的不講
public sealed partial class Conversation
{
    private static readonly Dictionary<string, string> LivingLines = new()
    {
        ["種藥草"] = "living.herbs", ["種菜"] = "living.veg", ["種水果"] = "living.fruit", ["種麥"] = "living.wheat", ["捕魚"] = "living.fish", ["養豬"] = "living.pigs",
        ["打獵"] = "living.hunt", ["伐木"] = "living.wood", ["採礦"] = "living.mine", ["採毒腺"] = "living.venom",
    };

    private Settlement? TownHere => game.World.SettlementAt(game.Zone.WX, game.Zone.WY);

    private string? KindOf(Settlement town) => VillageTrades.LivelihoodOf(game.World, town.Home.x, town.Home.y);

    // 田與礦岩都在郊外：9 區都蓋滿的聚落沒有，說靠它過日子就對不上
    private bool LivesUpTo(Settlement town) => KindOf(town) switch
    {
        "種藥草" or "種菜" or "種麥" => ZoneManager.OutskirtsOf(town).Count > 0,
        // 挖光了還是講得出來
        VillageTrades.Mining => ZoneManager.OutskirtsOf(town).Any(p => game.World.PromisesMine(p.x, p.y)),
        _ => true,
    };

    private bool CanTellLiving => TownHere is { } town && LivesUpTo(town);

    private void Living()
    {
        if (TownHere is not { } town) return;
        var (wx, wy) = town.Home;
        var kind = KindOf(town);
        var lines = new List<string> { kind == null ? Line("living.none") : Line(LivingLines[kind], ("thing", GameObjectFactory.NameOf(VillageTrades.ProductOf(game.World, wx, wy, kind)))) };
        // 在有房子的區從這裡算，在郊外從聚落中心算
        var from = town.Zones.Contains((game.Zone.WX, game.Zone.WY)) ? (x: game.Zone.WX, y: game.Zone.WY) : town.Home;
        int Far((int x, int y) p) => Math.Max(Math.Abs(p.x - from.x), Math.Abs(p.y - from.y));
        if (kind == VillageTrades.Mining && game.World.MinedOut(town)) lines.Add(Line("living.minedout"));
        else if (kind == VillageTrades.Mining && ZoneManager.OutskirtsOf(town).OrderBy(Far).ThenBy(p => p).Where(p => game.World.HoldsOre(p.x, p.y, OreBuilder.MainOre(game.World.TerrainAt(p.x, p.y)))).Cast<(int x, int y)?>().FirstOrDefault() is { } pit)
            lines.Add(Line("living.pit", ("dir", GameState.Compass(pit.x - from.x, pit.y - from.y))));
        if (NextTown(town) is { } other)
            lines.Add(Line("living.other", ("dir", GameState.Compass(other.Home.x - wx, other.Home.y - wy)), ("there", game.World.SpokenKind(other.Home.x, other.Home.y)), ("living", KindOf(other)!)));
        Say(string.Join("\n", lines));
    }

    // 附近（跟打聽地點一樣遠）最近的、講得出靠什麼過日子的別的聚落
    private Settlement? NextTown(Settlement town)
    {
        int Far((int x, int y) v) => Math.Max(Math.Abs(v.x - town.Home.x), Math.Abs(v.y - town.Home.y));
        return game.World.Villages.Where(v => v != town.Home && Far(v) <= Landmarks.Most && game.World.CanReach(v.x, v.y)).OrderBy(Far).ThenBy(v => v)
            .Select(v => game.World.SettlementAt(v.x, v.y)!).FirstOrDefault(s => KindOf(s) != null && LivesUpTo(s));
    }

    // 問貨是哪裡來的：養豬村的肉販、種麥村的磨坊主人講自己村裡的，那間房子真的有才講；磨坊沒蓋成的不列這個話題
    private string? GoodsHere => who.Blueprint switch
    {
        "Butcher" when HasHouse("Pigsty") => "goods.butcher.own",
        VillageTrades.Miller when !HasHouse("Mill") => null,
        _ => ShopKind.Of(who).GoodsLine,
    };

    private bool HasHouse(string use) => game.World.HasHouses(game.Zone.WX, game.Zone.WY) && VillagePlan.Of(game.World, game.Zone.WX, game.Zone.WY).HouseOf(use) != null;
}
