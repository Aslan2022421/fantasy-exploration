namespace FantasyExploration.Engine;

// 測試模式的「時間與天氣」，以及回到存取點之後把亂數打散
public sealed partial class GameState
{
    // 跳到下一次的那個鐘點（0～23）；現在剛好就是那個鐘點就不動
    public void TestGoToHour(int hour) => TestPassTime((hour * Calendar.TurnsPerHour - Now.TurnOfDay + Calendar.TurnsPerDay) % Calendar.TurnsPerDay);

    // 時間往前跳，當成這段時間冒險者不在這一區：村民照那個時刻的作息，植物照長，生物不動；冒險者自己不累也不餓
    public void TestPassTime(long turns)
    {
        if (PlayerDead || turns <= 0) return;
        if (OnWorldMap)
        {
            Actions.Segments += turns * ActionManager.SegmentsPerTurn;
            return;
        }
        var (zone, x, y) = (Zone, Player.X, Player.Y);
        zone.ActiveUntil = Actions.Segments;
        zone.Remove(Player);
        Zone = World.WorldMap;
        Actions.Segments += turns * ActionManager.SegmentsPerTurn;
        SettleFolk(zone);
        Zone = zone;
        // 原本那一格可能有人睡了
        var spot = Around(x, y).First(p => zone.CanEnter(Player, p.x, p.y));
        zone.Add(Player, spot.x, spot.y);
        KeepRunning(zone);
        CarryTorches(zone);
        WatchSky();
        UpdateFov();
        DropUnseenTarget();
    }

    // 指定的天氣；null 是照世界原本的
    public Sky? TestSky => Player.Tags.TryGetValue(TestTags.Sky, out var sky) ? Enum.Parse<Sky>(sky) : null;

    public void TestSetSky(Sky? sky)
    {
        if (sky is { } set) Player.Tags[TestTags.Sky] = set.ToString();
        else Player.Tags.Remove(TestTags.Sky);
        WatchSky();
        UpdateFov();
    }

    // 讀檔後的亂數照時間決定，每次回到同一個存取點結果都會一樣；打散了才試得出機率
    public void TestShuffle(int by)
    {
        for (var i = by & 0xFFF; i > 0; i--) rng.Next();
    }
}
