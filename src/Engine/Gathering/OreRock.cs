namespace FantasyExploration.Engine;

// 裡面有礦的岩石：一塊佔一格，外表跟那種岩石一模一樣，用挖牆的規則打穿（GameState.Digging）。
// 生成時就決定出幾塊、各在生命剩多少時掉，所以打穿前一定掉完，存讀檔後接著敲也不會多掉或少掉
public sealed class OreRock : Part
{
    // 這麼多塊裡有一塊多出 1 塊礦
    public const int ExtraOneIn = 3;

    // 出哪一種礦（藍圖名，藍圖寫）
    public string Ore { get; set; } = "";

    // 只單獨放一塊、只出 1 塊（藍圖寫）
    public bool Single { get; set; }

    // 生命剩到這個數字就掉一塊；沒有第二塊是 -1
    public int First { get; set; } = -1;
    public int Second { get; set; } = -1;

    public int Yield => (First >= 0 ? 1 : 0) + (Second >= 0 ? 1 : 0);

    // hp 是滿的生命
    internal void Fill(int hp, Random rng)
    {
        First = rng.Next(hp);
        Second = !Single && rng.Next(ExtraOneIn) == 0 ? rng.Next(hp) : -1;
    }

    // 生命從 from 敲到 to，掉幾塊
    internal int Loosened(int from, int to) => new[] { First, Second }.Count(at => at >= to && at < from);
}
