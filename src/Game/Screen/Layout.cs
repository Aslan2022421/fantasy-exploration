using FantasyExploration.Engine;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 版面：一般視窗，大小盡量用滿桌面（留下工作列與標題列）。最上面一行狀態，接著生命、等級兩條長條（跟看得到的地圖一樣寬）與右邊的圖示按鈕；
// 右欄約佔五分之一寬（照 Qud），從上到下是小地圖、附近物品、訊息紀錄；左邊是地圖，放不下整區時最多蓋住 HiddenCols 格，
// 人（或瞄準、查看的那一格）靠近邊緣時畫面跟著移（MapView.Follow）。最下面一行是效果｜目標｜滑鼠指的東西或能做的事、遠程武器。
// K 是介面字的放大倍數，半格 9K×22K；MapCell 是地圖一格的大小，寬高比固定 2:3（Qud 一格 16×24），
// 高度用不完時地圖放在上下正中間。視窗大小只看桌面多大，跟版面放什麼無關
internal sealed record Layout(int K, Point MapCell, Point Window)
{
    // 上方佔幾行：狀態、生命、等級
    public const int TopRows = 3;
    // 圖示按鈕一顆多大（buttons_36x44 的一格，兩行高）、有幾顆
    public const int ButtonW = 36, ButtonH = 44, Buttons = 11;
    // 地圖最多讓右欄蓋住幾格寬
    private const int HiddenCols = 5;

    public Point TextCell => new(9 * K, 22 * K);
    public int Row => 22 * K;

    public int MapX => 0;
    public int MapY => PanelY + (BottomY - PanelY - MapH) / 2;
    // 看得到的地圖有幾格寬、幾點寬
    public int ViewCols => Math.Min(Zone.Width, (Window.X - MinPanelW(Window.X, K)) / MapCell.X);
    public int MapW => ViewCols * MapCell.X;
    public int MapH => Zone.Height * MapCell.Y;
    public int MapTextCols => Cols(MapW);

    public int BottomY => Window.Y - Row;

    public int PanelX => MapW;
    public int PanelY => TopRows * Row;
    public int PanelW => Window.X - MapW;
    public int PanelCols => Cols(PanelW);
    public int PanelRows => (BottomY - PanelY) / Row;

    public int ScreenCols => Cols(Window.X);

    private static int MinPanelW(int windowW, int k) => Math.Max(Buttons * ButtonW * k, windowW / 5);

    // 這麼寬要幾個半格才蓋得滿（最後一格可能超出一點）
    private int Cols(int pixels) => (pixels + TextCell.X - 1) / TextCell.X;

    // 先挑介面字的倍數，再挑放得下的最大地圖格。地圖格只用兩種：8×12 的倍數用 8×8 字型整數放大，
    // 20×30 的倍數用 20×30 字型（見 MapFont），其他大小筆畫會粗細不一
    public static Layout Pick(int availableW, int availableH)
    {
        var k = Math.Max(1, Math.Min(availableW / 1800, availableH / 900));
        bool Fits(Point cell) => (Zone.Width - HiddenCols) * cell.X + MinPanelW(availableW, k) <= availableW
            && Zone.Height * cell.Y + (TopRows + 1) * 22 * k <= availableH;
        var cell = new Point(8, 12);
        for (var n = 1; n <= 10; n++)
            foreach (var c in new[] { new Point(8 * n, 12 * n), new Point(20 * n, 30 * n) })
                if (Fits(c) && c.X > cell.X) cell = c;
        return new Layout(k, cell, new Point(availableW, availableH));
    }

    public string MapFont => FontOf(MapCell);

    // 滾輪放大能用的地圖格，從原本的大小起由小到大；最大到原本的三倍，再大就看不到幾格了
    public IReadOnlyList<Point> Zooms => Enumerable.Range(1, 30)
        .SelectMany(n => new[] { new Point(8 * n, 12 * n), new Point(20 * n, 30 * n) })
        .Where(c => c.X >= MapCell.X && c.X <= MapCell.X * 3).Distinct().OrderBy(c => c.X).ToList();

    public static string FontOf(Point cell) => cell.X % 8 == 0 ? "cp437_8x8" : "cp437_20x30";
}
