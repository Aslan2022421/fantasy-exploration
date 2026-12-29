namespace FantasyExploration.Engine;

// 陸地、海、山脈、雨、湖、河、乾濕、冷熱、開局村、難度的圈用的數字，全部集中在這裡，用 tools/Measure 的「地理」調。海陸與山脈的做法照舊版 v0.1.7 的 continent.js，雨、湖、河照 Fantasy Map Simulator，數字換算成這裡的地圖大小。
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
        new(WorldShape.InlandSea, 23, 0.03, new Blob(0.5, 0.5, 0.6, 1.2)),
    };

    // 內海中間挖掉的那一塊：中心離世界中央最多偏多少（橫、直）、半徑、挖多深；有多少機率在偏過去的那一側開口接到外海，開口多寬
    public const double InletOffX = 0.2, InletOffY = 0.12, LeastInlet = 0.18, MostInlet = 0.36, InletRise = -1.6, MouthWidth = 0.13;
    public const int MouthPercent = 45;

    // 每團的半徑再乘上這之間的隨機數
    public const double LeastRadius = 0.85, MostRadius = 1.15;

    // 最大那塊陸地至少幾格（全世界 2000 格的四分之一）；不夠大就同一種形狀重抽，最多抽幾次
    // 全部的陸地也要有這麼多成在最大那一塊裡，斷成好幾塊的重抽
    public const int LeastMainland = 500, MostTries = 20;
    public const double LeastTogether = 0.8;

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

    // 沒有河流進來的湖，蒸發超過收到的水幾倍算乾湖（Fantasy Map Simulator）
    public const double DryLake = 4;

    // 適居度，照 Fantasy Map Simulator：由乾到濕五段各值多少（它的荒漠、草原、溫帶林、溫帶雨林）；河的水量從平均到最多值多少
    public static readonly double[] LivableByWetness = { 10, 30, 100, 90, 90 };
    public const double FlowWorth = 250;

    // 河口、海岸、港灣（八個方向只有一格是海）、有出口的淡水湖、沒有出口的鹹湖、乾湖各加多少
    public const double EstuaryWorth = 15, CoastWorth = 5, HarborWorth = 20, FreshLakeWorth = 30, SaltLakeWorth = 10, DryLakeWorth = -5;

    // 比 LivableHeight 每高 1 扣多少，低的反過來加。它的高度 0～100、海面 20、每高 5 扣 1；照海面與山地對到它的 20 與 67 換算
    public const double HeightScale = 47 / (Mountain - Waterline), LivableHeight = Waterline + 30 / HeightScale, HeightLoss = HeightScale / 5;

    // 聚落彼此的距離放不滿時每次除以多少
    public const double SpacingShrink = 1.2;

    // 國家踏進高地、山、河多花多少。Fantasy Map Simulator 是 300、2200、水量換算成 20～100，照搬的話國界只有四成停在山與大河；
    // 這裡的山與河常常只有一格寬，高地又到處都是，所以高地從這麼高才算，山與河加重，大河接近一般一格的二十倍
    public const double HighGround = 0.2, HighGroundCost = 300, MountainCost = 5000, RiverCostPerFlow = 20, LeastRiverCost = 20, MostRiverCost = 1000;

    // 水量這麼多算大河，大約是河裡水量最大的三分之一：路過這種河的地方才算渡口
    public const double BigRiver = 50;

    // 乾濕：雨量多少算中間；離水幾格以內比較濕、緊貼水邊加多少
    public const double MiddleRain = 0.6, ShoreWet = 0.25;
    public const int WetRange = 5;

    // 冷熱：最北比中間冷、最南比中間熱多少；起伏的大小與波長；比 MidHeight 每高 1 冷多少；整個世界最多偏冷或偏熱多少；多冷算冷、多熱算熱
    public const double NorthSouth = 0.6, HeatPatches = 0.3, HeatWave = 30, ColdPerHeight = 0.75, MidHeight = 0.2, MostLean = 0.3, ColdBelow = -0.15, HotAbove = 0.15;

    // 淺灘：最多跨幾格深海；要接過來的陸地至少幾格，再小的是海中的小島
    public const int MostShoal = 6, LeastShoalLand = 20;

    // 開局村：地勢要比這低、離山要超過幾格、離世界的左右與上下邊緣至少幾格
    public const double HomeHeight = 0.2;
    public const int HomeFromMountain = 2, HomeEdgeX = 6, HomeEdgeY = 3;

    // 難度的圈：從開局村走這麼遠（一格的寬是 1）起是第幾階；最外圈至少要有幾格走得到的陸地，不然開局村換一處
    public sealed record Ring(double From, int Tier);
    public static readonly Ring[] Rings = { new(0, 1), new(10, 2), new(17, 4), new(24, 5), new(31, 6), new(39, 8) };
    public const int LeastOutermost = 15;
}
