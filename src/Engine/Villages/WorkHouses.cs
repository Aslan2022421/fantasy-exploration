namespace FantasyExploration.Engine;

// 店與住家以外的房子：靠什麼維生、抽到什麼特色決定蓋哪幾種（規格見 design/plan/world.md「聚落的房間」）。
// 每種裡面有村民工作的地方（Workplace），白天會去用（GameState.Working）。
// Open 是露天的：不鋪木地板，圍的是 Wall、門是 Gate。Animal 是養在裡面的
public sealed record WorkHouse(string Id, params (string Blueprint, int Min, int Max)[] Things)
{
    public bool Open { get; init; }
    public string Wall { get; init; } = "HouseWall";
    public string Gate { get; init; } = "Door";

    // 牆塌掉幾 %
    public int Broken { get; init; }
}

public static class WorkHouses
{
    // 用自己的亂數，不動村子生成的
    public const int Salt = 128;

    // 工作的地方各兩個、藤籃數量跟著店家的櫃檯，都是自訂；穀倉的箱子 3、木桶 2 照舊版 v0.1.7 的 barn；
    // 豬與馬 2～6 照 Qud 市集牲口欄的山羊（Market Pen）；墳照舊版墓地一排一排、空三成
    private static readonly WorkHouse[] All =
    {
        new("Granary", ("GrainCrate", 3, 3), ("Barrel", 2, 2)),
        new("DryingHouse", ("DryingRack", 2, 2), ("Basket", 1, 2)),
        new("Sawmill", ("SawBench", 2, 2), ("Basket", 1, 2)),
        new("TanHouse", ("TanningRack", 2, 2), ("Barrel", 1, 2)),
        new("SmelterHouse", ("Smelter", 1, 1), ("Workbench", 1, 1), ("Basket", 1, 2)),
        new("FishHouse", ("FishTable", 2, 2), ("Barrel", 1, 2)),
        // 磨坊的手推磨、釀酒工坊的蒸餾器照 DF 的 Quern、Still
        new("Mill", ("Quern", 2, 2), ("Basket", 1, 2)),
        new("Brewery", ("Still", 2, 2), (Barrel, 2, 2)),
        new("Pigsty", ("Trough", 2, 2), ("Pig", 2, 6)) { Open = true, Wall = "Fence", Gate = "FenceGate" },
        new("Stable", ("Trough", 2, 2), ("Horse", 2, 6)),
        new("Library", ("Bookshelf", 3, 4), ("Table", 1, 1), ("Chair", 1, 2)),
        new("Watchtower", ("LookoutPost", 1, 1), ("Chair", 1, 1)),
        new(Graveyard) { Open = true, Wall = "Fence", Gate = "FenceGate" },
        new("BurntHouse") { Open = true, Wall = "CharredWall", Gate = "OldDoor", Broken = 30 },
        // 鎮公所、兵營、城堡照舊版 v0.1.7 的 hall、barracks、castle（櫃子換成藤籃）；祭壇等有信仰再放
        new("Hall", ("HallDesk", 2, 2), ("Chair", 3, 3), ("Basket", 1, 1)),
        new(Barracks, ("GuardBed", Guards, Guards), ("Basket", 1, 1)),
        new(Castle, ("Throne", 1, 1), ("Table", 2, 2), ("Chair", 4, 4), ("Basket", 2, 2)),
    };

    // 熔爐停工：郊外的主礦都挖光了。沒有郊外的大聚落照舊開工
    public static bool IsIdle(ZoneManager zm, GameObject place) => place.Blueprint == "Smelter" && place.Zone is { } zone
        && zm.SettlementAt(zone.WX, zone.WY) is { } s && zm.MinedOut(s);

    // 裝酒的桶子
    public const string Barrel = "Barrel";

    public const string Castle = "Castle", Barracks = "Barracks", Guard = "Guard", GuardBed = "GuardBed";

    // 一座兵營幾個衛兵：一張床一個；其中幾個守夜（自訂），其他的站白天
    public const int Guards = 5, NightGuards = 3;

    private const string Graveyard = "Graveyard", Grave = "VillageGrave";
    private const int EmptyGravePercent = 30;

    public static WorkHouse? Of(string use) => All.FirstOrDefault(h => h.Id == use);
    public static bool IsOpen(string use) => Of(use)?.Open == true;

    // 這個聚落中心要蓋哪幾種，前面的先挑地；地不夠時少的是每個聚落都有的穀倉
    public static List<string> For(ZoneManager zm, int wx, int wy)
    {
        var list = new List<string>();
        void Add(string? use) { if (use != null && !list.Contains(use)) list.Add(use); }
        Add(VillageTrades.LivelihoodOf(zm, wx, wy) switch
        {
            "種藥草" or "採毒腺" => "DryingHouse",
            "伐木" => "Sawmill",
            "打獵" => "TanHouse",
            "採礦" => "SmelterHouse",
            "養豬" => "Pigsty",
            "捕魚" => "FishHouse",
            "種麥" => "Mill",
            _ => null,
        });
        // 種麥的還有釀酒工坊；兩間的麥子都放在穀倉，所以穀倉先挑地
        if (VillageTrades.LivelihoodOf(zm, wx, wy) == "種麥")
        {
            Add("Granary");
            Add("Brewery");
        }
        var card = zm.Cards.Village(wx, wy);
        Add(card?.Place.Id switch
        {
            "market" => "Stable",
            "books" => "Library",
            "besieged" or "between" => "Watchtower",
            "eerie" => Graveyard,
            "burnt" => "BurntHouse",
            _ => null,
        });
        if (card?.Where.Id == "inn") Add("Stable");
        Add("Granary");
        return list;
    }

