namespace FantasyExploration.Engine;

// 世界地圖（照 Qud 的 TerrainTravel、ExploreTerrainSystem、Effects.Lost）：冒險者真的站在上面，一格一格走；
// 每走一格照地形過時間，可能迷路，也可能發現還不知道的村莊、據點、遺跡與市集
public sealed partial class GameState
{
    // 走進有村莊、據點、遺跡、市集的格子，每處有多少機率發現
    public const int DiscoverPercent = 10;

    // 沒迷路技能時每離開一格迷路的機率寫在地形上（TerrainTravel.LostPercent）；測試可以關掉
    public bool CanGetLost { get; set; } = true;

    // 剛在路上發現、還沒問要不要去的地方（世界座標）；畫面問完就清掉
    public (int wx, int wy)? Discovery { get; private set; }

    // 從哪裡上到世界地圖；在世界地圖上動過就清掉。存檔要存
    public string MapReturn { get; internal set; } = "";

    public bool OnWorldMap => Zone.IsWorldMap;

    private LostEffect? Lost => Player.GetEffect<LostEffect>();

    public bool VisitedZone(int wx, int wy) => World.Zones.ContainsKey(ZoneManager.MakeId(wx, wy, Zone.SurfaceZ));

    public bool KnowsVillage(int wx, int wy) => World.IsVillage(wx, wy) && (VisitedZone(wx, wy) || KnownVillages.Contains($"{wx}.{wy}"));

    // 從地表上到世界地圖：附近不能有敵人、不能太重、不能迷路
    public bool EnterWorldMap()
    {
        if (PlayerDead || Zone.Z != Zone.SurfaceZ || BlockedByEnclosure()) return false;
        if (Player.HasEffect<FamishedEffect>()) { Log.Add("你餓得走不了遠路。"); return false; }
        if (Lost != null) { Log.Add("你迷路了，不知道該往哪裡走！"); return false; }
        if (ThreatNear) { Log.Add("附近有敵人！"); return false; }
        if (Player.IsOverburdened) { Log.Add("你帶的東西太重，走不動！"); return false; }
        if (!PlayerCanLeave()) return false;
        MapReturn = $"{Zone.Id}|{Player.X}|{Player.Y}";
        var (x, y) = (Zone.WX / ZoneManager.ZonesPerCell, Zone.WY / ZoneManager.ZonesPerCell);
        RefreshWorldMap();
        MoveTo(World.WorldMap, x, y);
        straightSteps = 0;
        UpdateFov();
        DropUnseenTarget();
        return true;
    }

    // 從世界地圖下來：沒動過就回原來那一格，動過就到這一格正中央的那一區（照 Qud 的 GameObject.PullDown）
    public bool LeaveWorldMap()
    {
        if (PlayerDead || !OnWorldMap) return false;
        if (MapReturn != "")
        {
            var back = MapReturn.Split('|');
            var zone = World.Zones[back[0]];
            var (x, y) = (int.Parse(back[1]), int.Parse(back[2]));
            if (zone.CanEnter(Player, x, y))
            {
                MoveTo(zone, x, y);
                UpdateFov();
                return true;
            }
        }
        // 市集落在南邊中間那一區
        if (World.Market is { } market && market.Cell == (Player.X, Player.Y)) GoTo(market.Landing.x, market.Landing.y);
        else GoTo(Player.X * ZoneManager.ZonesPerCell + 1, Player.Y * ZoneManager.ZonesPerCell + 1);
        return true;
    }

    // 走到路上發現的地方；不去就只是清掉，下次經過還可能再發現
    public void AnswerDiscovery(bool go)
    {
        var found = Discovery;
        Discovery = null;
        if (go && found is { } d) GoTo(d.wx, d.wy);
    }

    // 在世界地圖上走一格
    private void WorldStep(int dx, int dy)
    {
        int tx = Player.X + dx, ty = Player.Y + dy;
        if (!Zone.Inside(tx, ty)) { Log.Add("不能往那裡走。"); return; }
        if (TooHeavyToMove()) return;
        Discovery = null;
        var terrain = Zone.ObjectsAt(Player.X, Player.Y).Select(o => o.GetPart<TerrainTravel>()).First(t => t != null)!;
        if (CanGetLost && rng.Next(100) < terrain.LostPercent && GetLost()) return;

        // 一格＝300 ÷（迅捷 ÷ 100）× 地形的 Segments ÷ 1000 回合（TerrainTravel.GetTravelSegments）。
        // PassAlone 的 cost 傳 10×迅捷，一個動作剛好過一回合
        var quickness = Player.Stat(Stats.Speed, 100);
        var turns = Math.Max(1, (int)Math.Round(300.0 * 100 / quickness * terrain.Segments / 1000));
        var left = Companions.Select(o => o.Zone!).Distinct().ToList();
        var behind = World.Zones.Values.Where(z => !z.IsWorldMap && IsRunning(z) && !left.Contains(z)).ToList();
        Actions.PassAlone(Player, turns, ActionManager.SegmentsPerTurn * quickness,
            left.Count == 0 ? null : () => Actions.RunSegment(() => left, Player, CreatureAct));
        PassBehind(behind, turns);
        if (PlayerDead) { RecordDeath(); return; }
        CheckLowHpWarning();
        MapReturn = "";
        Zone.TryMove(Player, tx, ty);
        if (Player.GetPart<Stomach>() is { } stomach) stomach.Travelled = true;
        UpdateFov();
        foreach (var v in PlacesIn(tx, ty))
            if (!(v == World.Market?.Landing && KnowsMarket) && !KnowsVillage(v.x, v.y) && !KnowsLair(v.x, v.y) && !KnowsRuin(v.x, v.y) && rng.Next(100) < DiscoverPercent) Discovery = v;
    }

