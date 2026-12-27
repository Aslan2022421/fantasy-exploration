namespace FantasyExploration.Engine;

// 聚落郊外（R22）：聚落範圍裡沒有建築的區。底還是原本地形的生成，再照地形放：田、村民、零星的房子。
// 山岩、河、湖原本的地形生成就有；地底入口就是村子的洞口（VillageCave，有往下的樓梯）。
// 田用這個地形已經有的作物（Plant 標籤），屬於村子（Owner 是村子那一派；手採照現有規則不算偷，走過去的自動採會跳過有主人的）；
// 每區田 1～2 塊、一塊大約 10×6 格（R34，放不下就縮小）分散在不同三分之一、村民 0～4 個（只有一般村民，沒有商人與村長）、大約六區一間房子。
// 舊存檔已經生成過的郊外不動，沒去過的郊外才走到這裡生成
public static class VillageOutskirts
{
    public const int MostFields = 2, MostVillagers = 4, HousesPerZone = 6;

    // 一塊田多大；放不下就照這個比例一欄一欄縮，縮到剩最窄還放不下才不放
    public const int FieldWidth = 10, FieldHeight = 6, NarrowestField = 3;

    public static void Add(Zone zone, string land, ZoneManager zm, Random rng)
    {
        // 郊外區的 Home 是 null，主人要用聚落中心算（Zone.VillageFaction 會算成這一區自己的座標）
        var home = zm.SettlementAt(zone.WX, zone.WY)!.Home;
        var owner = Factions.OfVillage(home.x, home.y);
        AddFields(zone, land, owner, rng);
        AddVillagers(zone, zm, owner, rng);
        if (rng.Next(HousesPerZone) == 0) AddHouse(zone, owner, rng);
    }

    // 只有空地（腳下只有地板、沒有路、沒有樓梯、沒有生物）
    private static bool Bare(Zone zone, int x, int y) =>
        Zone.Inside(x, y) && zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") && !o.HasTag("Road"));