    // 這一區有哪些公家的房子（使用者同意，照舊版 v0.1.7）：城鎮、要地有鎮公所與兵營；城堡、要塞再加城堡，兵營與旅店各兩間。
    // 鎮公所在中心，其他的放到多出來的區，沒有多的區才擠在中心；大聚落只多一區時，兵營只有一間、旅店不加
    public static List<string> Civic(ZoneManager zm, int wx, int wy)
    {
        var list = new List<string>();
        if (zm.SettlementAt(wx, wy) is not { } s || s.Size == SettlementSize.Small) return list;
        var more = s.Zones.Where(z => z != s.Home && !s.Markets.Contains(z)).ToList();
        var large = s.Size == SettlementSize.Large;
        if (s.Home == (wx, wy))
        {
            list.Add("Hall");
            if (more.Count == 0) list.Add(Barracks);
            return list;
        }
        var at = more.IndexOf((wx, wy));
        if (at == 0 && large) list.Add(Castle);
        if (at == 1 && large) list.Add(VillageBuilder.Innkeeper);
        if (at == 0 || (at == 1 && large)) list.Add(Barracks);
        return list;
    }

    // 麥子釀成哪一種酒（一杯的藍圖名）
    private const string Brewed = "BeerMug";

    public const string Biscuit = "Biscuit";

