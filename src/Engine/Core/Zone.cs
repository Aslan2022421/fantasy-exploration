namespace FantasyExploration.Engine;

// 一區（照 Qud 的 Zone）：80×25 格，每格一串物件，地面、樹、生物、屍體都在同一串裡。
// 區有編號：世界座標 (WX, WY) 與層 Z（地表 Z＝10，往下 11、12…，照 Qud）
public sealed partial class Zone
{
    public const int Width = 80;
    public const int Height = 25;
    public const int SurfaceZ = 10;

    // 世界地圖那一區的層數（不在 0～49 裡）
    public const int WorldMapZ = -1;
    public bool IsWorldMap => Z == WorldMapZ;

    private readonly List<GameObject>[,] cells = new List<GameObject>[Width, Height];
    private readonly List<GameObject> creatures = new();

    public int WX { get; init; }
    public int WY { get; init; }
    public int Z { get; init; } = SurfaceZ;
    public string Id => ZoneManager.MakeId(WX, WY, Z);

    // 屬於哪個世界（ZoneManager 收進這一區時設定；測試裡單獨建的區沒有）
    public ZoneManager? World { get; internal set; }

    // 難度的階級 1～8，乘 5 是這一區的等級（照 Qud 的 NewTier、ZoneTier）
    public int Tier => IsWorldMap ? 1 : TierOverride ?? ZoneManager.TierAt(Z, SurfaceTier);

    // 這一區的人與東西算哪個村子的：中心、市集、多出來有房子的區都算中心那一區的。只在生成時用，不進存檔
    internal (int x, int y)? Home { get; init; }
    internal string VillageFaction => Home is { } h ? Factions.OfVillage(h.x, h.y) : Factions.OfVillage(WX, WY);

    // 遺跡的每一層都照遺跡的階級，不照深度
    public int? TierOverride { get; internal set; }

    // 地表那種地形的階級，淺層的地下也照它
    public int SurfaceTier { get; init; } = 1;
    public int Level => Tier * 5;

    // 地名；最遠看得到幾格；去過、看過的格子（換區回來還記得）
    public string Name { get; set; } = "";
    public int SightRadius { get; set; } = Lighting.SightRadius;
    public bool[,] Seen { get; } = new bool[Width, Height];

    // 這一區的岩石整片是什麼顏色：產那種礦的顏色（使用者定），哪一塊裡面有要自己敲；null 是照岩石自己的
    public DfColor? RockColor { get; set; }

    // 冒險者不在時，時間跑到哪一段為止（GameState.KeepRunning）；-1 是還沒跑過
    public long ActiveUntil { get; set; } = -1;

    public int Depth => Z - SurfaceZ;
    public string Location => IsWorldMap ? Name : Depth == 0 ? $"{Name}，地表" : Depth < 0 ? $"{Name}，二樓" : $"{Name}，地下第{Depth}層";

    public Zone()
    {
        for (var x = 0; x < Width; x++)
            for (var y = 0; y < Height; y++)
                cells[x, y] = new List<GameObject>();
    }

    public static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public IReadOnlyList<GameObject> ObjectsAt(int x, int y) => Inside(x, y) ? cells[x, y] : Array.Empty<GameObject>();

    public IEnumerable<GameObject> AllObjects()
    {
        for (var x = 0; x < Width; x++)
            for (var y = 0; y < Height; y++)
                foreach (var o in cells[x, y])
                    yield return o;
    }

    // 算過的視野（Fov.Compute）；擋視線的東西變了就全部作廢
    internal Dictionary<(int x, int y, int radius), bool[,]> Sights { get; } = new();
    internal void SightChanged(GameObject o)
    {
        if (o.GetPart<Render>() is { Occluding: true }) Sights.Clear();
    }

    // 坑洞：有幾個，以及那一格的坑洞。大多數的區一個都沒有，先看數量
    private readonly List<GameObject> pits = new();
    public Pit? PitAt(int x, int y) => pits.Count == 0 ? null : pits.Find(o => (o.X, o.Y) == (x, y))?.GetPart<Pit>();
    internal void PitsChanged(GameObject o)
    {
        if (!pits.Contains(o)) pits.Add(o);
    }

    // 東西到了新的一格：生物先收到 EnteredCellEvent；那一格是坑洞就記下來，等這個動作做完再往下掉（GameState.SettleFalls）
    private void Arrived(GameObject obj)
    {
        if (obj.IsCreature && obj.WantsEvent(EnteredCellEvent.TypeID))
        {
            var e = EnteredCellEvent.FromPool();
            e.Rng = World?.Game?.Actions.Rng;
            obj.FireEvent(e);
            e.Return();
        }
        // 還沒收進世界的（生成中、讀檔中）等 ZoneManager.Restore 一起看
        if (obj.IsCreature && World != null) WaterEffect.Sync(obj);
        if (obj.IsCreature) EnterGas(obj);
        if (obj.IsCreature) World?.Game?.SteppedInLiquid(obj);
        if (obj.IsCreature) World?.Game?.SteppedOnWeb(obj);
        if (pits.Count == 0) return;
        if (obj.HasPart<Pit>())
            foreach (var o in cells[obj.X, obj.Y]) World?.WillFall(o);
        else if (PitAt(obj.X, obj.Y) != null) World?.WillFall(obj);
    }

