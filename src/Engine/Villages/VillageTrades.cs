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

    // R23：小聚落照維生方式抽一種配商人，用自己的亂數，不動村子的
    public const int LivelihoodSalt = 120;

    // 靠水：自己或周圍 8 格（世界地圖的格）有河、湖、海、珊瑚礁
    private static bool Watered(ZoneManager zm, int wx, int wy)
    {
        var (cx, cy) = (wx / ZoneManager.ZonesPerCell, wy / ZoneManager.ZonesPerCell);
        return (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
            let x = cx + dx
            let y = cy + dy
            where x >= 0 && y >= 0 && x < ZoneManager.MapWidth && y < ZoneManager.MapHeight
            select zm.TerrainAt(x * ZoneManager.ZonesPerCell, y * ZoneManager.ZonesPerCell)).Any(TerrainFeatures.IsWater);
    }

    // 小聚落靠什麼維生（PLAN 的表）；地形不在表上就是空的。
    // 靠水多一種捕魚；聚落本身在河、湖、珊瑚礁上就固定捕魚
    public static List<string> Livelihoods(ZoneManager zm, int wx, int wy)
    {
        var land = zm.TerrainAt(wx, wy);
        if (TerrainFeatures.IsWater(land)) return new() { "捕魚" };
        var list = land switch
        {
            "WorldGrassland" => new List<string> { "種藥草", "種麥" },
            "WorldMarsh" or "WorldDesert" or "WorldJungle" => new() { "種藥草" },
            "WorldDeepJungle" => new() { "採毒腺" },
            "WorldReedMarsh" => new() { "種菜" },
            "WorldBananaGrove" => new() { "種水果" },
            "WorldHills" => new() { "養豬" },
            "WorldTaiga" => new() { "伐木" },
            "WorldTundra" or "WorldIceField" => new() { "打獵" },
            "WorldCanyon" or "WorldCraters" or "WorldMountains" => new() { "採礦" },
            _ => new List<string>(),
        };
        if (list.Count > 0 && Watered(zm, wx, wy)) list.Add("捕魚");
        return list;
    }

    // 這個聚落產什麼（藍圖名），照維生方式與地形；礦石只算那種地形的主礦
    public static List<string> ProductsOf(ZoneManager zm, int wx, int wy)
    {
        return Livelihoods(zm, wx, wy).Select(kind => ProductOf(zm, wx, wy, kind)).ToList();
    }

    // 那一種維生方式在這裡的產物
    public static string ProductOf(ZoneManager zm, int wx, int wy, string kind)
    {
        var land = zm.TerrainAt(wx, wy);
        return kind switch
        {
            "種藥草" or "種菜" => GameObjectFactory.Template(Terrains.Tag(land, "Plant"))!.GetPart<Harvestable>()!.Product,
            "種麥" => WheatStore.Wheat,
            "種水果" => "Banana",
            "採毒腺" => "VenomGland",
            "捕魚" => "FishMeat",
            "養豬" => "BoarMeat",
            "伐木" => "SpruceWood",
            // 凍原與冰原都有冬狼
            "打獵" => "WinterWolfPelt",
            _ => Terrains.Tag(land, "Mine").Split(':')[0],
        };
    }

    // 這裡賣這種產物的是哪一種商人（藍圖名）；沒有是空的
    public static string SellerOf(ZoneManager zm, int wx, int wy, string product)
    {
        var at = ProductsOf(zm, wx, wy).IndexOf(product);
        return at < 0 ? "" : TraderOf(Livelihoods(zm, wx, wy)[at]);
    }

    // 賣麵粉的：貨是村裡的磨坊磨好送來的（GameState.Processing），補貨只補錢
    public const string Miller = "Miller", Flour = "Flour";

    // 維生方式對應的商人（貨只用已有的東西；賣菜的「菜販」賣蘆葦根）
    public static string TraderOf(string livelihood) => livelihood switch
    {
        "種藥草" or "採毒腺" => "Apothecary",
        "種麥" => Miller,
        "種菜" => "Greengrocer",
        "種水果" => "MarketFruit",
        "捕魚" => "MarketFish",
        "養豬" => "Butcher",
        "伐木" => "Carpenter",
        "打獵" => "Tanner",
        "採礦" => "Blacksmith",
        _ => "",
    };

    // 這個聚落抽到靠哪一種維生；地形不在表上是 null
    public static string? LivelihoodOf(ZoneManager zm, int wx, int wy)
    {
        var kinds = Livelihoods(zm, wx, wy);
        return kinds.Count == 0 ? null : kinds[new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, LivelihoodSalt)).Next(kinds.Count)];
    }

    // 這一村照維生方式配的商人；沒有對應的是 null
    public static string? LivelihoodTrader(ZoneManager zm, int wx, int wy) =>
        LivelihoodOf(zm, wx, wy) is { } kind && TraderOf(kind) is { Length: > 0 } trader ? trader : null;

    // 村子原本的人都定好種族與名字之後才來：開店的人進村，再給每個人身上的東西。
    // 種族與名字的抽法跟其他村民一樣
    // trades 是開店的人來不來：大聚落多出來的區不來，都在中心
    public static void Fill(ZoneManager zm, Zone zone, string land, bool trades = true)
    {
        Random Rng(int salt) => new(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, salt));
        if (trades)
        {
            AddTradesmen(zm, zone);
            // R23：小聚落照維生方式再放一位對應的商人；已經有那一種就不重複
            if (zm.SettlementAt(zone.WX, zone.WY) is { Size: SettlementSize.Small }
                && LivelihoodTrader(zm, zone.WX, zone.WY) is { } who && !zone.AllObjects().Any(o => o.Blueprint == who))
                AddTradesman(zone, VillagePlan.Of(zm, zone.WX, zone.WY), who, Counter, new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, LivelihoodSalt + 1)));
        }
        // 大聚落多出來的區也可能有一間旅店
        VillageBuilder.AddTavern(zone, VillagePlan.Of(zm, zone.WX, zone.WY), Rng(VillageBuilder.TavernSalt));
        var home = zm.HomeOf(zone.WX, zone.WY)!.Value;
        var card = zm.Cards.Village(home.x, home.y)!;
        VillageBuilder.AssignRaces(zone, zm.NationAt(zone.WX, zone.WY), Rng(FolkSalt), card.Place.Id == "between" ? card.Nation.Neighbor : null, Rng(SideSalt));
        Person.NamePeople(zone, zm, Rng(NameSalt), Person.LeanOf(card.Nation.Life.Id), Rng(TemperSalt));
        Relations.Assign(zone, zm, Rng(Relations.Salt));
        GiveGoods(zone, land, Rng(GoodsSalt));
    }

    // 這一村有沒有那一種人，由世界種子決定；rng 接著拿來決定他站哪裡、賣什麼
    private static bool Comes(ZoneManager zm, int wx, int wy, int salt, int percent, bool always, out Random rng)
    {
        rng = new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, salt));
        return (always && (wx, wy) == zm.Villages[0]) || rng.Next(100) < percent;
    }

    // 還沒生成的村莊也答得出來：一般村民的人數要看有沒有鐵匠與藥師
    public static bool HasSmith(ZoneManager zm, int wx, int wy) => Comes(zm, wx, wy, SmithSalt, SmithPercent, true, out _);
    public static bool HasApothecary(ZoneManager zm, int wx, int wy) => Comes(zm, wx, wy, ApothecarySalt, ApothecaryPercent, true, out _);

    // 商人（V2）：開局村與做買賣的村子一定有，其他村照 ZoneSeed 的 salt 7 擲 30%
    public static bool HasMerchant(ZoneManager zm, int wx, int wy) => (wx, wy) == zm.Villages[0] || zm.Cards.Village(wx, wy)?.Place.Id == "market"
        || new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.MerchantSalt)).Next(100) < VillageBuilder.MerchantChancePercent;

    // 這個聚落的中心有哪幾種人開店（藍圖名），格局照它蓋房子；旅店另外算
    public static List<string> ShopsOf(ZoneManager zm, int wx, int wy)
    {
        var shops = new List<string>();
        void Add(string who, bool comes) { if (comes && !shops.Contains(who)) shops.Add(who); }
        Add("Merchant", HasMerchant(zm, wx, wy));
        Add("Blacksmith", HasSmith(zm, wx, wy));
        Add("Apothecary", HasApothecary(zm, wx, wy));
        Add("Carpenter", Comes(zm, wx, wy, CarpenterSalt, CarpenterPercent, true, out _));
        Add("Butcher", Comes(zm, wx, wy, ButcherSalt, ButcherPercent, false, out _));
        Add("Tanner", Comes(zm, wx, wy, TannerSalt, TannerPercent, false, out _));
        if (zm.SettlementAt(wx, wy) is { Size: SettlementSize.Small } && LivelihoodTrader(zm, wx, wy) is { } who) Add(who, true);
        return shops;
    }

    // 沒有另外寫屋裡擺什麼的店：桌子當櫃檯，藤籃裝貨（舊版 v0.1.7 的雜貨鋪是桌子、椅子、櫃子、箱子、木桶）
    private static readonly (string Blueprint, int Min, int Max)[] Counter = { ("Table", 1, 1), ("Basket", 1, 2) };

    // 這一村開店的人。屋裡擺的照 Village.BuildZone：
    // 鐵匠鐵砧 1（使用者定，數量照 v0.1 的鐵匠舖）、工作台 2～3、桌子 0～2；藥師桌子 1～2、煉藥桌 0～1、藤籃 2～3
    private static void AddTradesmen(ZoneManager zm, Zone zone)
    {
        void Come(string who, int salt, int percent, bool always, params (string Blueprint, int Min, int Max)[] things)
        {
            if (Comes(zm, zone.WX, zone.WY, salt, percent, always, out var rng)) AddTradesman(zone, VillagePlan.Of(zm, zone.WX, zone.WY), who, things, rng);
        }
        Come("Blacksmith", SmithSalt, SmithPercent, true, ("Anvil", 1, 1), ("Workbench", 2, 3), ("Table", 0, 2));
        Come("Apothecary", ApothecarySalt, ApothecaryPercent, true, ("Table", 1, 2), ("AlchemistTable", 0, 1), ("Basket", 2, 3));
        Come("Butcher", ButcherSalt, ButcherPercent, false, Counter);
        Come("Tanner", TannerSalt, TannerPercent, false, Counter);
        // 桌子、工作台、藤籃各 1～2 照 Qud 賣槍的帳篷（GunsmithTentContents 的 Table、GunsmithTable、Woven Basket）
        Come("Carpenter", CarpenterSalt, CarpenterPercent, true, ("Workbench", 1, 2), ("Table", 1, 2), ("Basket", 1, 2));
    }

    // 開店的人在自己的店裡靠牆的地方，2% 連攤子一起擺在屋外牆邊；沒有自己的店才借住家、最後才跟別人擠（照 Village.BuildZone）
    private static void AddTradesman(Zone zone, VillagePlan plan, string who, (string Blueprint, int Min, int Max)[] things, Random rng)
    {
        var rooms = VillageBuilder.Rooms(zone, elders: false);
        var free = rooms.Where(r => !zone.Creatures.Any(o => o.IsTrader && r.Contains((o.X, o.Y)))).ToList();
        if (plan.HouseOf(who) is { } own) free = new() { own.Cells.ToHashSet() };
        else free.RemoveAll(r => plan.HouseAt(r.First().x, r.First().y) is { IsHome: false });
        if (free.Count == 0) free = rooms.Count > 0 ? rooms : VillageBuilder.Rooms(zone, elders: true);
        if (free.Count == 0) return;
        var room = free[rng.Next(free.Count)];
        var spots = VillageBuilder.FreeSpots(zone, room);
        if (rng.Next(50) == 0 || spots.Walls.Count + spots.Others.Count == 0) spots = (VillageBuilder.OutsideWalls(zone, room), new());
        if (VillageBuilder.PickSpot(spots, rng) is not { } stand) return;
        var o = VillageBuilder.Place(zone, who, stand.x, stand.y, rng, zone.Tier);
        foreach (var item in Populations.Create(who, zone.Tier, rng)) o.GetPart<Inventory>()!.Add(item);
        // 磨坊一直在磨，店裡本來就有一些
        if (who == Miller)
        {
            var flour = GameObjectFactory.Create(Flour, rng);
            flour.GetPart<Stacker>()!.Count = GameState.MostCarried;
            Restocker.TakeLocal(o, flour);
        }
        foreach (var (thing, min, max) in things)
            for (var left = rng.Next(min, max + 1); left > 0 && VillageBuilder.PickSpot(spots, rng) is { } at; left--) VillageBuilder.Put(zone, thing, at.x, at.y, rng);
    }

    // 村長與村民身上的東西，像 Qud 那三種農夫。丘陵與峽谷是果農或牧人（AppleFarmer、PigFarmer 在 Hills_Creatures 與 DesertCanyon_Creatures 兩張表裡），
    // 其他地方是種蘆葦的（WatervineFarmer）。已經有東西的不動
    private static void GiveGoods(Zone zone, string land, Random rng)
    {
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Talker>() && !o.IsTrader).ToList())
        {
            var bag = o.GetPart<Inventory>()!;
            if (bag.Objects.Count > 0) continue;
            var (own, wares) = land is "WorldHills" or "WorldCanyon" ? rng.Next(2) == 0 ? ("Fruit Farmer", "Fruit Wares") : ("Herder", "Meat Wares") : ("Reed Farmer", "");
            foreach (var item in Populations.Create(own, zone.Tier, rng)) bag.Add(item);
            if (wares.Length > 0) o.AddPart(new Restocker { Table = wares, Chance = FarmerRestockPercent }).Stock(rng, zone.Tier);
        }
    }
}
