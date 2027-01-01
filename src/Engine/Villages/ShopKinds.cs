namespace FantasyExploration.Engine;

// 開店的人是哪一行，一行一列。Sells 是重要地點清單寫在名字後面的「賣什麼」（R4），對照身上 Restocker 的表；
// Word 是台詞編號後面的字，沒有自己的話的說商人那幾句；Goods 是問他賣什麼時說哪一句，空的照 Word；Maker 是做東西的人
public sealed record ShopKind(string Blueprint, string Sells, string Word = "merchant", string Goods = "", bool Maker = false)
{
    private const string Merchant = "merchant";

    private static readonly Dictionary<string, ShopKind> All = new ShopKind[]
    {
        new("Blacksmith", "武器、護甲、圖紙、青銅錠", "smith", Maker: true),
        new("Apothecary", "藥草、繃帶、藥水", "apothecary"),
        new("Butcher", "肉", "butcher"),
        new("Tanner", "皮做的衣鞋", "tanner", Maker: true),
        new("Carpenter", "弓、箭、木盾、木材", "carpenter", Maker: true),
        new("Innkeeper", "酒"),
        new("InnClerk", "酒"),
        new("Greengrocer", "蘆葦根", Goods: "goods.veg"),
        new("Miller", "麵粉、餅乾", Goods: "goods.miller"),
        new("MarketApothecary", "藥草、繃帶、藥水", "apothecary"),
        new("MarketFruit", "水果", Goods: "goods.fruit"),
        new("MarketFish", "魚肉", Goods: "goods.fish"),
        new("MarketBooks", "書"),
        new("MarketShoes", "鞋"),
        new("MarketHats", "帽子"),
        new("MarketGloves", "手套"),
        new("MarketCloaks", "斗篷、背包"),
        new("MarketArmor", "護甲"),
        new("MarketHerder", "空水袋"),
    }.ToDictionary(k => k.Blueprint);

    // 不在表上的當一般商人
    private static readonly ShopKind Other = new("", "雜貨、武器、護甲、食物、鋪蓋、火把、水袋、酒");

    public static ShopKind Of(GameObject o) => All.GetValueOrDefault(o.Blueprint, Other);

    public string GoodsLine => Goods != "" ? Goods : Word == Merchant ? "goods" : $"goods.{Word}";
}