    // 這一區的生物（連死了還沒移走的），順序跟 AllObjects 一樣；每一段時間都要問，所以另外記，不用掃整區
    public List<GameObject> Creatures => creatures
        .OrderBy(o => o.X).ThenBy(o => o.Y).ThenBy(o => cells[o.X, o.Y].IndexOf(o)).ToList();

    public GameObject? CreatureWithId(int id) => creatures.Find(o => o.Id == id && !o.IsDead);

    public void Add(GameObject obj, int x, int y)
    {
        obj.Zone = this;
        obj.Holder = null;
        obj.X = x;
        obj.Y = y;
        cells[x, y].Add(obj);
        if (obj.IsCreature) creatures.Add(obj);
        if (obj.HasPart<Pit>()) PitsChanged(obj);
        TrackGas(obj);
        Arrived(obj);
        SightChanged(obj);
        // 生物第一次放進區裡的那一格就是出生的地方（不閒晃的走回這裡）
        if (obj.GetPart<Brain>() is { HomeX: < 0 } brain) brain.SetHome(x, y);
    }

    // 放在地上：那一格有完全一樣的就併成一疊。回傳現在的那一疊
    public GameObject Drop(GameObject obj, int x, int y)
    {
        if (obj.MergeInto(cells[x, y]) is { } pile) return pile;
        Add(obj, x, y);
        return obj;
    }

    public void Remove(GameObject obj)
    {
        if (obj.Zone != this) return;
        // 躲在裡面的東西被搬走或拿走就自動出來（T8）
        World?.Game?.EnclosureGone(obj);
        // 床沒了，睡在上面的醒來
        World?.Game?.BedGone(obj);
        // 椅子沒了，坐在上面的倒地
        GameState.ChairGone(obj);
        cells[obj.X, obj.Y].Remove(obj);
        creatures.Remove(obj);
        pits.Remove(obj);
        ForgetGas(obj);
        SightChanged(obj);
        obj.Zone = null;
    }

    // 問那格裡的每個物件能不能進去；都同意，而且那格沒有別的生物，才進得去
    public bool CanEnter(GameObject mover, int x, int y) => CanEnter(mover, x, y, null);

    // 換位用：ignore 是正要離開那一格的生物，不算擋路
    public bool CanEnter(GameObject mover, int x, int y, GameObject? ignore)
    {
        if (!Inside(x, y) || (mover.WaterOnly && !cells[x, y].Any(o => o.IsWater))) return false;
        var e = EnteringCellEvent.FromPool();
        e.Mover = mover;
        var ok = true;
        foreach (var o in cells[x, y])
        {
            if (o == mover || o == ignore) continue;
            if ((o.IsCreature && !o.IsDead) || !o.FireEvent(e)) { ok = false; break; }
        }
        e.Return();
        return ok;
    }

    public bool TryMove(GameObject obj, int x, int y)
    {
        if (!CanEnter(obj, x, y)) return false;
        cells[obj.X, obj.Y].Remove(obj);
        obj.X = x;
        obj.Y = y;
        cells[x, y].Add(obj);
        SightChanged(obj);
        Arrived(obj);
        return true;
    }

    // 混亂時畫面畫哪一格的地形（R11）：同一區另一格的座標，由格子與區決定，每次一樣；地圖只拿它畫地形與植物
    public (int x, int y) ScrambledCell(int x, int y)
    {
        var h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(WX * 83492791) ^ (uint)(WY * 297121507) ^ (uint)(Z * 1299721);
        h ^= h >> 15;
        h *= 0x2c1b3c6d;
        h ^= h >> 12;
        h *= 0x297a2d39;
        h ^= h >> 15;
        var sx = (int)(h % Width);
        var sy = (int)(h / Width % Height);
        if (sx == x && sy == y) sx = (sx + 1) % Width;
        return (sx, sy);
    }

    // 那一格有沒有蛛網（G6）：自動走路與自動探索要繞開
    public bool WebAt(int x, int y) => Inside(x, y) && cells[x, y].Any(o => o.HasPart<Web>());

    public GameObject? CreatureAt(int x, int y)
    {
        if (!Inside(x, y)) return null;
        foreach (var o in cells[x, y])
            if (o.IsCreature && !o.IsDead) return o;
        return null;
    }

    public bool BlocksSight(int x, int y)
    {
        if (!Inside(x, y)) return true;
        foreach (var o in cells[x, y])
            if (o.GetPart<Render>() is { Occluding: true }) return true;
        return false;
    }

    // 這格最上層的外觀（畫面只畫這一個）；below 是只看比這個低的圖層
    public Render? TopRender(int x, int y, int below = int.MaxValue)
    {
        Render? best = null;
        foreach (var o in ObjectsAt(x, y))
            if (o.GetPart<Render>() is { } r && r.RenderLayer < below && (best == null || r.RenderLayer >= best.RenderLayer)) best = r;
        return best;
    }
}