    // 剛離開、還沒停住的區：趕路的這幾回合一次過完，只有氣體與繁殖會動，生物不行動
    // （照 Qud 的 TerrainTravel 呼叫 ActionManager.ProcessTurnTick）
    private void PassBehind(IEnumerable<Zone> zones, int turns)
    {
        foreach (var o in zones.SelectMany(z => z.AllObjects()).ToList())
        {
            o.GetPart<Gas>()?.Tick(rng, turns);
            o.GetPart<Breeder>()?.Tick(rng, turns);
        }
    }

    private IEnumerable<(int x, int y)> PlacesIn(int mx, int my) =>
        World.Villages.Concat(World.Lairs.All.Select(l => (x: l.WX, y: l.WY))).Concat(World.Ruins.All.Select(r => (x: r.WX, y: r.WY)))
            .Concat(World.Market is { } market ? new[] { market.Landing } : Array.Empty<(int x, int y)>()).Where(v => v.x / ZoneManager.ZonesPerCell == mx && v.y / ZoneManager.ZonesPerCell == my);

    // 迷路：掉到這一格 9 區裡隨機的一區。那一區已經去過就認得路，不算迷路
    private bool GetLost()
    {
        int wx = Player.X * ZoneManager.ZonesPerCell + rng.Next(ZoneManager.ZonesPerCell);
        int wy = Player.Y * ZoneManager.ZonesPerCell + rng.Next(ZoneManager.ZonesPerCell);
        if (VisitedZone(wx, wy)) return false;
        GoTo(wx, wy);
        Player.ApplyEffect(new LostEffect { Duration = Effect.Indefinite, Visited = Zone.Id });
        Log.Add("你迷路了！四處走走，才能弄清楚自己在哪裡。");
        return true;
    }

    // 迷路時走進一區：迷路之前來過就認得路；第一次來的地表有 20% 弄清楚方向（地下不會）
    private void TryRegainBearings(Zone next, bool visitedBefore)
    {
        if (Lost is not { } lost || next.IsWorldMap) return;
        var seenWhileLost = lost.Visited.Split('|').Contains(next.Id);
        if (visitedBefore && !seenWhileLost)
        {
            Player.RemoveEffect(lost);
            Log.Add("你認得這裡，不再迷路了！");
            return;
        }
        if (seenWhileLost || next.Z > Zone.SurfaceZ) return;
        lost.Visited += "|" + next.Id;
        if (rng.Next(100) >= LostEffect.RegainPercent) return;
        Player.RemoveEffect(lost);
        Log.Add("你弄清楚自己在哪裡了。");
    }

    // 迷路時跟人問路：馬上就知道自己在哪
    public bool IsLost => Lost != null;
    public void AskWhereIAm()
    {
        if (Lost is { } lost) Player.RemoveEffect(lost);
        Log.Add("你弄清楚自己在哪裡了。");
    }

    // 到地表的某一區，落在離中央最近的安全格子：離這一區的敵人超過 MaxSpotRadius（牠們找不到），
    // 離隔壁區的敵人超過 ThreatSteps（牠們只有鎖定了才會跨區）；整區都沒有就挑最寬裕的。不花時間
    public void GoTo(int wx, int wy)
    {
        var next = World.GetZone(wx, wy, Zone.SurfaceZ);
        var foes = World.Zones.Values
            .Where(z => z.Z == next.Z && Math.Abs(z.WX - next.WX) <= 1 && Math.Abs(z.WY - next.WY) <= 1)
            .SelectMany(z => z.Creatures
                .Where(IsFoe)
                .Select(o => (X: (z.WX - next.WX) * Zone.Width + o.X, Y: (z.WY - next.WY) * Zone.Height + o.Y,
                    Keep: z == next ? MaxSpotRadius : ThreatSteps))).ToList();
        int Spare((int x, int y) p) =>
            foes.Count == 0 ? int.MaxValue : foes.Min(f => Math.Max(Math.Abs(f.X - p.x), Math.Abs(f.Y - p.y)) - f.Keep);
        // 不落在深水裡（Qud 的 Zone 挑落點時也避開 HasSwimmingDepthLiquid），也不落在別人屋裡
        var (cx, cy) = World.Market?.Landing == (wx, wy) ? Market.LandingSpot : (Zone.Width / 2, Zone.Height / 2);
        var open = Around(cx, cy).Where(p => next.CanEnter(Player, p.x, p.y) && !next.IsDeep(p.x, p.y) && !next.ObjectsAt(p.x, p.y).Any(o => o.Blueprint == "WoodFloor")).ToList();
        var safe = open.FindIndex(p => Spare(p) > 0);
        var spot = safe >= 0 ? open[safe] : open.MaxBy(Spare);
        MoveTo(next, spot.x, spot.y);
        straightSteps = 0;
        UpdateFov();
        DropUnseenTarget();
    }

