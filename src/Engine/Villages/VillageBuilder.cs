namespace FantasyExploration.Engine;

// 村莊：照 VillagePlan 的格局蓋房子，第一間是村長的，村民分散在整個村子（Qud 的 Village.BuildZone）；廣場上有幾隻山羊。
// 屋裡擺什麼、認得出每一間屋子在 VillageBuilder.Rooms
public static partial class VillageBuilder
{
    // 商人（V2）：開局村一定有，其他村 30%（照 Qud）。機率用 ZoneSeed 加沒用過的 salt 7，不動村子生成的亂數
    public const int MerchantChancePercent = 30;
    public const int MerchantSalt = 7;

    // 火把架用的 salt，跟商人一樣不動村子生成的亂數
    public const int LampSalt = 9;

    // 一般村民幾個人、站在哪用的亂數
    public const int FolkSalt = 71;

    // 一般村民 4～10 人（BuildZone 的 Stat.Random(4, 10)），跟幾間房子無關
    public const int FewestFolk = 4, MostFolk = 10;

    // 村長在屋裡，1% 在屋外（BuildZone 的 If.OneIn(100)）
    private const int ElderOutsidePercent = 1;

    // 開局村與大聚落多出來的區（home）以外，沒有鐵匠多 1 人，沒有藥師也多 1 人（BuildZone 的 flag5、flag6）
    public static int CountFolk(bool home, bool smith, bool apothecary, Random rng) =>
        rng.Next(FewestFolk, MostFolk + 1) + (home || smith ? 0 : 1) + (home || apothecary ? 0 : 1);

    // merchantRng 不是 null 時再放一位商人（V2）；folkRng 決定村民站在哪；elder 是有沒有村長，沒有的話第一間也是一般住家
    public static void Build(Zone zone, VillagePlan plan, int folk, Random rng, Random folkRng, Random? merchantRng = null, bool elder = true)
    {
        foreach (var house in plan.Houses) Raise(zone, house, plan, rng);
        // 旅店往二樓的樓梯，先放好，其他東西才會避開
        if (InnUpstairs.Of(plan) is { } up) zone.Add(GameObjectFactory.Create(InnUpstairs.GoingUp, rng), up.Stairs.x, up.Stairs.y);
        // 住家的床與桌子靠牆（Villages_BuildingContents_Dwelling_House 的 *Sleep、*Storage：AlongInsideWall），村長家多一個箱子
        for (var i = 0; i < plan.Houses.Count; i++)
        {
            if (!plan.Houses[i].IsHome) continue;
            var spots = FreeSpots(zone, plan.Houses[i].Cells);
            foreach (var thing in i == 0 && elder ? new[] { "Bed", "Table", "Chest" } : new[] { "Bed", "Table" })
                if (PickSpot(spots, rng) is { } at) Put(zone, thing, at.x, at.y, rng);
        }
        if (elder)
        {
            var home = plan.Houses[0].Cells.ToHashSet();
            Stand(zone, Leaders.Blueprint, rng.Next(100) < ElderOutsidePercent ? OutsideWalls(zone, home) : Empty(zone, home), rng);
        }
        // 每個人隨機挑一塊地、再挑裡面一格空的（ZoneBuilderSandbox.PlaceObject），屋裡屋外都有
        for (; folk > 0; folk--) Stand(zone, "Villager", Empty(zone, plan.Regions[folkRng.Next(plan.Regions.Count)]), folkRng);
        for (var i = 0; i < 3; i++) Stand(zone, "Goat", Empty(zone, plan.Regions[plan.SquareRegion]), rng);
        if (merchantRng != null) AddMerchant(zone, plan, merchantRng);
    }

    private static List<(int x, int y)> Empty(Zone zone, IEnumerable<(int x, int y)> cells) => cells.Where(p => zone.ObjectsAt(p.x, p.y).Count == 1).OrderBy(p => p).ToList();

    // 站在其中一格；都滿了就站在村子中央附近
    private static GameObject Stand(Zone zone, string blueprint, List<(int x, int y)> spots, Random rng)
    {
        var (x, y) = spots.Count > 0 ? spots[rng.Next(spots.Count)] : (Zone.Width / 2, Zone.Height / 2);
        return Place(zone, blueprint, x, y, rng);
    }

    // 雞與小甲蟲（G16）：用自己的亂數，而且等一區的其他東西都放好了才放（ZoneManager.GetZone），不佔別人的位置
    public const int ChickenSalt = 86, BeetleSalt = 106;

    // 村子養的雞：屬於這個村子，2～4 隻在廣場附近
    public static void AddChickens(Zone zone, VillagePlan plan, Random rng)
    {
        for (var i = rng.Next(2, 5); i > 0; i--)
        {
            var chicken = Stand(zone, "Chicken", Empty(zone, plan.Regions[plan.SquareRegion]), rng);
            chicken.GetPart<Brain>()!.JoinFaction(zone.VillageFaction);
            chicken.GetPart<Physics>()!.Owner = zone.VillageFaction;
        }
    }

    // 小甲蟲：村莊 1～3 隻，野外的地表偶爾有；不在屋裡、門口、門前與路上
    public static void ScatterBeetles(Zone zone, Random rng, bool village)
    {
        var count = village ? rng.Next(1, 4) : rng.Next(100) < 35 ? rng.Next(1, 4) : 0;
        for (var tries = 0; count > 0 && tries < 200; tries++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            var cell = zone.ObjectsAt(x, y).ToList();
            if (cell.Count != 1 || cell[0].GetPart<Render>() is not { RenderLayer: 0 } || cell[0].HasTag("Stairs")) continue;
            if (Indoors(zone, x, y) || ByDoor(zone, x, y) || cell[0].HasTag("Road")) continue;
            zone.Add(GameObjectFactory.Create("GroundBeetle", rng), x, y);
            count--;
        }
    }

