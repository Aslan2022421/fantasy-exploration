namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    // Qud 的 Survival_Camp：身邊的空地，避開水池與敵人，不消耗材料和時間。
    public bool CanCampAt(int x, int y) => Zone.Inside(x, y) && Visible[x, y]
        && Math.Max(Math.Abs(Player.X - x), Math.Abs(Player.Y - y)) == 1
        && Zone.CanEnter(Player, x, y)
        && !Zone.ObjectsAt(x, y).Any(o => o.IsWater || o.GetPart<LiquidVolume>() is { IsPool: true }
            || o.GetPart<Render>() is { RenderLayer: > 0 })
        && !ThreatNear;

    public bool MakeCamp(int x, int y)
    {
        if (!CanCampAt(x, y) || TooWetForFire(Zone, x, y)) return false;
        Zone.Add(GameObjectFactory.Create("Campfire"), x, y);
        UpdateFov();
        return true;
    }

    // 露天正在下雨下雪，生不了火；寫原因
    internal bool TooWetForFire(Zone zone, int x, int y)
    {
        var sky = SkyAt(zone, x, y);
        if (sky == Sky.Clear) return false;
        Log.Add(sky == Sky.Rain ? "雨停之前生不了火。" : "雪停之前生不了火。");
        return true;
    }

    // 營火被雨雪弄熄，原地變成餘燼
    internal void PutOutCamp(GameObject fire, Sky sky)
    {
        var (zone, x, y) = (fire.Zone!, fire.X, fire.Y);
        var seen = zone == Zone && Visible[x, y];
        zone.Remove(fire);
        zone.Add(GameObjectFactory.Create("CampfireRemains"), x, y);
        // 先寫下雨了，再寫火熄了
        WatchSky();
        if (seen) Log.Add(sky == Sky.Rain ? "營火被雨澆熄了。" : "營火被雪蓋熄了。");
    }
}