    // 照現在知道的事更新世界地圖每一格：任務要去的 !（找地點的不標，要自己找）、去過的市集亮青 ■、去過的村莊亮黃 =、聽說的村莊暗黃 =、知道的遺跡亮洋紅 ☼（去過的白）、知道的據點紅色 •（去過的亮紅）、日誌裡自己記的白色 X；日誌裡取消標記的不畫；有路的畫路、其他畫地形，走過的亮一階
    public void RefreshWorldMap()
    {
        var map = World.WorldMap;
        MarkMarket(map);
        static (int, int) Cell(int wx, int wy) => (wx / ZoneManager.ZonesPerCell, wy / ZoneManager.ZonesPerCell);
        var visited = World.Zones.Values.Where(z => !z.IsWorldMap).Select(z => (z, Been: z.Seen.Cast<bool>().Any(s => s)))
            .Where(z => z.Been).Select(z => Cell(z.z.WX, z.z.WY)).ToHashSet();
        var quests = Quests.Where(q => !q.TurnedIn && (q.Ready || q.Kind == QuestKind.Fetch))
            .Select(q => (q.Ready ? q.GiverZone : q.Target).Split('.')).Select(p => Cell(int.Parse(p[0]), int.Parse(p[1]))).ToHashSet();
        var villages = World.Villages.Where(v => KnowsVillage(v.x, v.y) && IsMarked("Village", v.x, v.y)).ToDictionary(v => Cell(v.x, v.y), v => VisitedZone(v.x, v.y));
        // 同一格有好幾處時寫去過的那一處
        var lairs = World.Lairs.All.Where(l => KnowsLair(l.WX, l.WY) && IsMarked("Lair", l.WX, l.WY)).OrderBy(l => VisitedZone(l.WX, l.WY)).GroupBy(l => Cell(l.WX, l.WY)).ToDictionary(g => g.Key, g => g.Last());
        var ruins = World.Ruins.All.Where(r => KnowsRuin(r.WX, r.WY) && IsMarked("Ruin", r.WX, r.WY)).ToDictionary(r => Cell(r.WX, r.WY));
        var own = NotesOn(JournalPage.Places).Where(n => IsMarked("Own", n.WX, n.WY)).GroupBy(n => Cell(n.WX, n.WY)).ToDictionary(g => g.Key, g => g.Last().Text);
        foreach (var o in map.AllObjects().Where(o => o.HasPart<TerrainTravel>()))
        {
            var at = (o.X, o.Y);
            var r = o.GetPart<Render>()!;
            var village = villages.TryGetValue(at, out var been);
            var land = GameObjectFactory.Get(o.Blueprint).Parts.First(p => p.Name == "Render").Attrs;
            var road = World.Roads.OnMap(o.X, o.Y);
            var plain = road != Roads.Sides.None ? DfColor.Brown : Enum.Parse<DfColor>(land["Color"]);
            var lair = lairs.GetValueOrDefault(at);
            var ruin = ruins.GetValueOrDefault(at);
            r.DisplayName = village ? "村莊" : o.Blueprint == Market.MapBlueprint ? Market.Name : ruin != null ? ruin.Name : lair != null ? LairName(lair) : own.TryGetValue(at, out var note) ? note : land["DisplayName"] + (road != Roads.Sides.None ? "，有路" : "");
            (r.RenderString, r.Color) = quests.Contains(at) ? ("!", DfColor.LightCyan)
                : village ? ("=", been ? DfColor.Yellow : DfColor.Brown)
                : ruin != null ? ("☼", VisitedZone(ruin.WX, ruin.WY) ? DfColor.White : DfColor.LightMagenta)
                : lair != null ? ("•", VisitedZone(lair.WX, lair.WY) ? DfColor.LightRed : DfColor.Red)
                : o.Blueprint == Market.MapBlueprint ? (land["RenderString"], Enum.Parse<DfColor>(land["Color"]))
                : own.ContainsKey(at) ? ("X", DfColor.White)
                : (road != Roads.Sides.None ? Roads.Glyph(road) : land["RenderString"], visited.Contains(at) ? plain + 8 : plain);
        }
    }
}
