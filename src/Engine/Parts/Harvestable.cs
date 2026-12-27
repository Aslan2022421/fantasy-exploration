namespace FantasyExploration.Engine;

// 採得到東西的植株（照 Qud 的 Harvestable）：熟的才能採，不用工具、不會失敗，花一個動作；採完植株留著，變成沒熟的樣子。
// 生成時沒熟的不會自己變熟（照 Qud），採過的才會再長：草藥隔 RegrowDays 天，果樹照矮人要塞一年一季。
// 採與再長的檢查在 GameState.Harvesting
public sealed class Harvestable : Part, IHandle<ObjectCreatedEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Harvest = "Harvest", UnripeSuffix = "（沒熟）";

    // 採到什麼（藍圖名）、一次幾個（v0.1 的 1～2 個）
    public string Product { get; set; } = "";
    public string Amount { get; set; } = "1-2";

    // 生成時熟的機率；沒寫就一定熟（Qud 的 StartRipeChance 沒寫是 1:1）
    public int RipePercent { get; set; } = 100;

    // 採完幾天再長；0 是不用這個
    public int RegrowDays { get; set; }

    // 一年第幾天到第幾天有果實（1 月 1 日是第 0 天）；都是 0 是不用這個。採過的到下一次進入這一季再熟
    public int SeasonStart { get; set; }
    public int SeasonEnd { get; set; }

    public bool Ripe { get; set; }

    // 第幾回合採的；-1 是沒採過
    public int PickedTurn { get; set; } = -1;

    public DfColor RipeColor { get; set; } = DfColor.LightGreen;
    public DfColor UnripeColor { get; set; } = DfColor.DarkGray;

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        SetRipe(e.Rng.Next(100) < RipePercent);
        return true;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Ripe && !e.Held) e.Add(new ObjectAction(Harvest, 'H', "採集") { Use = true, Default = 10 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Harvest && Ripe && e.Game.HarvestFrom(this)) e.Energy = ActionManager.ActionCost;
        return true;
    }

    // 熟不熟看顏色，名稱也寫，查看時才看得出來
    internal void SetRipe(bool ripe)
    {
        Ripe = ripe;
        if (Parent.GetPart<Render>() is not { } r) return;
        r.Color = ripe ? RipeColor : UnripeColor;
        r.DisplayName = r.DisplayName.Replace(UnripeSuffix, "") + (ripe ? "" : UnripeSuffix);
    }

    internal void Picked(long turn)
    {
        PickedTurn = (int)turn;
        SetRipe(false);
    }

    // 採過、時間也到了就再熟。turn 是現在第幾回合，now 是現在的日期
    internal void Regrow(long turn, Calendar now)
    {
        if (Ripe || PickedTurn < 0 || !Due(turn, now)) return;
        PickedTurn = -1;
        SetRipe(true);
    }

    private bool Due(long turn, Calendar now)
    {
        if (SeasonEnd > 0)
        {
            var picked = (now.Ticks - (turn - PickedTurn)) / Calendar.TurnsPerDay;
            // 今年這一季還沒開始就等今年，已經在季中或過了就等明年
            var season = picked / Calendar.DaysPerYear * Calendar.DaysPerYear + SeasonStart;
            if (picked >= season) season += Calendar.DaysPerYear;
            return now.Ticks / Calendar.TurnsPerDay >= season;
        }
        return RegrowDays > 0 && turn - PickedTurn >= (long)RegrowDays * Calendar.TurnsPerDay;
    }
}
