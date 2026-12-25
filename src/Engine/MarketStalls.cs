namespace FantasyExploration.Engine;

// 市集的各種攤（Qud 的 StiltTents 與各 …TentContents）：抽到的是攤商的藍圖名，貨在 data/populations/Market.xml，這裡是帳篷裡擺什麼。
// 招牌、酒瓶、金屬錠我們沒有，不擺；箱子在 Qud 是空的
public static class MarketStalls
{
    // 抽攤的表；空帳篷抽到的是 Empty
    public const string Table = "Market Tents", Empty = "Table";

    public const string Apothecary = "MarketApothecary", Fish = "MarketFish";

    // 東南那一區前四頂是固定的（StiltTents_SE#0～#3）：第 1 頂藥師、第 3 頂醃魚。第 2 頂墨水、第 4 頂義肢我們沒有，照平常抽
    public static string Pick(bool southeast, int index, Random rng) => (southeast, index) switch
    {
        (true, 0) => Apothecary,
        (true, 2) => Fish,
        _ => Populations.Roll(Table, rng).Single().Blueprint,
    };

    private sealed record Thing(string Blueprint, int Min, int Max, TentSpot Where, int Chance = 100);

    // 火把架：口外 1～2、角落 1～2（賣水果的只有外面）
    private static readonly Thing Outside = new("TorchSconce", 1, 2, TentSpot.OutsideDoor), Corner = new("TorchSconce", 1, 2, TentSpot.Corner);

    // 鞋匠、帽匠、手套匠、雜貨商、護甲匠一樣的部分
    private static readonly Thing[] Clothier =
    {
        Corner, Outside, new("Table", 2, 3, TentSpot.AlongWall), new("Basket", 1, 2, TentSpot.Anywhere), new("MarketChest", 2, 3, TentSpot.AlongWall),
    };

    private static readonly Dictionary<string, Thing[]> Contents = new()
    {
        [Empty] = new Thing[] { new("Table", 1, 1, TentSpot.Anywhere) },
        ["MarketFruit"] = new[] { Outside, new("Basket", 1, 2, TentSpot.Corner), new("Table", 0, 2, TentSpot.AlongWall) },
        ["MarketBooks"] = new[] { Outside, Corner, new("Table", 3, 6, TentSpot.AlongWall) },
        [Apothecary] = new[]
        {
            Corner, Outside, new("Table", 2, 3, TentSpot.AlongWall), new("Basket", 1, 1, TentSpot.Anywhere), new("AlchemistTable", 1, 1, TentSpot.Anywhere),
            new("MarketChest", 1, 3, TentSpot.AlongWall),
        },
        [Fish] = new[] { Corner, Outside, new("Table", 1, 1, TentSpot.AlongWall), new("FishBasket", 2, 3, TentSpot.Anywhere), new("MarketChest", 1, 3, TentSpot.AlongWall) },
        ["MarketShoes"] = Clothier,
        ["MarketHats"] = Clothier.Append(new("WideBrimmedHat", 1, 1, TentSpot.AlongWall)).ToArray(),
        ["MarketGloves"] = Clothier.Append(new("LeatherGloves", 1, 1, TentSpot.AlongWall)).ToArray(),
        ["MarketCloaks"] = Clothier,
        ["MarketArmor"] = Clothier.Concat(new Thing[]
        {
            new("LeatherArmor", 1, 1, TentSpot.Anywhere, 33), new("FurCoat", 1, 1, TentSpot.Anywhere, 33), new("LinenShirt", 1, 1, TentSpot.Anywhere, 33),
        }).ToArray(),
    };

    // 攤商先站好，再擺東西。會把攤商跟口隔開的那一格不擺，換一格
    public static void Furnish(Zone zone, MarketTent tent, string stall, Random rng)
    {
        bool Solid((int x, int y) p) => zone.ObjectsAt(p.x, p.y).Any(o => !o.IsCreature && o.GetPart<Physics>()?.Solid == true);
        bool Free((int x, int y) p) => zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"));
        var middle = tent.Middle();
        var (sx, sy) = middle[rng.Next(middle.Count)];
        if (stall != Empty) AddPerson(zone, stall, sx, sy, rng);
        foreach (var thing in Contents[stall])
        {
            if (rng.Next(100) >= thing.Chance) continue;
            var spots = tent.Spots(thing.Where).Where(Free).ToList();
            var solid = GameObjectFactory.Template(thing.Blueprint)!.GetPart<Physics>()?.Solid == true;
            for (var left = rng.Next(thing.Min, thing.Max + 1); left > 0 && spots.Count > 0;)
            {
                var at = spots[rng.Next(spots.Count)];
                spots.Remove(at);
                if (solid && !tent.FromDoor(p => p == at || Solid(p)).Contains((sx, sy))) continue;
                VillageBuilder.Put(zone, thing.Blueprint, at.x, at.y, rng);
                left--;
            }
        }
    }

    // 市集的人：身上帶的是同名的表
    internal static void AddPerson(Zone zone, string blueprint, int x, int y, Random rng)
    {
        var o = VillageBuilder.Place(zone, blueprint, x, y, rng, zone.Tier);
        foreach (var item in Populations.Create(blueprint, zone.Tier, rng)) o.GetPart<Inventory>()!.Add(item);
    }
}
