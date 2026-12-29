namespace FantasyExploration.Engine;

// 陸地、海、山脈、雨、湖、河、乾濕用的數字，全部集中在這裡，用 tools/Measure 的「地理」調。海陸與山脈的做法照舊版 v0.1.7 的 continent.js，雨、湖、河照 Fantasy Map Simulator，數字換算成這裡的地圖大小。
// 長度的單位是世界地圖一格的寬：一格在畫面上是 8×12，直的一格算 RowHeight 那麼長，畫出來才不會壓扁
internal static class LandNumbers
{
    public const double RowHeight = 1.5;

    // 一團隆起：中心與半徑是世界寬、高的比例，Rise 是抬多高（負的是往下挖）
    public sealed record Blob(double X, double Y, double R, double Rise);

    // 一種世界形狀：抽到的比重、每團中心最多偏多少、哪幾團
    public sealed record Template(WorldShape Shape, int Weight, double Jitter, params Blob[] Blobs);

    // 舊版的五種裡只抽這三種，比重 30、20、15 換算成合計 100。
    // 舊版的半島是直的，這裡的地圖橫的長，改成橫的；每局左右、上下隨機翻面
    public static readonly Template[] Templates =
    {
        new(WorldShape.Continent, 46, 0.05, new Blob(0.5, 0.5, 0.52, 1), new Blob(0.36, 0.38, 0.26, 0.4), new Blob(0.64, 0.64, 0.26, 0.4)),
        new(WorldShape.Peninsula, 31, 0.04, new Blob(0.68, 0.5, 0.44, 1), new Blob(0.38, 0.46, 0.22, 1), new Blob(0.2, 0.52, 0.16, 0.9)),
        new(WorldShape.InlandSea, 23, 0.03, new Blob(0.5, 0.5, 0.6, 1.2), new Blob(0.5, 0.5, 0.31, -1.6)),
    };

    // 每團的半徑再乘上這之間的隨機數
    public const double LeastRadius = 0.85, MostRadius = 1.15;

    // 最大那塊陸地至少幾格（全世界 2000 格的四分之一）；不夠大就同一種形狀重抽，最多抽幾次
    public const int LeastMainland = 500, MostTries = 20;

    // 隆起在 CoastLow 以下是深海（SeaFloor），CoastHigh 以上是平地（Plain），中間慢慢過渡
    public const double SeaFloor = -1.1, Plain = 0.04, CoastLow = 0.12, CoastHigh = 0.6;

    // 海岸的起伏：波長、加減多少隆起；整片陸地的外形再用雜訊推彎，推的波長與幅度。沒有推彎，海岸會是一圈橢圓
    public const double CoastWave = 18, CoastSwing = 0.5, WarpWave = 24, WarpSwing = 7;

    // 離世界邊緣這麼近就開始往下壓，壓到邊緣時隆起少掉 EdgeDrop；從哪裡開始壓照雜訊前後移動 EdgeSwing，海岸才不會跟邊緣平行
    public const double EdgeWidth = 5, EdgeDrop = 1.4, EdgeSwing = 5;

    // 山脈：幾塊板塊；相鄰兩塊有多少機率撞出山脈；半寬、最高抬多少；交界推彎的波長與幅度
    public const int Plates = 10, CollidePercent = 50;
    public const double RidgeHalfWidth = 2.6, RidgeHeight = 0.6, BendWave = 16, BendSwing = 3.5;

    // 陸地自己的起伏：波長、高低
    public const double HillWave = 14, HillSwing = 0.5;

    // 低於 Waterline 是水，高於 Mountain 是山地
    public const double Waterline = -0.34, Mountain = 0.42;

    // 沒有連到世界邊緣的水，這麼多格以上才算海（內海），比較小的照湖算
    public const int LeastSea = 40;

    // 積水比這更深才是湖，太淺的填成平地；湖至少、至多幾格，窪地太大就只積到比較低的地方，每次降 LakeDrop
    public const double LakeDepth = 0.14, LakeDrop = 0.03;
    public const int LeastLake = 2, MostLake = 50;

    // 這麼多格以下的湖，跟海只隔一格這麼低的地，就挖通變成海灣；挖通之後的高度
    public const int BayLake = 10;
    public const double SpitHeight = 0.1, BayFloor = Waterline - 0.05;

    // 雨：平地每過一格下掉幾成水氣；有的地方多、有的地方少，差多少、波長多長；爬到 LiftFrom 以上時每高 1 再下幾成；經過水面每格補回缺的幾成
    public const double RainShare = 0.025, RainPatches = 0.6, PatchWave = 20, LiftFrom = 0.3, LiftShare = 1.3, SeaRefill = 0.25;

    // 湖每格蒸發多少；水累積到多少才是河，河至少幾格
    public const double LakeEvaporation = 4, RiverFlow = 15;
    public const int ShortestRiver = 4;

    // 乾濕：雨量多少算中間；離水幾格以內比較濕、緊貼水邊加多少
    public const double MiddleRain = 0.6, ShoreWet = 0.25;
    public const int WetRange = 5;
}