    // 種得了田的格子：空地，或零星長著的野生植株（開田時拔掉）；長在水裡的作物才種在水裡
    private static bool Arable(Zone zone, int x, int y, bool inWater) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).All(o =>
        o.HasTag("Floor") ? !o.HasTag("Road") && (inWater || !o.IsWater) && o.GetPart<Physics>()?.Solid != true : o.HasPart<Harvestable>() && o.Owner == "" && o.GetPart<Physics>()?.Solid != true);

    // 田：這個地形有 Plant 才放。1～2 塊，分散在整區的不同三分之一；作物用這個地形已經有的那一種
    private static void AddFields(Zone zone, string land, string owner, Random rng)
    {
        var crops = Terrains.Tag(land, "Plant").Split(',', StringSplitOptions.RemoveEmptyEntries).Where(GameObjectFactory.Has).ToList();
        if (crops.Count == 0) return;
        var count = 1 + rng.Next(MostFields);
        var columns = Enumerable.Range(0, 3).OrderBy(_ => rng.Next()).ToList();
        for (var patch = 0; patch < count; patch++)
        {
            var crop = crops[rng.Next(crops.Count)];
            var col = columns[patch % 3];
            // R22：無條件進位切三份，田才不會壓到別的三分之一（Min X × 3 ÷ 寬 要還在同一份）
            var x0 = (col * Zone.Width + 2) / 3;
            var x1 = ((col + 1) * Zone.Width + 2) / 3;
            var inWater = GameObjectFactory.Get(crop).Tags.ContainsKey(PlantBuilder.InWater);
            for (var w = FieldWidth; w >= NarrowestField; w--)
            {
                var h = Math.Max(2, w * FieldHeight / FieldWidth);
                var spots = Spots(zone, x0, x1, w, h, inWater);
                if (spots.Count == 0) continue;
                var (cx, cy) = spots[rng.Next(spots.Count)];
                for (var x = cx; x < cx + w; x++)
                    for (var y = cy; y < cy + h; y++)
                    {
                        foreach (var wild in zone.ObjectsAt(x, y).Where(o => o.HasPart<Harvestable>()).ToList()) zone.Remove(wild);
                        var plant = GameObjectFactory.Create(crop, rng, zone.Tier);
                        plant.GetPart<Physics>()!.Owner = owner;
                        plant.Tags["Field"] = patch.ToString();
                        plant.GetPart<Harvestable>()!.SetRipe(true);
                        zone.Add(plant, x, y);
                    }
                break;
            }
        }
    }

    // x0～x1 這一段裡放得下 w×h 的左上角；不貼上下邊
    private static List<(int x, int y)> Spots(Zone zone, int x0, int x1, int w, int h, bool inWater)
    {
        // 每一格往左上角累加有幾格種不了，長方形裡有沒有就不用一格一格數
        var bad = new int[Zone.Width + 1, Zone.Height + 1];
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                bad[x + 1, y + 1] = bad[x, y + 1] + bad[x + 1, y] - bad[x, y] + (Arable(zone, x, y, inWater) ? 0 : 1);
        return (from x in Enumerable.Range(x0, Math.Max(0, x1 - w - x0 + 1)) from y in Enumerable.Range(1, Zone.Height - h - 1)
            where bad[x + w, y + h] - bad[x, y + h] - bad[x + w, y] + bad[x, y] == 0 select (x, y)).ToList();
    }

    private static bool AllBare(Zone zone, int x0, int y0, int w, int h)
    {
        for (var x = x0; x < x0 + w; x++)
            for (var y = y0; y < y0 + h; y++)
                if (!Bare(zone, x, y)) return false;
        return true;
    }

    // 村民 0～4 個，站在空地上；種族與名字照村里的做法，只有一般村民
    private static void AddVillagers(Zone zone, ZoneManager zm, string owner, Random rng)
    {
        var count = rng.Next(0, MostVillagers + 1);
        for (var i = 0; i < count; i++)
        {
            var spots = new List<(int x, int y)>();
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    if (Bare(zone, x, y)) spots.Add((x, y));
            if (spots.Count == 0) break;
            var (px, py) = spots[rng.Next(spots.Count)];
            var villager = VillageBuilder.Place(zone, "Villager", px, py, rng, zone.Tier);
            villager.GetPart<Brain>()!.Faction = owner;
        }
        if (count == 0) return;
        VillageBuilder.AssignRaces(zone, zm.NationAt(zone.WX, zone.WY), new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, Races.FolkSalt)));
        Person.NamePeople(zone, new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, Names.PeopleSalt)),
            Person.LeanOf(null), new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, Person.TemperSalt)));
    }

    // 零星的房子：木地板、木牆、一扇門、床與桌子，都是村子那一派的。外圍留一圈空地（門口走得到）
    private static void AddHouse(Zone zone, string owner, Random rng)
    {
        const int W = 5, H = 5;
        for (var tries = 0; tries < 100; tries++)
        {
            var x0 = rng.Next(2, Zone.Width - W - 2);
            var y0 = rng.Next(2, Zone.Height - H - 2);
            if (!AllBare(zone, x0 - 1, y0 - 1, W + 2, H + 2)) continue;
            var door = (x: x0 + W / 2, y: y0 + H - 1);
            // 房子外面的格子不算牆，四個角才接得對
            bool Wall(int x, int y) => x >= x0 && x < x0 + W && y >= y0 && y < y0 + H && (x == x0 || x == x0 + W - 1 || y == y0 || y == y0 + H - 1);
            for (var x = x0; x < x0 + W; x++)
                for (var y = y0; y < y0 + H; y++)
                {
                    foreach (var old in zone.ObjectsAt(x, y).ToList()) zone.Remove(old);
                    var floor = GameObjectFactory.Create("WoodFloor", rng);
                    floor.Tags["House"] = "1";
                    zone.Add(floor, x, y);
                    if ((x, y) == door)
                    {
                        var d = GameObjectFactory.Create("Door", rng);
                        d.GetPart<Physics>()!.Owner = owner;
                        d.Tags["House"] = "1";
                        zone.Add(d, x, y);
                        continue;
                    }
                    if (!Wall(x, y)) continue;
                    var wall = GameObjectFactory.Create("HouseWall", rng);
                    wall.GetPart<Render>()!.RenderString = (Wall(x, y - 1), Wall(x, y + 1), Wall(x - 1, y), Wall(x + 1, y)) switch
                    {
                        (false, true, false, true) => "╔",
                        (false, true, true, false) => "╗",
                        (true, false, false, true) => "╚",
                        (true, false, true, false) => "╝",
                        (true, true, _, _) => "║",
                        _ => "═",
                    };
                    wall.GetPart<Physics>()!.Owner = owner;
                    wall.Tags["House"] = "1";
                    zone.Add(wall, x, y);
                }
            foreach (var (thing, tx, ty) in new[] { ("Bed", x0 + 1, y0 + 1), ("Table", x0 + 3, y0 + 1) })
            {
                var o = GameObjectFactory.Create(thing, rng, zone.Tier);
                o.GetPart<Physics>()!.Owner = owner;
                o.Tags["House"] = "1";
                zone.Add(o, tx, ty);
            }
            return;
        }
    }
}
