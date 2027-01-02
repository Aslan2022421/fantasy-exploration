namespace FantasyExploration.Engine;

// 地表的一區：地面、植物、岩石、水照地形的標籤（data/blueprints/WorldTerrain*.xml），形狀在 SurfaceShapes 與 RiverShape，走不走得通在 SurfacePaths
public static partial class ZoneBuilder
{
    // 湖裡的魚用自己的亂數，不動那一區原本放的東西
    internal const int FishSalt = 134;

    // 只鋪地面的一區，收進世界裡（GameState 的 openField）
    internal static Zone OpenField(ZoneManager zm, int wx, int wy)
    {
        var land = zm.TerrainAt(wx, wy);
        var zone = new Zone { WX = wx, WY = wy, Z = Zone.SurfaceZ, Home = zm.HomeOf(wx, wy), Name = zm.PlaceName(wx, wy), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        LayGround(zone, land, new string?[Zone.Width, Zone.Height], new bool[Zone.Width, Zone.Height], null, null, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, 0)));
        zm.Restore(zone);
        return zone;
    }

    public static Zone Surface(ZoneManager zm, int wx, int wy, Random rng)
    {
        if (zm.MarketHome(wx, wy) is { } owner) return MarketBuilder.Build(zm, owner, wx, wy);
        // 有房子的區：聚落中心，以及大聚落多出來的
        var home = zm.HomeOf(wx, wy);
        var village = home != null;
        var land = zm.TerrainAt(wx, wy);
        var zone = new Zone { WX = wx, WY = wy, Z = Zone.SurfaceZ, Home = home, Name = zm.PlaceName(wx, wy), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        // 往下的樓梯在哪一格由區的編號決定
        var (sx, sy) = zm.StairsDownPosition(wx, wy, zone.Z);
        var stairs = zm.HasStairsDown(wx, wy, zone.Z);
        // solid 是擋路的東西；wet 是有水的格子，水深的地方 solid 是深水。村莊那一區沒有岩石、水，也沒有樹（Qud 的 Village.BuildZone 把植物收走，只有荒廢的村放回來）
        var solid = new string?[Zone.Width, Zone.Height];
        var wet = new bool[Zone.Width, Zone.Height];
        if (!village) SurfaceShapes.Fill(zm, wx, wy, land, solid, wet, rng);
        if (!village) PlantTrees(land, solid, wet, rng);
        if (!village && Terrains.Number(land, "Rooms") > 0) SurfaceShapes.Rooms(land, solid, rng);
        var lair = zm.Lairs.At(wx, wy);
        if (lair != null) LairBuilder.DryGround(solid, wet, (sx, sy));
        var ruin = zm.Ruins.At(wx, wy);
        var floors = ruin != null ? RuinBuilder.OnSurface(ruin, land, solid, wet, (sx, sy), rng) : null;
        var road = village ? null : RoadShape.Carve(zm, wx, wy, land, solid, wet, stairs ? (sx, sy) : null);
        SurfacePaths.OpenUp(solid, stairs ? (sx, sy) : null, road);
        LayGround(zone, land, solid, wet, road, floors, rng);
        if (stairs) zone.Add(GameObjectFactory.Create(lair != null ? LairBuilder.Mouth : "StairsDown", rng), sx, sy);

        if (village)
        {
            // 這個聚落開局前抽到的（WorldCards）
            var card = zm.Cards.Village(home!.Value.x, home.Value.y)!;
            // 首領、商人與開店的人一個聚落只有一批，都在中心；多出來的區只有住家、村民與山羊。國王例外，住在城堡那一區（Leaders）
            var center = home == (wx, wy);
            var leads = Leaders.ZoneOf(zm, zm.SettlementAt(wx, wy)!) == (wx, wy);
            var elder = center && leads;
            // 商人的位置用另一個 salt 的亂數，不動村子的
            var merchantRng = center && VillageTrades.HasMerchant(zm, wx, wy) ? new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.MerchantSalt + 1)) : null;
            var plan = VillagePlan.Of(zm, wx, wy);
            var folkRng = new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.FolkSalt));
            var folk = VillageBuilder.CountFolk(!center || (wx, wy) == zm.Villages[0], VillageTrades.HasSmith(zm, wx, wy), VillageTrades.HasApothecary(zm, wx, wy), folkRng);
            VillageBuilder.Build(zone, plan, folk, rng, folkRng, merchantRng, elder);
            if ((wx, wy) == zm.Villages[0]) VillageBuilder.SellPickaxe(zone);
            VillageBuilder.AddLamps(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.LampSalt)));
            VillageBuilder.AddChairs(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.ChairSalt)));
            VillageHouses.AddUses(zone, plan, elder, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageHouses.UseSalt)));
            WorkHouses.Furnish(zm, zone, plan, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, WorkHouses.Salt)));
            if (card.Place.Id == "books") VillageBuilder.AddBooks(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.BookSalt)));
            if (card.Place.Id == "burnt") VillageBuilder.AddRubble(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.BurntSalt)));
            if (leads && !center) Leaders.Enthrone(zm, zone, plan);
            Leaders.Entitle(zm, zone);
            VillageBuilder.AssignRaces(zone, zm.NationAt(wx, wy), new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Races.FolkSalt)),
                card.Place.Id == "between" ? card.Nation.Neighbor : null, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.SideSalt)));
            Person.NamePeople(zone, zm, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Names.PeopleSalt)),
                Person.LeanOf(card.Nation.Life.Id), new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Person.TemperSalt)));
            VillageTrades.Fill(zm, zone, land, trades: center);
            RoadShape.IntoVillage(zm, zone, plan.Square.Center);
            VillageBuilder.AssignBeds(zone, plan, elder, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.BedSalt)));
            VillageBuilder.AddKitchen(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.KitchenSalt)));
            if (center) WorkHouses.OpenKitchen(zm, zone);
            return zone;
        }
        // R22：聚落範圍裡沒有建築的區是郊外；R33：郊外不放會攻擊人的生物與隊伍（Qud 的 VillageOutskirts.BuildZone 也先清掉原本的生物）
        var outskirts = zm.SettlementAt(wx, wy) != null;
        var packs = PopulateSurface(zone, zm.WildAt(wx, wy), rng, peaceful: outskirts);
        if (lair != null) LairBuilder.AddOutside(zone, lair, (sx, sy), rng);
        if (ruin != null) RuinBuilder.AddOutside(zm, zone, ruin, (sx, sy), rng);
        foreach (var o in Enumerable.Range(0, Dice.Roll(Terrains.Tag(land, "SpecialCount", "0"), rng)).Select(_ => GameObjectFactory.Create(Terrains.Tag(land, "Special"), rng))) DropSomewhere(zone, o, rng);
        ScatterItems(zone, rng);
        OreBuilder.Place(zm, zone);
        PlantBuilder.Place(zone, land, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, PlantBuilder.Salt)));
        if (ruin == null && !outskirts) HeroParties.Place(zm, zone, packs);
        AddFish(zone, land, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, FishSalt)));
        // 再照地形放田、村民與零星的房子
        if (outskirts) VillageOutskirts.Add(zone, land, zm, rng);
        return zone;
    }

    // 湖與大湖水裡的魚（地形標籤 Fish）：看地形本身，不看住著哪種地形的生物，近的湖才會有，海不會有
    private static void AddFish(Zone zone, string land, Random rng)
    {
        if (Terrains.Tag(land, "Fish") is not { Length: > 0 } table) return;
        foreach (var (blueprint, count) in Populations.Roll(table, rng))
            for (var i = 0; i < count; i++) Place(zone, blueprint, rng, null, null);
    }

    // 每一格鋪上路、橋、地面、水或蓋在上面的植物，再放擋路的東西；深水自己就是地面。floors 是指定要鋪什麼的那幾格（遺跡）
    private static void LayGround(Zone zone, string land, string?[,] solid, bool[,] wet, bool[,]? road, string?[,]? floors, Random rng)
    {
        var dry = (Floor: Terrains.Tag(land, "Floor"), Marks: Terrains.Tag(land, "Marks"), Cover: Terrains.Tag(land, "Cover"), Percent: Terrains.Number(land, "CoverPercent"));
        var water = (Floor: SurfaceShapes.Shallow, Marks: SurfaceShapes.Shallow, Cover: Terrains.Tag(land, "WaterCover"), Percent: Terrains.Number(land, "WaterCoverPercent"));
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (solid[x, y] == SurfaceShapes.Deep)
                {
                    zone.Add(GameObjectFactory.Create(SurfaceShapes.Deep, rng), x, y);
                    continue;
                }
                if (road?[x, y] == true)
                {
                    zone.Add(GameObjectFactory.Create(wet[x, y] ? RoadShape.Bridge : RoadShape.Road, rng), x, y);
                    continue;
                }
                // 留很多空白，地圖才不會滿是符號，生物和樹看得出來
                var kind = wet[x, y] ? water : dry;
                zone.Add(GameObjectFactory.Create(floors?[x, y] ?? (rng.Next(100) < kind.Percent ? kind.Cover : rng.Next(8) < 5 ? kind.Floor : kind.Marks), rng), x, y);
                if (solid[x, y] is not { } thing) continue;
                var block = GameObjectFactory.Create(thing, rng);
                if (SurfaceShapes.WallGlyph(land, solid, x, y) is { } glyph) block.GetPart<Render>()!.RenderString = glyph;
                zone.Add(block, x, y);
            }
    }

    // 樹林：撒幾個中心，周圍機率遞減長樹；再加零星的。不長在水裡
    private static void PlantTrees(string land, string?[,] solid, bool[,] wet, Random rng)
    {
        var trees = Terrains.Tag(land, "Trees").Split(',');
        void Plant(int x, int y, string tree)
        {
            if (Zone.Inside(x, y) && solid[x, y] == null && !wet[x, y]) solid[x, y] = tree;
        }
        for (var c = Terrains.Number(land, "Groves"); c > 0; c--)
        {
            int cx = rng.Next(Zone.Width), cy = rng.Next(Zone.Height), r = rng.Next(3, 8);
            var tree = trees[rng.Next(trees.Length)];
            for (var x = cx - r; x <= cx + r; x++)
                for (var y = cy - r; y <= cy + r; y++)
                {
                    var d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) * 2.0);
                    if (d <= r && rng.NextDouble() <= 0.65 * (1 - d / (r + 1))) Plant(x, y, tree);
                }
        }
        for (var i = Terrains.Number(land, "Loose"); i > 0; i--) Plant(rng.Next(Zone.Width), rng.Next(Zone.Height), trees[rng.Next(trees.Length)]);
    }

    // 地表一區當成幾塊，每一塊照地形的 PartyPercent 有沒有一隊哥布林（Qud 的地表樣板一塊最多 200 格；算 10 塊是推算的）
    private const int SurfaceBlocks = 10;

    // 回傳放在一起的那幾群；peaceful 是只放不會攻擊人的
    private static List<List<GameObject>> PopulateSurface(Zone zone, string land, Random rng, bool peaceful)
    {
        var packs = new List<List<GameObject>>();
        // R25：散著放的同一種兩隻以上也照樣有機會帶幼崽；等哥布林隊伍抽完再抽，免得動到原本的亂數順序
        var loose = new List<List<GameObject>>();
        foreach (var (blueprint, count) in Populations.Roll(Terrains.Tag(land, "Creatures"), rng))
        {
            if (peaceful && GameState.StartsHostile(blueprint)) continue;
            // 標籤 Pack 的一群放在一起，其他的散著放
            if (GameObjectFactory.Get(blueprint).Tags.ContainsKey("Pack")) packs.Add(AddPack(zone, blueprint, count, rng));
            else
            {
                var group = new List<GameObject>();
                for (var i = 0; i < count; i++)
                    if (Place(zone, blueprint, rng, null, null) is { } c) group.Add(c);
                loose.Add(group);
            }
        }
        for (var i = 0; i < SurfaceBlocks && !peaceful; i++)
            if (rng.Next(100) < Terrains.Number(land, "PartyPercent")) packs.Add(AddPack(zone, "Goblin", Populations.Roll("Goblin Party", rng).Sum(p => p.Count), rng));
        foreach (var group in loose) MakeYoung(group, rng);
        return packs;
    }
}
