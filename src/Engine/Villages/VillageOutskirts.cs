namespace FantasyExploration.Engine;

// 聚落郊外（R22）：聚落範圍裡沒有建築的區。底還是原本地形的生成，再照地形放：田、村民、零星的房子。
// 山岩、河、湖原本的地形生成就有；地底入口就是村子的洞口（VillageCave，有往下的樓梯）。
// 靠種麥維生的聚落種麥子，其他的用這個地形已經有的作物（Plant 標籤）；田屬於村子（Owner 是村子那一派；手採照現有規則不算偷，走過去的自動採會跳過有主人的）；
// 每區田 1～2 塊、一塊大約 10×6 格（R34，放不下就縮小）分散在不同三分之一、村民 0～4 個（沒有商人與村長；有田就有採那種田的農夫或藥師，採礦村有主礦礦岩的那一區就有村民）、大約六區一間房子。
public static class VillageOutskirts
{
    private const int TendingSalt = 123;

    public const int MostFields = 2, MostVillagers = 4, HousesPerZone = 6;

    // 種在田裡的採完幾天再長（使用者定；野生的 30 天寫在藍圖），跟 DF 的 GROWDUR 300 一樣
    public const int FieldRegrowDays = 25;

    // 一塊田多大；放不下就照這個比例一欄一欄縮，縮到剩最窄還放不下才不放
    public const int FieldWidth = 10, FieldHeight = 6, NarrowestField = 3;

