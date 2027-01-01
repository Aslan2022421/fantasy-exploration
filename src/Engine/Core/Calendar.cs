namespace FantasyExploration.Engine;

// 時刻與曆法（照 Qud 的 Calendar）：1200 回合一天、50 回合一小時；一年 365 天，從 1001 年起；
// 12 個月各 30 天，第 6 與第 7 個月之間另有 5 天（Month 是 0）。月份與時段還沒有名字，只寫數字。
// Ticks 是從 1001 年 1 月 1 日 0 時起算的回合數
public readonly record struct Calendar(long Ticks)
{
    public const int TurnsPerHour = 50;
    public const int TurnsPerDay = 1200;
    public const int DaysPerYear = 365;
    public const int FirstYear = 1001;

    // 開局是早上 6 點半（Qud 的 XRLGame：某一天的第 325 回合）
    public const int StartTurnOfDay = 325;

    // 那個世界過了幾回合是什麼時候：開局是某一天的早上 6 點半，哪一天由世界種子決定
    public static Calendar At(int seed, long turns) => new((long)new Random(seed ^ 0x5EED).Next(DaysPerYear) * TurnsPerDay + StartTurnOfDay + turns);

    private const int DaysPerMonth = 30, FestivalStart = 180, FestivalDays = 5;

    // 一天 11 個時段的起點（回合）
    private static readonly int[] PeriodStarts = { 0, 26, 151, 301, 451, 576, 626, 751, 901, 1051, 1176 };

    public int TurnOfDay => (int)(Ticks % TurnsPerDay);
    public int Hour => TurnOfDay / TurnsPerHour;
    public int Minute => TurnOfDay % TurnsPerHour * 60 / TurnsPerHour;
    public int Year => (int)(Ticks / (TurnsPerDay * DaysPerYear)) + FirstYear;
    private int DayOfYear => (int)(Ticks / TurnsPerDay % DaysPerYear);
    private bool Festival => DayOfYear is >= FestivalStart and < FestivalStart + FestivalDays;
    private int MonthDays => DayOfYear < FestivalStart ? DayOfYear : DayOfYear - FestivalDays;

    public int Month => Festival ? 0 : MonthDays / DaysPerMonth + 1;
    public int Day => Festival ? DayOfYear - FestivalStart + 1 : MonthDays % DaysPerMonth + 1;

    // 第幾個時段（0～10）
    public int Period
    {
        get
        {
            var turn = TurnOfDay;
            return Array.FindLastIndex(PeriodStarts, s => s <= turn);
        }
    }

    // 5 點到約 18 點 15 分算白天
    public bool IsDay => TurnOfDay is >= 250 and <= 912;

    // 日光照到冒險者周圍幾格（照 Qud 的 Daylight）：第 250 回合（5:00）起每回合大 1 格，第 913 回合（18:15）起從 80 格每回合小 1 格。
    // 超過 80 格是整區全亮
    public int DaylightRadius => TurnOfDay switch
    {
        < 250 => 0,
        <= 912 => TurnOfDay - 250,
        var turn => Math.Max(0, 80 - (turn - 913)),
    };

    // 日夜圖的第幾段（照 Qud 的 PlayerStatusBar）：0～6 是白天（6:30 到 20:00），7～9 是晚上
    public int ClockPhase
    {
        get
        {
            var turn = (TurnOfDay + 875) % TurnsPerDay;
            return turn < 675 ? turn * 7 / 675 : 7 + (turn - 675) * 3 / 525;
        }
    }

    // 離下一個白天（5 點）還有幾回合；現在就是白天是 0
    public int TurnsUntilDay => IsDay ? 0 : TurnOfDay < 250 ? 250 - TurnOfDay : TurnsPerDay - TurnOfDay + 250;

    // 白天還剩幾回合；現在是晚上是 0
    public int TurnsUntilNight => IsDay ? 913 - TurnOfDay : 0;

    public string DateText => Month == 0 ? $"6 月後第 {Day} 日" : $"{Month} 月 {Day} 日";
    public string TimeText => $"{Hour:00}:{Minute:00}";
}