    // 種麥的村子，廚房的灶也有人來做餅乾：2 份麵粉做 2 份（DF），送給磨坊主人賣
    public static void OpenKitchen(ZoneManager zm, Zone zone)
    {
        if (VillageTrades.LivelihoodOf(zm, zone.WX, zone.WY) != "種麥") return;
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Oven>() && !o.HasPart<Workplace>()).ToList())
            o.AddPart(new Workplace { Does = "烤餅乾", Uses = VillageTrades.Flour, Needs = 2, Yield = 2, Makes = Biscuit, SellsTo = VillageTrades.Miller });
    }

    // 在那裡工作做得出什麼（藍圖名），歸工作的人；空的是沒有東西。毒腺一個 50 枚，不讓村民人人都有
    private static string MadeIn(ZoneManager zm, int wx, int wy, string use)
    {
        var kind = VillageTrades.LivelihoodOf(zm, wx, wy);
        var product = kind == null ? "" : VillageTrades.ProductOf(zm, wx, wy, kind);
        return use switch
        {
            "DryingHouse" => product == "VenomGland" ? "" : product,
            "Sawmill" or "FishHouse" => product,
            "TanHouse" => "CuredLeather",
            "Mill" => VillageTrades.Flour,
            "Brewery" => Brewed,
            "SmelterHouse" => product switch { "CopperOre" => "BronzeIngot", "IronOre" => "IronIngot", _ => "" },
            _ => "",
        };
    }

    // 房子蓋好、人站好之後擺東西；擋路的不堵住屋裡任何一格
    public static void Furnish(ZoneManager zm, Zone zone, VillagePlan plan, Random rng)
    {
        AddGuards(zone, plan, rng);
        foreach (var house in plan.Houses)
        {
            if (Of(house.Use) is not { } kind) continue;
            var room = house.Cells.ToHashSet();
            if (kind.Id == Graveyard) { AddGraves(zone, house, rng); continue; }
            var made = MadeIn(zm, zone.WX, zone.WY, kind.Id);
            // 麥子放在穀倉的糧箱；地不夠沒蓋成穀倉的，放在磨坊的藤籃
            var store = VillageTrades.LivelihoodOf(zm, zone.WX, zone.WY) != "種麥" ? "" : kind.Id == "Granary" ? "GrainCrate" : kind.Id == "Mill" && plan.HouseOf("Granary") == null ? "Basket" : "";
            var spots = VillageBuilder.FreeSpots(zone, room);
            foreach (var (thing, min, max) in kind.Things)
                for (var left = rng.Next(min, max + 1); left > 0; left--)
                {
                    if (GameObjectFactory.Template(thing)!.IsCreature)
                    {
                        AddAnimal(zone, thing, room, rng);
                        continue;
                    }
                    if (VillageBuilder.PickSpot(spots, rng) is not { } at) break;
                    VillageBuilder.Put(zone, thing, at.x, at.y, rng);
                    foreach (var o in zone.ObjectsAt(at.x, at.y).ToList())
                    {
                        o.GetPart<Workplace>()?.Make(made);
                        if (o.Blueprint == store) o.AddPart(new WheatStore()).Fill(GameState.MostCarried, rng);
                    }
                }
        }
    }

    // 衛兵站定點（Qud 的 Guard）：守夜的站在城堡與兵營的門旁，沒有城堡的加上鎮公所；白天的站在城堡裡，沒有城堡的在公家房子的牆外
    private static void AddGuards(Zone zone, VillagePlan plan, Random rng)
    {
        if (plan.HouseOf(Barracks) is not { } barracks) return;
        var castle = plan.HouseOf(Castle);
        var outside = new[] { castle, plan.HouseOf("Hall"), barracks }.OfType<House>().SelectMany(h => VillageBuilder.OutsideWalls(zone, h.Cells.ToHashSet())).Distinct().ToList();
        var gates = new[] { castle ?? plan.HouseOf("Hall"), barracks }.OfType<House>().ToList();
        for (var i = 0; i < Guards; i++)
        {
            var night = i < NightGuards;
            var spots = !night && castle != null ? VillageBuilder.FreeSpots(zone, castle.Cells).Others : outside.ToList();
            if (spots.Count == 0) spots = VillageBuilder.FreeSpots(zone, barracks.Cells).Others;
            if (spots.Count == 0) return;
            var (x, y) = spots[rng.Next(spots.Count)];
            if (night)
            {
                var gate = gates[i % gates.Count];
                var door = plan.Doors.First(d => gate.OnWall(d.x, d.y));
                (x, y) = spots.OrderBy(p => (p.x - door.x) * (p.x - door.x) + (p.y - door.y) * (p.y - door.y)).ThenBy(p => p).First();
            }
            outside.Remove((x, y));
            var guard = VillageBuilder.Place(zone, Guard, x, y, rng, zone.Tier).GetPart<Brain>()!;
            if (night) guard.WatchesNights();
        }
    }

    // 養在裡面的是村子的；不閒晃，不然村民開了門就跑出去
    private static void AddAnimal(Zone zone, string blueprint, HashSet<(int x, int y)> room, Random rng)
    {
        var (walls, others) = VillageBuilder.FreeSpots(zone, room);
        var free = walls.Concat(others).ToList();
        if (free.Count == 0) return;
        var (x, y) = free[rng.Next(free.Count)];
        var animal = VillageBuilder.Place(zone, blueprint, x, y, rng, zone.Tier);
        animal.GetPart<Physics>()!.Owner = zone.VillageFaction;
        animal.GetPart<Brain>()!.StayHome();
    }

    // 墳隔一格一座，中間留著走路
    private static void AddGraves(Zone zone, House yard, Random rng)
    {
        var free = VillageBuilder.FreeSpots(zone, yard.Cells);
        foreach (var (x, y) in free.Walls.Concat(free.Others).OrderBy(p => p).ToList())
            if ((x - yard.Walls.X1) % 2 == 0 && (y - yard.Walls.Y1) % 2 == 0 && rng.Next(100) >= EmptyGravePercent)
                VillageBuilder.Put(zone, Grave, x, y, rng);
    }
}

// 村民工作的地方：站在旁邊做。Does 是在做什麼（查看那個人時看得到），Makes 是做得出什麼。
// 要用掉材料的寫 Uses（藍圖名）：一次用 Needs 份，做出 Yield 份，送給 SellsTo 那種人賣；Fills 是要用哪一種空的容器裝（GameState.Processing）
public sealed class Workplace : Part
{
    public string Does { get; set; } = "";
    public string Makes { get; set; } = "";
    public string Uses { get; set; } = "";
    public int Needs { get; set; } = 1;
    public int Yield { get; set; } = 1;
    public string SellsTo { get; set; } = "";
    public string Fills { get; set; } = "";

    public bool UsesUp => Uses != "" && Makes != "";

    // 上次是第幾回合有人來；跟椅子一樣，50 回合內不給別人
    public int LastIdleUsed { get; set; } = -GameState.IdleReuse;

    internal void Make(string blueprint) => Makes = blueprint;
    internal void IdleUsed(int turn) => LastIdleUsed = turn;
}

// 正在工作：只用來看得出他在做什麼，走開就沒了。Ore 是在挖哪一種礦岩（藍圖名），旁邊沒有那種礦岩了也停
public sealed class WorkingEffect : Effect, IHandle<EndTurnEvent>
{
    public WorkingEffect() => Duration = Indefinite;

    public string Does { get; set; } = "";
    public string Ore { get; set; } = "";
    public int AtX { get; set; }
    public int AtY { get; set; }

    public override string Name => Does;
    public override bool CountsDown => false;

    public bool HandleEvent(EndTurnEvent e)
    {
        if ((Parent.X, Parent.Y) != (AtX, AtY) || Parent.HasEffect<AsleepEffect>() || Ore != "" && !GameState.OreBeside(Parent.Zone!, AtX, AtY, Ore)) Parent.RemoveEffect(this);
        return true;
    }
}
