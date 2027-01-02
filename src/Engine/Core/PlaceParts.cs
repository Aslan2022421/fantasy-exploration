namespace FantasyExploration.Engine;

// 門（照 Qud 的 Door）：關著時擋路也擋視線，走進去就打開；開著時可以用「使用」關上
public sealed class Door : Part, IHandle<EnteringCellEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Toggle = "OpenClose", Pick = "PickLock";

    public bool Open { get; set; }
    public string ClosedGlyph { get; set; } = "+";
    public string OpenGlyph { get; set; } = "'";

    // 關著也看得過去（柵門）
    public bool SeeThrough { get; set; }

    // 上鎖（D8-1、T7）：Key 是鑰匙的藍圖名，或鑰匙標籤 Key 寫的那個字（遺跡每一層一把），可以好幾個用逗號分；身上（背包與裝備）有對應的就能解鎖
    public bool Locked { get; set; }
    public string Key { get; set; } = "";

    // 撬鎖失敗時射箭的機關已經射過了（GameState.PickLock）；一扇門只射一次，跟著存檔走
    public bool Sprung { get; set; }

    public bool HandleEvent(EnteringCellEvent e) => Open;

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Toggle, Open ? 'C' : 'O', Open ? "關上" : "打開") { Default = 10, Use = true });
        // 沒有鑰匙的上鎖的門：打不開，所以一開始亮著的是撬鎖。空白鍵還是只試著打開，不會沒問就觸發機關
        if (Locked && e.Game.KeyFor(e.Game.Player, this) == null) e.Add(new ObjectAction(Pick, 'P', $"撬鎖（成功率 {e.Game.PickChance}%）") { Default = 20 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Toggle) e.Game.UseDoor(Parent);
        if (e.Command == Pick) e.Game.PickLock(Parent);
        return true;
    }

    public void Set(bool open)
    {
        Open = open;
        if (Parent.GetPart<Render>() is not { } r) return;
        r.RenderString = open ? OpenGlyph : ClosedGlyph;
        r.Occluding = !open && !SeeThrough;
    }
}

// 床（照 Qud 的 Bed）：空白鍵或動作選單「睡覺」，睡多久由畫面問（GameState.Sleep）
public sealed class Bed : Part, IHandle<GetActionsEvent>
{
    public const string SleepOn = "SleepOnBed";

    // 上次是第幾回合有人要來睡；50 回合內不給別人（GameState.VillageLife）
    public int LastIdleUsed { get; set; } = -GameState.IdleReuse;

    // 睡在上面時，除了自然回血，每幾回合再回 1 點（Qud 是 10 減床的階級，我們沒有物品階級）
    public const int TurnsPerHeal = 10;

    // 可以睡幾回合（3、7.5、12 小時）
    public static readonly int[] Lengths = { 150, 375, 600 };

    public bool HandleEvent(GetActionsEvent e)
    {
        // 收在背包或身上的鋪蓋不能直接睡，要先丟在地上
        if (!e.Game.Holds(Parent)) e.Add(new ObjectAction(SleepOn, 'S', "睡覺") { Default = 10, Use = true, TouchesOwned = true });
        return true;
    }
}

// 容器：裡面的東西放在同一個物件的 Inventory；打開由畫面列清單
public sealed class Container : Part, IHandle<GetActionsEvent>
{
    public const string OpenIt = "OpenContainer";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(OpenIt, 'O', "打開") { Use = true, TouchesOwned = true });
        return true;
    }
}

// 會說話的人（說什麼在 Conversation）；QuestGiver 是首領（Leaders；誰會託事在 GameState.Givers）
public sealed class Talker : Part, IHandle<GetActionsEvent>
{
    public const string Chat = "Chat";

    public bool QuestGiver { get; set; }

    // 冒險者見過他了
    public bool Met { get; set; }

    // 說話由畫面開對話
    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.CanTalk(Parent)) e.Add(new ObjectAction(Chat, 'H', "說話") { Default = 10, Use = true });
        return true;
    }
}