    // 商人在自己的雜貨舖裡，1% 在屋外牆邊（照 Qud 的 Village：PlaceObjectInBuilding，If.OneIn(100) 是 Outside）。
    // 沒有蓋雜貨舖的，隨機挑一間村長家以外的屋子；用門和箱子認房子，有箱子的那一間是村長家
    public static void AddMerchant(Zone zone, VillagePlan plan, Random rng)
    {
        var rooms = Rooms(zone, elders: false);
        if (rooms.Count == 0) return;
        var room = plan.HouseOf("Merchant")?.Cells.ToHashSet() ?? rooms[rng.Next(rooms.Count)];
        // 屋裡只剩地板的格子；屋外是貼著牆、什麼都沒有的格子
        var inside = Empty(zone, room);
        var outside = OutsideWalls(zone, room);
        var spots = (rng.Next(100) == 0 ? outside : inside) is { Count: > 0 } wanted ? wanted : inside.Count > 0 ? inside : outside;
        if (spots.Count > 0) Stand(zone, "Merchant", spots, rng);
    }

    // 開局村的商人固定賣一把鎬（Qud 只有 MafeoWares 那一位商人賣；放在開局村是自訂）
    public static void SellPickaxe(Zone zone)
    {
        if (zone.Creatures.FirstOrDefault(o => o.Blueprint == "Merchant") is not { } merchant) return;
        merchant.GetPart<Restocker>()!.AlwaysStock("CopperPickaxe");
        var pick = GameObjectFactory.Create("CopperPickaxe");
        pick.Tags[Restocker.StockTag] = "1";
        merchant.GetPart<Inventory>()!.Add(pick);
    }

    // 決定每個人是兩國裡哪一國的人用的 salt（中立地帶的村子）
    public const int SideSalt = 40;

    // 還沒有種族的村民、村長、商人各是哪一族，照所在國家的比例。整個村子都放好了才套，用自己的亂數，房子、位置、物品不受影響。
    // other 是中立地帶的另一國：每個人先一半一半決定是哪一國的人，再照那一國的比例；sideRng 只用來決定是哪一國
    public static void AssignRaces(Zone zone, Nation nation, Random rng, Nation? other = null, Random? sideRng = null)
    {
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Talker>() && !o.HasPart<Species>()).ToList())
        {
            var home = other != null && sideRng!.Next(2) == 0 ? other : nation;
            var (one, two) = home.PickParents(rng);
            Species.Apply(o, one, two);
        }
    }

    // 蓋一間：木地板鋪滿（牆與門底下也有），牆接到哪幾邊就畫哪一種。露天的不鋪地板
    private static void Raise(Zone zone, House house, VillagePlan plan, Random rng)
    {
        var kind = WorkHouses.Of(house.Use);
        foreach (var (x, y) in house.Cells)
        {
            if (!house.Open || kind?.Broken > 0) foreach (var old in zone.ObjectsAt(x, y).ToList()) zone.Remove(old);
            if (!house.Open) zone.Add(GameObjectFactory.Create("WoodFloor", rng), x, y);
            else if (kind!.Broken > 0) zone.Add(GameObjectFactory.Create(RuinBuilder.Rubble, rng), x, y);
            if (plan.Doors.Contains((x, y))) { zone.Add(GameObjectFactory.Create(kind?.Gate ?? "Door", rng), x, y); continue; }
            if (!house.OnWall(x, y) || (kind != null && rng.Next(100) < kind.Broken)) continue;
            var wall = GameObjectFactory.Create(kind?.Wall ?? "HouseWall", rng);
            if (kind?.Wall != MarketBuilder.Fence) wall.GetPart<Render>()!.RenderString = (house.OnWall(x, y - 1), house.OnWall(x, y + 1), house.OnWall(x - 1, y), house.OnWall(x + 1, y)) switch
            {
                (false, true, false, true) => "╔",
                (false, true, true, false) => "╗",
                (true, false, false, true) => "╚",
                (true, false, true, false) => "╝",
                (true, true, _, _) => "║",
                _ => "═",
            };
            wall.GetPart<Physics>()!.Owner = zone.VillageFaction;
            zone.Add(wall, x, y);
        }
    }

    // 屋裡的東西都是這個村子那一派的，連裡面裝的一起；牆也是，挖了算動別人的東西
    internal static void Put(Zone zone, string blueprint, int x, int y, Random rng)
    {
        var o = GameObjectFactory.Create(blueprint, rng, zone.Tier);
        foreach (var owned in (o.GetPart<Inventory>()?.Objects ?? new()).Append(o)) owned.GetPart<Physics>()!.Owner = zone.VillageFaction;
        zone.Add(o, x, y);
    }

    // 生物放在指定的格子，進不去就放旁邊；tier 是身上的貨照第幾階
    internal static GameObject Place(Zone zone, string blueprint, int x, int y, Random rng, int tier = 1)
    {
        var c = GameObjectFactory.Create(blueprint, rng, tier);
        // 村民、村長、商人是這個村子的人
        if (c.HasPart<Talker>()) c.GetPart<Brain>()!.JoinFaction(zone.VillageFaction);
        for (var r = 0; r < 5; r++)
            for (var dx = -r; dx <= r; dx++)
                for (var dy = -r; dy <= r; dy++)
                    if (zone.CanEnter(c, x + dx, y + dy))
                    {
                        zone.Add(c, x + dx, y + dy);
                        c.GetStat(Stats.Energy)!.BaseValue = rng.Next(1000);
                        return c;
                    }
        return c;
    }
}