    public static void Add(Zone zone, string land, ZoneManager zm, Random rng)
    {
        // 郊外區的 Home 是 null，主人要用聚落中心算（Zone.VillageFaction 會算成這一區自己的座標）
        var home = zm.SettlementAt(zone.WX, zone.WY)!.Home;
        var owner = Factions.OfVillage(home.x, home.y);
        // 熟不熟、補上的人用自己的亂數，田、村民與房子的位置不受影響
        var tending = new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, TendingSalt));
        var crops = AddFields(zone, CropsOf(zm, home, land), owner, zm.Game?.TurnsSurvived ?? 0, rng, tending);
        var jobs = crops.Select(p => p.BlueprintTag(Harvestable.HarvesterTag)).OfType<string>().Distinct().ToList();
        var count = rng.Next(0, MostVillagers + 1);
        for (var i = 0; i < count; i++) AddVillager(zone, i < jobs.Count ? jobs[i] : "Villager", owner, rng);
        if (rng.Next(HousesPerZone) == 0) AddHouse(zone, owner, rng);
        foreach (var job in jobs.Skip(count)) AddVillager(zone, job, owner, tending);
        // 有主礦的那一區至少一個人在挖（GameState.Miners）
        if (VillageTrades.LivelihoodOf(zm, home.x, home.y) == VillageTrades.Mining && !zone.Creatures.Any(o => o.Blueprint == "Villager")
            && zone.AllObjects().Any(o => o.GetPart<OreRock>()?.Ore == OreBuilder.MainOre(land))) AddVillager(zone, "Villager", owner, tending);
        NameVillagers(zone, zm);
        // 他們一直在收，身上本來就有一些
        foreach (var o in zone.Creatures.Where(o => jobs.Contains(o.Blueprint)).ToList())
            foreach (var p in crops.Where(p => p.BlueprintTag(Harvestable.HarvesterTag) == o.Blueprint))
                GameState.Carry(o, p.GetPart<Harvestable>()!.Product, GameState.MostCarried, tending);
    }

    // 只有空地（腳下只有地板、沒有路、沒有樓梯、沒有生物，也不是深水）
    private static bool Bare(Zone zone, int x, int y) =>
        Zone.Inside(x, y) && !zone.IsDeep(x, y) && zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") && !o.HasTag("Road"));

    // 種得了田的格子：空地，或零星長著的野生植株（開田時拔掉）；長在水裡的作物才種在水裡
    private static bool Arable(Zone zone, int x, int y, bool inWater) => zone.ObjectsAt(x, y).All(o =>
        PlantBuilder.IsSoil(o, inWater) || o.HasPart<Harvestable>() && o.Owner == "" && o.GetPart<Physics>()?.Solid != true);

    // 田裡種什麼（藍圖名），看聚落抽到的維生方式
    public static List<string> CropsOf(ZoneManager zm, (int x, int y) home, string land) => VillageTrades.LivelihoodOf(zm, home.x, home.y) == "種麥" ? new() { WheatStore.Plant }
        : Terrains.Tag(land, "Plant").Split(',', StringSplitOptions.RemoveEmptyEntries).Where(GameObjectFactory.Has).ToList();

    // 田：有作物可種才放。1～2 塊，分散在整區的不同三分之一。回傳每塊田的一株
    private static List<GameObject> AddFields(Zone zone, List<string> crops, string owner, long turn, Random rng, Random tending)
    {
        var fields = new List<GameObject>();
        if (crops.Count == 0) return fields;
        var count = 1 + rng.Next(MostFields);
        var columns = Enumerable.Range(0, 3).OrderBy(_ => rng.Next()).ToList();
        for (var patch = 0; patch < count; patch++)
        {
            var crop = crops[rng.Next(crops.Count)];
            var col = columns[patch % 3];
            // R22：無條件進位切三份，田才不會壓到別的三分之一（Min X × 3 ÷ 寬 要還在同一份）
            var x0 = (col * Zone.Width + 2) / 3;
            var x1 = ((col + 1) * Zone.Width + 2) / 3;
            if (FindField(zone, x0, x1, GameObjectFactory.Get(crop).Tags.ContainsKey(PlantBuilder.InWater), rng) is not { } field) continue;
            foreach (var (x, y) in field.Cells)
            {
                foreach (var wild in zone.ObjectsAt(x, y).Where(o => o.HasPart<Harvestable>()).ToList()) zone.Remove(wild);
                var plant = GameObjectFactory.Create(crop, rng, zone.Tier);
                plant.GetPart<Physics>()!.Owner = owner;
                plant.Tags["Field"] = patch.ToString();
                // 一直有人在收，有熟有沒熟
                var growth = plant.GetPart<Harvestable>()!;
                growth.StartTended(FieldRegrowDays, turn, tending);
                zone.Add(plant, x, y);
                if ((x, y) == (field.X1, field.Y1)) fields.Add(plant);
            }
        }
        return fields;
    }

    // x0～x1 這一段裡放得下的最大一塊，不貼上下邊；最窄的也放不下是 null
    private static Rect? FindField(Zone zone, int x0, int x1, bool inWater, Random rng)
    {
        var arable = new bool[Zone.Width, Zone.Height];
        for (var x = x0; x < x1; x++)
            for (var y = 0; y < Zone.Height; y++) arable[x, y] = Arable(zone, x, y, inWater);
        for (var w = FieldWidth; w >= NarrowestField; w--)
        {
            var h = Math.Max(2, w * FieldHeight / FieldWidth);
            var spots = (from x in Enumerable.Range(x0, x1 - w - x0 + 1) from y in Enumerable.Range(1, Zone.Height - h - 1)
                let field = new Rect(x, y, x + w - 1, y + h - 1)
                where field.Cells.All(p => arable[p.x, p.y]) select field).ToList();
            if (spots.Count > 0) return spots[rng.Next(spots.Count)];
        }
        return null;
    }

    // 站在隨便一格空地上，是村子那一派的
    private static void AddVillager(Zone zone, string blueprint, string owner, Random rng)
    {
        var spots = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where Bare(zone, x, y) select (x, y)).ToList();
        if (spots.Count == 0) return;
        var (px, py) = spots[rng.Next(spots.Count)];
        VillageBuilder.Place(zone, blueprint, px, py, rng, zone.Tier).GetPart<Brain>()!.JoinFaction(owner);
    }

    // 種族與名字照村里的做法
    private static void NameVillagers(Zone zone, ZoneManager zm)
    {
        if (!zone.Creatures.Any(o => o.HasPart<Talker>())) return;
        VillageBuilder.AssignRaces(zone, zm.NationAt(zone.WX, zone.WY), new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, Races.FolkSalt)));
        Person.NamePeople(zone, zm, new Random(zm.ZoneSeed(zone.WX, zone.WY, Zone.SurfaceZ, Names.PeopleSalt)),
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
            var house = new Rect(x0, y0, x0 + W - 1, y0 + H - 1);
            if (!house.Shrink(-1).Cells.All(p => Bare(zone, p.x, p.y))) continue;
            var door = (x: x0 + W / 2, y: y0 + H - 1);
            foreach (var (x, y) in house.Cells)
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
                if (!house.OnEdge(x, y)) continue;
                var wall = GameObjectFactory.Create("HouseWall", rng);
                wall.GetPart<Render>()!.RenderString = SurfaceShapes.Joint((dx, dy) => house.OnEdge(x + dx, y + dy));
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
