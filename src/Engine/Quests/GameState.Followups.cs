namespace FantasyExploration.Engine;

// 會接續的委託（使用者定，design/plan/review.md「會接續的委託」）：做完一件引出下一件，一條最多三段。
// 條件到了一定出現，不抽機率；拒絕就到此為止；由首領代收的不接下去。挑人與內容用自己的亂數，也不算進「做過幾件」，平常託的事才不會跟著變
public sealed partial class GameState
{
    public const int MostInChain = 3;
    private const int FollowSalt = 136;

    // 上一件；不是接續的是 null
    internal Quest? QuestBefore(Quest q) => q.Before == 0 ? null : Quests.FirstOrDefault(o => o.Id == q.Before);

    // 是一條裡的第幾段
    private int StepOf(Quest q) => QuestBefore(q) is { } before ? StepOf(before) + 1 : 1;

    // 做完了，後面還接得下去
    private bool LeadsOn(Quest q) => q.Done && !q.StoodIn && StepOf(q) < MostInChain;

    // 接在這一件後面的，手上的、還沒接的、拒絕了的都算
    private IEnumerable<Quest> After(Quest q) => Quests.Concat(Offers).Where(o => o.Before == q.Id);

    // 這個聚落做完的哪一件現在引得出下一件；others 是已經在託的
    private Quest? MakeFollowup(List<Quest> others)
    {
        var town = Town;
        foreach (var before in Quests.Where(q => q.GiverZone == town.Id && LeadsOn(q)).ToList())
        {
            var r = new Random(unchecked(World.ZoneSeed(town.WX, town.WY, town.Z, FollowSalt) * 31 + before.Id * 7919));
            if (before.Type.Follow(this, before, r) is not { } q || others.Any(o => o.Type.Group == q.Type.Group)) continue;
            q.Before = before.Id;
            if (!Entrust(q, others, r)) continue;
            NoteBefore(q, before);
            return q;
        }
        return null;
    }

    // 任務頁認得出上一件是哪件
    private static void NoteBefore(Quest q, Quest before) => q.Text += $"上一件是「{before.Title}」。";

    // 拒絕接續的、或開口的人沒了：留著紀錄，不再問，也不占名額
    internal void Decline(Quest q) => q.Declined = Math.Max(1, (int)Actions.Turns);

    // 這一種才拒絕過接續的、或沒有人可以回報而放棄：隔一陣子才再託，隔的天數跟做完的一樣
    private bool Stopped(QuestType type) => Offers.Concat(Quests).Any(q => q.GiverZone == Town.Id && q.Type.Group == type.Group
        && (q.Declined > 0 && IsRecent(q.Declined) || q.Outcome == Quest.Dropped && IsRecent(q.EndTurn)));

    private bool IsRecent(int turn) => Actions.Turns < turn + (long)IntruderDays * Calendar.TurnsPerDay;
}
