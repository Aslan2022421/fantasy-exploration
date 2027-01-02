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
            var r = FollowRng(before);
            if (before.Type.Follow(this, before, r) is not { } q || others.Any(o => o.Type.Group == q.Type.Group)) continue;
            q.Before = before.Id;
            if (!Entrust(q, others, r)) continue;
            NoteBefore(q, before);
            return q;
        }
        return null;
    }

    private Random FollowRng(Quest before) => new(unchecked(World.ZoneSeed(ZoneOf(before.GiverZone).WX, ZoneOf(before.GiverZone).WY, Zone.SurfaceZ, FollowSalt) * 31 + before.Id * 7919));

    // 這個人手上還沒準備好開口的事；沒有是 null
    internal Quest? NotYetFrom(GameObject who) => who.Id == 0 ? null : Offers.FirstOrDefault(q => q.GiverId == who.Id && q.Declined == 0 && q.From > Actions.Turns);

    // 是不是另外接上來的（哥布林又來了這種），不是平常抽到的
    internal bool IsSequel(Quest q) => QuestBefore(q) is { } before && q.Type.Follows(before, q);

    // 慕名來託：平常抽到的事，開口的人提得到你最近在這裡幫別人做的那一件。一件只引出一個；他自己託過你的，講他自己那件就好
    private void LinkFame(Quest q)
    {
        if (q.Before != 0 || Quests.Any(o => o.TurnedIn && o.Outcome != Quest.Dropped && ThankedBy(o, q.GiverZone).Id == q.GiverId)) return;
        // 最近的那一件接不下去、或已經引出別的，就不提，不往更早的找
        var before = Quests.Where(o => o.Done && ThankedBy(o, q.GiverZone).Id != 0).OrderBy(o => o.EndTurn).LastOrDefault();
        if (before == null || !LeadsOn(before) || Gone(ThankedBy(before, q.GiverZone).Id) || q.Type.Follows(before, q) || After(before).Any()) return;
        q.Before = before.Id;
        NoteBefore(q, before);
    }

    // 這個聚落裡誰記得你做的這一件：託的人，或收到東西的人（收件的聚落也記得你來過）；跟這裡無關的編號是 0
    internal static (int Id, string Name) ThankedBy(Quest q, string town) => q.GiverZone == town ? (q.GiverId, q.Giver)
        : q.IsDelivery && q.Done && q.Target == town ? (q.ReceiverId, q.Receiver) : (0, "");

    // 任務頁認得出上一件是哪件
    private static void NoteBefore(Quest q, Quest before) => q.Text += $"上一件是「{before.Title}」。";

    // 拒絕接續的、或開口的人沒了：留著紀錄，不再問，也不占名額
    internal void Decline(Quest q) => q.Declined = Math.Max(1, (int)Actions.Turns);

    // 這一種才拒絕過接續的：隔一陣子才再託，隔的天數跟做完的一樣
    private bool Stopped(QuestType type) => Offers.Any(q => q.GiverZone == Town.Id && q.Type.Group == type.Group
        && q.Declined > 0 && IsRecent(q.Declined));

    private bool IsRecent(int turn) => Actions.Turns < turn + (long)IntruderDays * Calendar.TurnsPerDay;
}
