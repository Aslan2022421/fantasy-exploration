namespace FantasyExploration.Engine;

// 正在逃離一個對象或一個地點。剩幾回合就逃幾次行動。讀檔後照「是不是冒險者」或藍圖與最後的位置找回那個對象
public abstract class FleeEffect : Effect, IHandle<TurnStartingEvent>
{
    private GameObject? source;

    public bool OfPlayer { get; set; }
    public string SourceBlueprint { get; set; } = "";
    public int AtX { get; set; }
    public int AtY { get; set; }

    public override bool CountsDown => false;

    // 逃離誰；不設就是逃離 (AtX, AtY) 那一格
    public GameObject? Source
    {
        get => source;
        set
        {
            source = value;
            OfPlayer = value?.HasTag("Player") == true;
            SourceBlueprint = value == null || OfPlayer ? "" : value.Blueprint;
            if (value != null) (AtX, AtY) = (value.X, value.Y);
        }
    }

    // 現在要離開哪一格；對象死了、不在這一區是 null
    internal (int x, int y)? Away(GameState game)
    {
        if (OfPlayer) source ??= game.Player;
        else if (SourceBlueprint.Length > 0) source ??= Parent.Zone?.ObjectsAt(AtX, AtY).FirstOrDefault(o => o.Blueprint == SourceBlueprint);
        else return (AtX, AtY);
        if (source == null || source.IsDead || source.Zone != Parent.Zone) return null;
        return (AtX, AtY) = (source.X, source.Y);
    }

    // 新的換掉舊的
    protected void Replace(FleeEffect old)
    {
        old.Source = Source;
        (old.Duration, old.AtX, old.AtY) = (Duration, AtX, AtY);
    }

    public bool HandleEvent(TurnStartingEvent e)
    {
        if (Duration != Indefinite) Duration--;
        return true;
    }
}

// 恐懼（Terrified）：逃離嚇他的那個東西或那一格，時間到為止；冒險者也會被迫跑。新的恐懼換掉舊的
public sealed class TerrifiedEffect : FleeEffect
{
    public override string Name => "恐懼";
    public override string Details => "嚇得只顧著逃。";
    public override string StartText => "嚇得要逃！";
    public override string EndText => "不再害怕了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<TerrifiedEffect>() is not { } old) return true;
        Replace(old);
        return false;
    }
}

// 逃跑：生物自己決定要逃（保持距離、撤退時沒路），不算狀態，不顯示
public sealed class FleeingEffect : FleeEffect
{
    public override string Name => "";

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<FleeingEffect>() is not { } old) return true;
        Replace(old);
        return false;
    }
}
