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
        new("Pigsty", ("Trough", 2, 2), ("Pig", 2, 6)) { Open = true, Wall = "Fence", Gate = "FenceGate" },
        new("Stable", ("Trough", 2, 2), ("Horse", 2, 6)),
        new("Library", ("Bookshelf", 3, 4), ("Table", 1, 1), ("Chair", 1, 2)),
        new("Watchtower", ("LookoutPost", 1, 1), ("Chair", 1, 1)),
        new(Graveyard) { Open = true, Wall = "Fence", Gate = "FenceGate" },
        new("BurntHouse") { Open = true, Wall = "CharredWall", Gate = "OldDoor", Broken = 30 },
    };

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
            _ => null,
        });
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
            "SmelterHouse" => product switch { "CopperOre" => "BronzeIngot", "IronOre" => "IronIngot", _ => "" },
            _ => "",
        };
    }

    // 房子蓋好、人站好之後擺東西；擋路的不堵住屋裡任何一格
    public static void Furnish(ZoneManager zm, Zone zone, VillagePlan plan, Random rng)
    {
        foreach (var house in plan.Houses)
        {
            if (Of(house.Use) is not { } kind) continue;
            var room = house.Cells.ToHashSet();
            if (kind.Id == Graveyard) { AddGraves(zone, house, rng); continue; }
            var made = MadeIn(zm, zone.WX, zone.WY, kind.Id);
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
                    foreach (var o in zone.ObjectsAt(at.x, at.y)) o.GetPart<Workplace>()?.Make(made);
                }
        }
    }

    // 養在裡面的是村子的
    private static void AddAnimal(Zone zone, string blueprint, HashSet<(int x, int y)> room, Random rng)
    {
        var (walls, others) = VillageBuilder.FreeSpots(zone, room);
        var free = walls.Concat(others).ToList();
        if (free.Count == 0) return;
        var (x, y) = free[rng.Next(free.Count)];
        VillageBuilder.Place(zone, blueprint, x, y, rng, zone.Tier).GetPart<Physics>()!.Owner = zone.VillageFaction;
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

// 村民工作的地方：站在旁邊做。Does 是在做什麼（查看那個人時看得到），Makes 是做得出什麼
public sealed class Workplace : Part
{
    public string Does { get; set; } = "";
    public string Makes { get; set; } = "";

    // 上次是第幾回合有人來；跟椅子一樣，50 回合內不給別人
    public int LastIdleUsed { get; set; } = -GameState.IdleReuse;

    internal void Make(string blueprint) => Makes = blueprint;
    internal void IdleUsed(int turn) => LastIdleUsed = turn;
}

// 正在工作：只用來看得出他在做什麼，走開就沒了
public sealed class WorkingEffect : Effect, IHandle<EndTurnEvent>
{
    public WorkingEffect() => Duration = Indefinite;

    public string Does { get; set; } = "";
    public int AtX { get; set; }
    public int AtY { get; set; }

    public override string Name => Does;
    public override bool CountsDown => false;

    public bool HandleEvent(EndTurnEvent e)
    {
        if ((Parent.X, Parent.Y) != (AtX, AtY) || Parent.HasEffect<AsleepEffect>()) Parent.RemoveEffect(this);
        return true;
    }
}
