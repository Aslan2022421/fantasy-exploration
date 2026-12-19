using FantasyExploration.Engine;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 版面：一般視窗，大小盡量用滿桌面（留下工作列與標題列）。最上面一行狀態，接著生命、等級兩條長條（跟地圖一樣寬）與右邊的按鈕；
// 左邊是地圖，整區都看得到，在放得下的範圍內畫到最大；右邊一欄是小地圖、附近物品、訊息紀錄（照 Qud），最下面一行是效果｜目標｜按鍵。
// K 是介面字的放大倍數，半格 6K×12K；MapCell 是地圖一格的大小，寬高比固定 2:3（Qud 一格 16×24），
// 高度用不完時地圖放在上下正中間。
// 視窗大小只看桌面多大，跟版面放什麼無關
internal sealed record Layout(int K, Point MapCell, Point Window)
{
    // 上方佔幾行：狀態、生命、等級
    public const int TopRows = 3;
    private const int MinPanelCols = 25;

    public Point TextCell => new(6 * K, 12 * K);
    public int Row => 12 * K;

    public int MapX => 0;
    public int MapY => PanelY + (BottomY - PanelY - MapH) / 2;
    public int MapW => Zone.Width * MapCell.X;
    public int MapH => Zone.Height * MapCell.Y;
    public int MapTextCols => Cols(MapW);

    public int BottomY => Window.Y - Row;

    public int PanelX => MapW;
    public int PanelY => TopRows * Row;
    public int PanelW => Window.X - MapW;
    public int PanelCols => Cols(PanelW);
    public int PanelRows => (BottomY - PanelY) / Row;

    public int ScreenCols => Cols(Window.X);

    // 這麼寬要幾個半格才蓋得滿（最後一格可能超出一點）
    private int Cols(int pixels) => (pixels + TextCell.X - 1) / TextCell.X;

    // 先挑介面字的倍數，再挑放得下的最大地圖格。地圖格只用兩種：8×12 的倍數用 8×8 字型整數放大，
    // 20×30 的倍數用 20×30 字型（見 MapFont），其他大小筆畫會粗細不一
    public static Layout Pick(int availableW, int availableH)
    {
        bool Fits(Point cell, int t) => Zone.Width * cell.X + (MinPanelCols - 1) * 6 * t <= availableW
            && Zone.Height * cell.Y + (TopRows + 1) * 12 * t <= availableH;
        var k = 1;
        for (var t = 2; t <= 6; t++)
            if (Fits(new Point(8 * t, 12 * t), t)) k = t;
        var cell = new Point(8, 12);
        for (var n = 1; n <= 10; n++)
            foreach (var c in new[] { new Point(8 * n, 12 * n), new Point(20 * n, 30 * n) })
                if (Fits(c, k) && c.X > cell.X) cell = c;
        return new Layout(k, cell, new Point(availableW, availableH));
    }

    public string MapFont => MapCell.X % 8 == 0 ? "cp437_8x8" : "cp437_20x30";
}
