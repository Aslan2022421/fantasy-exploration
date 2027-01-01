namespace FantasyExploration.Engine;

// 跟誰聊得到什麼（使用者定：不要每個人都是同一排選項）。答不出來的不列；村長、開店的聊自己份內的，村民各知道兩件事
public sealed partial class Conversation
{
    // 一個村民知道幾件事（Claude 定）
    private const int KnownTopics = 2;

    private static readonly string[] All = { "trouble", "howareyou", "village", "news", "ruin", "living" };

    private void AddKnown(List<TalkOption> rows)
    {
        foreach (var id in KnownBy()) rows.Add(Topic($"you.{id}", ActOf(id)));
        rows.Add(Topic("you.from", From));
    }

    private IEnumerable<string> KnownBy()
    {
        if (IsElder) return new[] { "trouble", "ruin", "living" }.Where(HasAnswer);
        // 四處跑的商人看得多；守著一間店的聊近況
        if (IsMerchant) return (Trade == "merchant" ? new[] { "howareyou", "village", "news" } : new[] { "howareyou" }).Where(HasAnswer);
        if (AtMarket) return new[] { "howareyou" };
        // 同一村的人 Voice 各差一，所以知道的事錯開，整村問得到每一件；沒得講的往下一件遞補
        return Enumerable.Range(0, All.Length).Select(i => All[(me.Voice + i) % All.Length]).Where(HasAnswer).Take(KnownTopics);
    }

    private bool HasAnswer(string id) => id switch
    {
        "trouble" => game.TroubleHere != null || game.NearbyLair() != null,
        "news" => game.NewsFor(me).Count > 0,
        "village" => game.UnheardVillage != null,
        "ruin" => game.NearestRuin != null,
        "living" => CanTellLiving,
        _ => true,
    };

    private Action ActOf(string id) => id switch { "trouble" => Trouble, "news" => News, "village" => OtherVillage, "ruin" => OldPlace, "living" => Living, _ => HowAreYou };
}
