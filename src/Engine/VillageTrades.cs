namespace FantasyExploration.Engine;

// 村民身上帶什麼、村裡有哪些行業（表在 data/populations/Village.xml，出處在 design/trades.md）
public static class VillageTrades
{
    // 用自己的亂數，不動村子生成的
    public const int GoodsSalt = 50, SmithSalt = 52, ApothecarySalt = 53, FolkSalt = 55, SideSalt = 56, NameSalt = 57, TemperSalt = 58, ButcherSalt = 48, TannerSalt = 49;

    // 鐵匠、藥師：開局村一定有，其他村各 25%（Qud 的 Village.BuildZone 對 Tinker、Apothecary 的 If.Chance(25)）
    public const int SmithPercent = 25, ApothecaryPercent = 25;

    // 肉販、皮匠：每個村子各 25%，包括開局村（Qud 的村莊沒有這兩種人，使用者定跟鐵匠一樣）
    public const int ButcherPercent = 25, TannerPercent = 25;

    // 木匠：跟鐵匠一樣，開局村一定有，其他村 25%（使用者定）
    public const int CarpenterSalt = 95, CarpenterPercent = 25;

    // 種東西與養牲口的村民補貨的機率（Qud 的 AppleFarmer、PigFarmer 的 GenericInventoryRestocker Chance）
    public const int FarmerRestockPercent = 71;

