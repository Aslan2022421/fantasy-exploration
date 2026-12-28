namespace FantasyExploration.Engine;

// 寫詩、作曲（G11）：冒險者隨時能做，一次花半天（600 回合），可以中途停下；完成後照魅力擲好壞，寫進日誌，不會多出物品
public enum WritingKind { Poem, Song }

public sealed partial class GameState
{
    public const int WritingTurns = Calendar.TurnsPerDay / 2;

    public static readonly string[] WritingGrades = { "拙劣", "平庸", "尚可", "佳作", "傑作" };

    // 魅力修正每點把分數往上推 10，分數 0～99 分成五級（每 20 一級）
    public static int WritingGrade(int roll, int charismaMod) => Math.Clamp((roll - 1 + charismaMod * 10) / 20, 0, 4);

    private static readonly string[] WritingComments =
    {
        "寫出來的東西連自己都不想再看第二遍。",
        "勉強算是寫完了，還過得去。",
        "還不錯，比平常順手。",
        "自己看了也覺得滿意。",
        "這輩子寫過最好的一次，捨不得放下。",
    };

    internal WritingKind writing;

    public WritingKind? WritingNow => autoKind == AutoKind.Write ? writing : null;

    public bool StartWriting(WritingKind kind)
    {
        if (PlayerDead || AutoRunning) return false;
        var what = kind == WritingKind.Poem ? "寫詩" : "作曲";
        if (BurningBlock(what)) return false;
        if (VisibleFoesBlock(what, resting: false)) return false;
        writing = kind;
        BeginAuto(AutoKind.Write, WritingTurns);
        Log.Add($"你開始{what}。");
        return true;
    }

    internal void FinishWriting()
    {
        var unit = writing == WritingKind.Poem ? "首詩" : "首曲子";
        var grade = WritingGrade(rng.Next(1, 101), Player.StatMod(Stats.Charisma));
        var text = WritingGrades[grade];
        var comment = WritingComments[grade];
        WriteJournal(JournalPage.Chronicle, $"寫了一{unit}（{text}）：{comment}");
        FinishAuto($"你寫完了一{unit}（{text}）：{comment}");
    }
}

// 玩家動作選單裡的「寫詩」「作曲」（Adventurer 藍圖掛上）
public sealed class Writer : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string WritePoem = "WritePoem", ComposeSong = "ComposeSong";

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent != e.Game.Player) return true;
        e.Add(new ObjectAction(WritePoem, 'P', "寫詩") { Default = 10, Reach = 0 });
        e.Add(new ObjectAction(ComposeSong, 'C', "作曲") { Default = 10, Reach = 0 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == WritePoem) e.Game.StartWriting(WritingKind.Poem);
        else if (e.Command == ComposeSong) e.Game.StartWriting(WritingKind.Song);
        return true;
    }
}
