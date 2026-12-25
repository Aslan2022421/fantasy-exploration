namespace FantasyExploration.Engine;

// 村莊的市集：只有做買賣的村子（WorldCards 的 market）有，廣場周圍搭幾頂帆布帳篷，一頂一種攤，另外有來逛的旅人。
// 帳篷的頂數、形狀與裡面擺的照 Qud 的 SixDayTents；攤商與東西都是這個村子的
public static class VillageMarket
{
    // 亂數編號：帳篷、種族、名字
    private const int TentSalt = 97, FolkSalt = 98, NameSalt = 99;

    // 幾頂帳篷；每邊至少幾格
    public const int LeastTents = 3, MostTents = 4;
    private const int LeastSide = 6, MostWidth = 10, MostHeight = 7;

    public const string Canvas = "CanvasWall";

    // 這一村有沒有市集
    public static bool Held(ZoneManager zm, int wx, int wy) => zm.Cards?.Village(wx, wy)?.Place.Id == "market";

    // 村子都蓋好、路也畫好了才搭，所以不會動到房子與其他人
    public static void Build(ZoneManager zm, Zone zone, Rect ground)
    {
        var square = ground.Center;
        Random Rng(int salt) => new(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, salt));
        var rng = Rng(TentSalt);
        // near 是貼著帳篷的一圈，留著走路
        var (used, near) = (new bool[Zone.Width, Zone.Height], new bool[Zone.Width, Zone.Height]);
        var stalls = new HashSet<string>();
        for (var left = rng.Next(LeastTents, MostTents + 1); left > 0; left--)
        {
            if (Spot(zone, used, near, ground, rng.Next(LeastSide, MostWidth + 1), rng.Next(LeastSide, MostHeight + 1)) is not { } plot) break;
            for (var x = plot.X1 - 1; x <= plot.X2 + 1; x++)
                for (var y = plot.Y1 - 1; y <= plot.Y2 + 1; y++) (plot.Contains(x, y) ? used : near)[x, y] = true;
            var tent = new MarketTent(plot, Facing(plot.Center, square), rng);
            var frame = tent.Walls.Append(tent.Door).ToHashSet();
            foreach (var (x, y) in tent.Walls)
            {
                var wall = GameObjectFactory.Create(Canvas, rng);
                wall.GetPart<Render>()!.RenderString = Glyph(frame, x, y);
                wall.GetPart<Physics>()!.Owner = Factions.OfVillage(zone.WX, zone.WY);
                zone.Add(wall, x, y);
            }
            // 同一村不會有兩頂一樣的攤
            string stall;
            do stall = MarketStalls.Pick(rng); while (!stalls.Add(stall));
            MarketStalls.Furnish(zone, tent, stall, rng);
        }
        foreach (var (blueprint, count) in Populations.Roll("Market Visitors", rng))
            for (var i = 0; i < count; i++)
            {
                var free = GameState.Around(square.x, square.y).Where(p => !used[p.x, p.y] && Open(zone, p.x, p.y)).Take(60).ToList();
                if (free.Count == 0) break;
                var (x, y) = free[rng.Next(free.Count)];
                MarketStalls.AddPerson(zone, blueprint, x, y, rng);
            }
        VillageBuilder.AssignRaces(zone, zm.NationAt(zone.WX, zone.WY), Rng(FolkSalt));
        Person.NamePeople(zone, Rng(NameSalt));
    }

    // 屋外什麼都沒有的一格
    private static bool Open(Zone zone, int x, int y) => zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") && o.Blueprint != "WoodFloor");

    // 離廣場中央最近、放得下的地方：帳篷不壓到路，外面留一圈空的；這一圈也不碰廣場，因為水井與營火之後才放上去，會堵住口。放不下就小一點再找，最小還是放不下是 null
    private static Rect? Spot(Zone zone, bool[,] used, bool[,] near, Rect ground, int width, int height)
    {
        var (ring, body) = (new bool[Zone.Width, Zone.Height], new bool[Zone.Width, Zone.Height]);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                ring[x, y] = !used[x, y] && !ground.Contains(x, y) && Open(zone, x, y);
                body[x, y] = ring[x, y] && !near[x, y] && !ZoneBuilder.IsRoad(zone, x, y);
            }
        for (; ; (width, height) = (Math.Max(LeastSide, width - 1), Math.Max(LeastSide, height - 1)))
        {
            var fits = from x in Enumerable.Range(1, Zone.Width - width - 1)
                       from y in Enumerable.Range(1, Zone.Height - height - 1)
                       let p = new Rect(x, y, x + width - 1, y + height - 1)
                       orderby Away(p.Center, ground.Center), x, y
                       select p;
            foreach (var p in fits)
                if (Fits(p, ring, body)) return p;
            if ((width, height) == (LeastSide, LeastSide)) return null;
        }
    }

    private static bool Fits(Rect p, bool[,] ring, bool[,] body)
    {
        for (var x = p.X1 - 1; x <= p.X2 + 1; x++)
            for (var y = p.Y1 - 1; y <= p.Y2 + 1; y++)
                if (!(p.Contains(x, y) ? body : ring)[x, y]) return false;
        return true;
    }

    // 一格的高是寬的 1.5 倍
    private static double Away((int x, int y) a, (int x, int y) b) => Math.Pow(a.x - b.x, 2) + Math.Pow((a.y - b.y) * 1.5, 2);

    // 口朝廣場中央
    private static Roads.Sides Facing((int x, int y) from, (int x, int y) to)
    {
        var (dx, dy) = (to.x - from.x, (to.y - from.y) * 1.5);
        return Math.Abs(dx) > Math.Abs(dy) ? (dx > 0 ? Roads.Sides.East : Roads.Sides.West) : dy > 0 ? Roads.Sides.South : Roads.Sides.North;
    }

    // 帆布牆接到哪幾邊就畫哪一種線；口那一格也算接著，牆頭才不會歪
    private static string Glyph(HashSet<(int x, int y)> walls, int x, int y) =>
        Roads.Glyph(Roads.Ways.Where(w => walls.Contains((x + w.DX, y + w.DY))).Aggregate(Roads.Sides.None, (s, w) => s | w.Side));

    // 從那一格走不到的人、門與箱子（測試與量測用）
    public static List<GameObject> Unreached(Zone zone, (int x, int y) from)
    {
        var reach = ZoneBuilder.Reachable(zone, from.x, from.y);
        return zone.AllObjects().Where(o => (o.HasPart<Door>() || o.HasPart<Talker>() || o.HasPart<Container>()) && !reach[o.X, o.Y]).ToList();
    }
}
