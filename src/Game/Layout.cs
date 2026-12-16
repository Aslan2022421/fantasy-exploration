using FantasyExploration.Engine;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 版面（照 Caves of Qud）：上方兩行（狀態、生命長條）、左邊一區地圖、最下面一行（效果｜目標｜按鍵）、右邊一欄。
// k 是放大倍數：地圖一格 8k×12k（CP437 8×8 字橫放 k 倍、直放 1.5k 倍），介面字半格 6k×12k
internal sealed record Layout(int K, Point Window)
{
    public Point MapCell => new(8 * K, 12 * K);
    public Point TextCell => new(6 * K, 12 * K);
    public int Row => 12 * K;
    public int MapX => 0;
    public int MapY => 2 * Row;
    public int MapW => Zone.Width * MapCell.X;
    public int MapH => Zone.Height * MapCell.Y;
    public int BottomY => MapY + MapH;
    public int PanelX => MapW;
    public int MapTextCols => MapW / TextCell.X;
    public int PanelCols => (Window.X - MapW) / TextCell.X;
    public int Rows => Window.Y / Row;

    public const int MinPanelCols = 40;
    public const int MaxPanelCols = 60;

    // 挑放得下的最大倍數，視窗寬度＝地圖加右欄
    public static Layout Pick(int screenW, int screenH)
    {
        var k = 1;
        for (var t = 2; t <= 4; t++)
            if (Zone.Width * 8 * t + MinPanelCols * 6 * t <= screenW * 0.95 && 28 * 12 * t <= screenH * 0.9) k = t;
        var panel = Math.Min(MaxPanelCols, (int)((screenW * 0.95 - Zone.Width * 8 * k) / (6 * k)));
        return new Layout(k, new Point(Zone.Width * 8 * k + panel * 6 * k, 28 * 12 * k));
    }
}
