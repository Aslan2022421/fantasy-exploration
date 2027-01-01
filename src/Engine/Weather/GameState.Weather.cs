namespace FantasyExploration.Engine;

// 現在這一局的天氣：別枝問某一區、某一格在下什麼；開始下、停了寫一句。
// 世界地圖同一格的 9 區天氣一樣；地底沒有天氣，屋子裡（鋪木地板的格子）淋不到
public sealed partial class GameState
{
    private Weather? weather;
    public Weather Weather => weather ??= new Weather(World);

    // 有沒有天氣（測試用）
    public bool UseWeather { get; set; } = Weather.OnByDefault;

    // 這一區的天空；世界地圖與地底是 Clear
    public Sky SkyOver(Zone zone) => zone.Z == Zone.SurfaceZ && TestSky is { } set ? set : UseWeather && zone.Z == Zone.SurfaceZ
        ? Weather.At(zone.WX / ZoneManager.ZonesPerCell, zone.WY / ZoneManager.ZonesPerCell, Now.Ticks) : Sky.Clear;

    // 淋在這一格的是什麼
    public Sky SkyAt(Zone zone, int x, int y) => SkyOver(zone) is var sky && sky != Sky.Clear && VillageBuilder.Indoors(zone, x, y) ? Sky.Clear : sky;

    // 站在這一格看出去，被雪擋得只剩幾格（圓的範圍）；沒下雪是 null
    internal int? SnowSightFrom(Zone zone, int x, int y) => SkyAt(zone, x, y) == Sky.Snow ? Weather.SnowSight : null;

    // 上一次看天空時在世界地圖的哪一格、是什麼天氣；不在地表是 null
    private (int x, int y, Sky sky)? lastSky;

    // 每回合與換區時看一次天空，變了就寫一句；走進正在下的地方也寫
    internal void WatchSky()
    {
        var before = lastSky;
        if (Zone.Z != Zone.SurfaceZ) { lastSky = null; return; }
        var now = (x: Zone.WX / ZoneManager.ZonesPerCell, y: Zone.WY / ZoneManager.ZonesPerCell, sky: SkyOver(Zone));
        lastSky = now;
        var was = before?.sky ?? Sky.Clear;
        if (now.sky == was) return;
        var stayed = before is { } b && (b.x, b.y) == (now.x, now.y);
        if (now.sky != Sky.Clear)
            Log.Add(now.sky == Sky.Rain ? stayed ? "下起雨了。" : "這裡正在下雨。" : stayed ? "下起大雪了。" : "這裡正在下大雪。");
        else if (stayed) Log.Add(was == Sky.Rain ? "雨停了。" : "雪停了。");
    }
}
