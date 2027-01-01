namespace FantasyExploration.Engine;

// 測試模式記在冒險者身上的標籤（規格見 design/plan/test-mode.md），跟著存檔走；平常的局都沒有
public static class TestTags
{
    public const string Mode = "TestMode";

    // 生命最少留 1（Physics）；疲勞不增加（Fatigue）；背多重都走得動（GameObject.IsOverburdened）
    public const string NoDeath = "TestNoDeath", NoFatigue = "TestNoFatigue", NoWeight = "TestNoWeight";

    // 指定的天氣（Sky 的名字）；沒有就照世界原本的（GameState.SkyOver）
    public const string Sky = "TestSky";

    // 整張地圖看得見（GameState.UpdateFov）
    public const string SeeAll = "TestSeeAll";
}
