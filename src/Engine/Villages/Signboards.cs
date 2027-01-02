namespace FantasyExploration.Engine;

// 掛牌上寫的字；Door 是哪一扇門的（「x,y」）
public sealed class Signboard : Part
{
    public string Text { get; set; } = "";
    public string Door { get; set; } = "";

    public string? Title => Text == "" ? null : $"掛牌：{Text}";
    public string Look => Text == "" ? "" : $"上面寫著「{Text}」。";

    internal void Write(string text) => Text = text;

    // 那扇門在哪一格
    internal (int x, int y) At => Door.Split(',') is [var x, var y] ? (int.Parse(x), int.Parse(y)) : (-1, -1);
}

// 每間房子門外掛一塊牌：店寫行業，公家的寫是什麼地方，住家寫誰住在裡面（使用者定；Qud 的掛牌在店與公共的地方）。
// 都等一區生成好了才掛，冒險者每次到那一區就照現在住著誰重寫。牌都不在了（以前的存檔）才整區補掛，打壞一塊不會自己長回來
public static class Signboards
{
    public const string Blueprint = "Signboard";

    // 照房子的用途（House.Use）。市集的攤子用同樣的字，「鋪」換成「攤」。焦屋不掛
    private static readonly Dictionary<string, string> Words = new()
    {
        ["Merchant"] = "雜貨鋪", ["Blacksmith"] = "鐵匠鋪", ["Apothecary"] = "藥草鋪", ["Butcher"] = "肉鋪", ["Tanner"] = "皮匠鋪", ["Carpenter"] = "木匠鋪",
        ["Greengrocer"] = "菜鋪", ["Miller"] = "麵粉鋪", ["MarketFruit"] = "水果鋪", ["MarketFish"] = "魚鋪", ["MarketApothecary"] = "藥草鋪", ["MarketBooks"] = "書鋪",
        ["MarketShoes"] = "鞋鋪", ["MarketHats"] = "帽子鋪", ["MarketGloves"] = "手套鋪", ["MarketCloaks"] = "斗篷鋪", ["MarketArmor"] = "護甲鋪",
        [VillageBuilder.Innkeeper] = "旅店",
        ["Granary"] = "穀倉", ["DryingHouse"] = "曬藥房", ["Sawmill"] = "鋸木場", ["TanHouse"] = "鞣皮場", ["SmelterHouse"] = "熔爐", ["FishHouse"] = "漁屋",
        ["Mill"] = "磨坊", ["Brewery"] = "釀酒工坊",
        ["Pigsty"] = "豬圈", ["Stable"] = "馬廄", ["Library"] = "書庫", ["Watchtower"] = "瞭望塔", ["Graveyard"] = "墓地",
        ["Hall"] = "鎮公所", [WorkHouses.Barracks] = "兵營", [WorkHouses.Castle] = "城堡",
    };

    // 掛牌上的字是哪幾種店（藍圖名）；不是店的是空的
    private static List<string> ShopsNamed(string text) => Words.Where(w => (w.Value == text || w.Value.Replace('鋪', '攤') == text)
        && GameObjectFactory.Has(w.Key) && GameObjectFactory.Template(w.Key)!.IsTrader).Select(w => w.Key).ToList();

    // 店與首領家的掛牌是誰的：現在顧店的人、首領，不在這一層的是 null。IsPlace 是不是店或首領家（國王的是城堡）
    public static (bool IsPlace, GameObject? Keeper) KeeperOf(ZoneManager zm, Zone zone, Signboard sign)
    {
        if (ShopsNamed(sign.Text) is { Count: > 0 } shops)
        {
            var keepers = zone.Creatures.Where(o => !o.IsDead && !o.IsCompanion && (shops.Contains(o.Blueprint) || (shops.Contains(VillageBuilder.Innkeeper) && VillageBuilder.IsInnStaff(o)))).ToList();
            return (true, keepers.OrderBy(o => o.HasEffect<AsleepEffect>()).ThenBy(o => o.Blueprint == VillageBuilder.InnClerk).FirstOrDefault());
        }
        return GameState.ElderOf(zone) is { } elder && zm.HasHouses(zone.WX, zone.WY) && VillagePlan.Of(zm, zone.WX, zone.WY).LeaderHouse is var home && home.OnWall(sign.At.x, sign.At.y)
            ? (true, elder) : (false, null);
    }