    // 村子原本的人都定好種族與名字之後才來：開店的人進村，再給每個人身上的東西。
    // 種族與名字的抽法跟其他村民一樣；村民沒有種族的村莊（很舊的存檔）新來的人也沒有
    // trades 是開店的人來不來：大聚落多出來的區不來，都在中心
    public static void Fill(ZoneManager zm, Zone zone, string land, bool trades = true)
    {
        Random Rng(int salt) => new(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, salt));
        var races = zone.AllObjects().Any(o => o.HasPart<Species>());
        if (trades) AddTradesmen(zm, zone);
        var home = zm.HomeOf(zone.WX, zone.WY) ?? (zone.WX, zone.WY);
        var card = zm.Cards?.Village(home.x, home.y);
        if (races) VillageBuilder.AssignRaces(zone, zm.NationAt(zone.WX, zone.WY), Rng(FolkSalt), card?.Place.Id == "between" ? card.Nation.Neighbor : null, Rng(SideSalt));
        Person.NamePeople(zone, Rng(NameSalt), Person.LeanOf(card?.Nation.Life.Id), Rng(TemperSalt));
        if (!zone.AllObjects().Any(o => o.HasPart<Relations>())) Relations.Assign(zone, zm, Rng(Relations.Salt));
        GiveGoods(zone, land, Rng(GoodsSalt));
    }

    // 重要地點清單寫在開店的人名字後面的「賣什麼」（R4），對照身上 Restocker 的表；一般村民不算開店的人
    public static string SellsOf(GameObject o) => o.Blueprint switch
    {
        "Blacksmith" => "武器、護甲、圖紙、青銅錠",
        "Apothecary" or "MarketApothecary" => "藥草、繃帶、藥水",
        "Butcher" => "肉",
        "Tanner" => "皮做的衣鞋",
        "Carpenter" => "弓、箭、木盾、木材",
        "MarketFruit" => "水果",
        "MarketBooks" => "書",
        "MarketFish" => "魚肉",
        "MarketShoes" => "鞋",
        "MarketHats" => "帽子",
        "MarketGloves" => "手套",
        "MarketCloaks" => "斗篷、背包",
        "MarketArmor" => "護甲",
        "MarketHerder" => "空水袋",
        _ => "雜貨、武器、護甲、食物、鋪蓋、火把、水袋、酒",
    };

    // 這一村有沒有那一種人，由世界種子決定；rng 接著拿來決定他站哪裡、賣什麼
    private static bool Comes(ZoneManager zm, int wx, int wy, int salt, int percent, bool always, out Random rng)
    {
        rng = new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, salt));
        return (always && (wx, wy) == zm.Villages[0]) || rng.Next(100) < percent;
    }

    // 還沒生成的村莊也答得出來：一般村民的人數要看有沒有鐵匠與藥師
    public static bool HasSmith(ZoneManager zm, int wx, int wy) => Comes(zm, wx, wy, SmithSalt, SmithPercent, true, out _);
    public static bool HasApothecary(ZoneManager zm, int wx, int wy) => Comes(zm, wx, wy, ApothecarySalt, ApothecaryPercent, true, out _);

    // 這一村開店的人。屋裡擺的照 Village.BuildZone：
    // 鐵匠鐵砧 1（使用者定，數量照 v0.1 的鐵匠舖）、工作台 2～3、桌子 0～2；藥師桌子 1～2、煉藥桌 0～1、藤籃 2～3；肉販與皮匠的屋子照原本的住家
    private static void AddTradesmen(ZoneManager zm, Zone zone)
    {
        void Come(string who, int salt, int percent, bool always, params (string Blueprint, int Min, int Max)[] things)
        {
            if (Comes(zm, zone.WX, zone.WY, salt, percent, always, out var rng)) AddTradesman(zone, who, things, rng);
        }
        Come("Blacksmith", SmithSalt, SmithPercent, true, ("Anvil", 1, 1), ("Workbench", 2, 3), ("Table", 0, 2));
        Come("Apothecary", ApothecarySalt, ApothecaryPercent, true, ("Table", 1, 2), ("AlchemistTable", 0, 1), ("Basket", 2, 3));
        Come("Butcher", ButcherSalt, ButcherPercent, false);
        Come("Tanner", TannerSalt, TannerPercent, false);
        // 桌子、工作台、藤籃各 1～2 照 Qud 賣槍的帳篷（GunsmithTentContents 的 Table、GunsmithTable、Woven Basket）
        Come("Carpenter", CarpenterSalt, CarpenterPercent, true, ("Workbench", 1, 2), ("Table", 1, 2), ("Basket", 1, 2));
    }

    // 開店的人各在一間屋子裡靠牆的地方，2% 連攤子一起擺在屋外牆邊；屋子不夠才跟別人擠（照 Village.BuildZone）
    private static void AddTradesman(Zone zone, string who, (string Blueprint, int Min, int Max)[] things, Random rng)
    {
        var rooms = VillageBuilder.Rooms(zone, elders: false);
        var free = rooms.Where(r => !zone.Creatures.Any(o => o.IsTrader && r.Contains((o.X, o.Y)))).ToList();
        if (free.Count == 0) free = rooms.Count > 0 ? rooms : VillageBuilder.Rooms(zone, elders: true);
        if (free.Count == 0) return;
        var room = free[rng.Next(free.Count)];
        var spots = VillageBuilder.FreeSpots(zone, room);
        if (rng.Next(50) == 0 || spots.Walls.Count + spots.Others.Count == 0) spots = (VillageBuilder.OutsideWalls(zone, room), new());
        if (VillageBuilder.PickSpot(spots, rng) is not { } stand) return;
        var o = VillageBuilder.Place(zone, who, stand.x, stand.y, rng, zone.Tier);
        foreach (var item in Populations.Create(who, zone.Tier, rng)) o.GetPart<Inventory>()!.Add(item);
        foreach (var (thing, min, max) in things)
            for (var left = rng.Next(min, max + 1); left > 0 && VillageBuilder.PickSpot(spots, rng) is { } at; left--) VillageBuilder.Put(zone, thing, at.x, at.y, rng);
    }

    // 村長與村民身上的東西，像 Qud 那三種農夫。丘陵與峽谷是果農或牧人（AppleFarmer、PigFarmer 在 Hills_Creatures 與 DesertCanyon_Creatures 兩張表裡），
    // 其他地方是種蘆葦的（WatervineFarmer）。沒有背包的（舊存檔）補上背包；已經有東西的不動
    private static void GiveGoods(Zone zone, string land, Random rng)
    {
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Talker>() && !o.IsTrader).ToList())
        {
            if (o.GetPart<Inventory>() is { Objects.Count: > 0 }) continue;
            var bag = o.GetPart<Inventory>() ?? o.AddPart(new Inventory());
            var (own, wares) = land is "WorldHills" or "WorldCanyon" ? rng.Next(2) == 0 ? ("Fruit Farmer", "Fruit Wares") : ("Herder", "Meat Wares") : ("Reed Farmer", "");
            foreach (var item in Populations.Create(own, zone.Tier, rng)) bag.Add(item);
            if (wares.Length > 0) o.AddPart(new Restocker { Table = wares, Chance = FarmerRestockPercent }).Stock(rng, zone.Tier);
        }
    }
}