    public static string StallText(string stall) => Words.GetValueOrDefault(stall, "").Replace('鋪', '攤');

    // 這間房子叫什麼；沒有人住的住家看裡面擺的是什麼，叫不出名字的是空的
    public static string TextOf(Zone zone, House house)
    {
        if (!house.IsHome) return Words.GetValueOrDefault(house.Use, "");
        var folk = zone.Creatures.Where(o => o is { IsDead: false, IsCompanion: false } && o.HasPart<Talker>() && o.GetPart<Brain>() is { BedX: >= 0, BedUp: false } b && house.Covers(b.BedX, b.BedY))
            .Select(o => Person.Of(o).Name).ToList();
        if (folk.Count > 0) return string.Join("、", folk) + "的家";
        var things = house.Cells.SelectMany(p => zone.ObjectsAt(p.x, p.y)).ToList();
        return things.Any(o => o.HasPart<Bed>()) ? "空屋" : things.Any(o => o.Blueprint == "Basket") ? "儲藏室" : things.Any(o => o.HasPart<Chair>()) ? "休息室" : "空屋";
    }

    public static void Hang(ZoneManager zm, Zone zone)
    {
        if (zone.IsWorldMap || zone.Z != Zone.SurfaceZ || !zm.HasHouses(zone.WX, zone.WY)) return;
        var (plan, home) = (VillagePlan.Of(zm, zone.WX, zone.WY), zm.HomeOf(zone.WX, zone.WY)!.Value);
        var hung = zone.AllObjects().Select(o => o.GetPart<Signboard>()).OfType<Signboard>().ToDictionary(s => s.Door);
        foreach (var house in plan.Houses)
        {
            // 沒有蓋房子的區（測試用的空地）認不到門
            var door = plan.Doors.Where(d => house.OnWall(d.x, d.y) && zone.ObjectsAt(d.x, d.y).Any(o => o.HasPart<Door>())).Cast<(int x, int y)?>().FirstOrDefault();
            if (door is not { } at || TextOf(zone, house) is not { Length: > 0 } text) continue;
            if (hung.TryGetValue($"{at.x},{at.y}", out var old)) old.Write(text);
            else if (hung.Count == 0 && VillageBuilder.OutsideWalls(zone, house.Cells.ToHashSet()) is { Count: > 0 } spots)
                Put(zone, spots.MinBy(p => (p.x - at.x) * (p.x - at.x) + (p.y - at.y) * (p.y - at.y)), at, text, Factions.OfVillage(home.x, home.y));
        }
    }

    internal static void Put(Zone zone, (int x, int y) spot, (int x, int y) door, string text, string owner)
    {
        if (text == "") return;
        var sign = GameObjectFactory.Create(Blueprint);
        (sign.GetPart<Signboard>()!.Text, sign.GetPart<Signboard>()!.Door) = (text, $"{door.x},{door.y}");
        sign.GetPart<Physics>()!.Owner = owner;
        zone.Add(sign, spot.x, spot.y);
    }
}

public sealed partial class GameState
{
    // 看過的掛牌裡，店與首領家的：牌上的字、那扇門、現在顧店的人（重要地點清單）
    public IEnumerable<(string Text, GameObject Door, GameObject? Keeper)> SeenShops() =>
        from o in Zone.AllObjects()
        let sign = o.GetPart<Signboard>()
        where sign != null && Seen[o.X, o.Y]
        let who = Signboards.KeeperOf(World, Zone, sign)
        where who.IsPlace
        select (sign.Text, Zone.Inside(sign.At.x, sign.At.y) ? Zone.ObjectsAt(sign.At.x, sign.At.y).FirstOrDefault(d => d.HasPart<Door>()) ?? o : o, who.Keeper);

    // 冒險者在哪裡，寫在畫面上方與右欄：在屋子裡寫是誰的家、什麼店，在外面寫地名
    public string PlaceHere => HouseHere is { Length: > 0 } house ? house : Zone.Location;

    private string HouseHere => !Zone.IsWorldMap && Zone.Z == Zone.SurfaceZ && World.HasHouses(Zone.WX, Zone.WY) && VillageBuilder.Indoors(Zone, Player.X, Player.Y)
        && VillagePlan.Of(World, Zone.WX, Zone.WY).HouseAt(Player.X, Player.Y) is { } house ? Signboards.TextOf(Zone, house) : "";
}
