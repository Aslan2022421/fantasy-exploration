namespace FantasyExploration.Engine;

// 聲望變動的一筆（畫面跳視窗用）：哪一派、變多少、現在幾分、有沒有跨級
public sealed record ReputationNote(string Faction, int Change, int Now, bool Crossed);

// 聲望怎麼變（照 Qud 的 Reputation.Modify、GivesRep、VillageDynamicQuestContext），以及偷竊、打壞別人的東西
public sealed partial class GameState
{
    // 開局村的第一個任務、其他任務加多少（VillageDynamicQuestContext.getQuestReward）
    public const int FirstQuestReputation = 50, QuestReputation = 100;

    // 有名的人物死在冒險者手上，他那一派扣多少（GivesRep：基準 100 的兩倍），上下浮動一成
    public const int NotableDeathReputation = -200;

    // 有名的人物：藍圖標籤 Notable
    public const string NotableTag = "Notable";

    // 還沒給玩家看的聲望變動；畫面顯示完就清掉
    public List<ReputationNote> ReputationNotes { get; } = new();

    // 為什麼變動，寫在同一個視窗的最前面（送物品逾期）；沒有就只寫變多少
    public List<string> ReputationReasons { get; } = new();
    internal void ExplainReputation(string line) => ReputationReasons.Add(line);

    // 畫面拿去顯示：有原因先寫原因，再寫變多少；拿走就清掉
    public List<string> TakeReputationNews()
    {
        var lines = ReputationReasons.Concat(ReputationNotes.SelectMany(Describe)).ToList();
        ReputationReasons.Clear();
        ReputationNotes.Clear();
        return lines;
    }

    public void ChangeReputation(string faction, int amount)
    {
        if (amount == 0 || Factions.Get(faction) == null) return;
        var before = ReputationWith(faction);
        var note = new ReputationNote(faction, amount, before + amount, ReputationLevel(before) != ReputationLevel(before + amount));
        Reputations[faction] = note.Now;
        ReputationNotes.Add(note);
        foreach (var line in Describe(note)) AddLine(line);
    }

    // 變多少、現在幾分；跨級再加一句新態度。加的綠、減的紅，分數照等級上色（Reputation.GetColor）
    public IEnumerable<string> Describe(ReputationNote n)
    {
        var name = FactionName(n.Faction);
        var color = ReputationColor(n.Now);
        yield return $"你在{name}的聲望{(n.Change > 0 ? "增加" : "減少")} {LogColor.Mark(n.Change > 0 ? 'G' : 'R', Math.Abs(n.Change).ToString())}，現在是 {LogColor.Mark(color, n.Now.ToString())}。";
        if (n.Crossed) yield return $"{name}現在{LogColor.Mark(color, AttitudeText(n.Now))}。";
    }

    public static char ReputationColor(int reputation) => ReputationLevel(reputation) switch { -2 => 'R', -1 => 'r', 0 => 'C', 1 => 'g', _ => 'G' };

    public static string AttitudeText(int reputation) => ReputationLevel(reputation) switch
    {
        -2 => "痛恨你", -1 => "不喜歡你", 0 => "對你無所謂", 1 => "喜歡你", _ => "愛戴你",
    };

    // 態度說明（照 Qud 的 Faction.GetFeelingText）
    public string AttitudeDetails(string faction)
    {
        var reputation = ReputationWith(faction);
        return $"{AttitudeText(reputation)}{ReputationLevel(reputation) switch
        {
            -2 => "，連溫和的也會攻擊你。",
            -1 => "，但溫和的不會攻擊你。",
            0 => "，但好戰的會攻擊你。",
            1 => "，好戰的也不會攻擊你。",
            _ => "，把你當成自己人。",
        }}";
    }

    // 聲望頁列哪些派系：資料檔裡的，加上去過或聽說過的村莊
    public List<string> KnownFactions => Factions.Listed.Select(f => f.Id)
        .Concat(World.Villages.Where(v => KnowsVillage(v.x, v.y)).Select(v => Factions.OfVillage(v.x, v.y))).ToList();

    // 上下浮動一成，取 5 的倍數（GivesRep.VaryRep，100 以上的）
    public static int VaryReputation(int amount, Random rng) => 5 * (int)Math.Round((amount + 0.1 * amount * rng.Next(-5, 6) / 5) / 5);

    // 冒險者打死有名的人物：他那一派扣聲望。打死一般村民只有看到的人記恨
    internal void NotableDied(GameObject dead)
    {
        if (dead.BlueprintTag(NotableTag) != null && dead.GetPart<Brain>() is { Faction.Length: > 0 } brain) ChangeReputation(brain.Faction, VaryReputation(NotableDeathReputation, rng));
    }

    // ---- 偷竊（Container.AttemptOpen）：開著別人的箱子拿走的先記著，關上時照總價值算一次 ----

    private GameObject? robbed;
    private double stolenValue;
    private bool takingAll;

    // 一次拿好幾樣：中間花時間也先不算，全部拿完才一起算
    internal void BeginTakingAll() => takingAll = true;
    internal void EndTakingAll()
    {
        takingAll = false;
        SettleTheft();
    }

    // 冒險者又做了一個動作
    internal void TheftOnAction()
    {
        if (!takingAll) SettleTheft();
    }

    internal void TookFromContainer(GameObject container, GameObject item)
    {
        if (container.Owner.Length == 0 || item.Owner.Length == 0) return;
        if (robbed != container) SettleTheft();
        robbed = container;
        stolenValue += item.Value;
    }

    // 關上箱子（畫面呼叫），或接著做別的事：主人那一派看到的人記一筆偷竊，倍數是總價值 ÷ 20，至少 1
    public void SettleTheft()
    {
        if (robbed is not { } box) return;
        var value = stolenValue;
        (robbed, stolenValue) = (null, 0);
        CallForHelp(box, Player, HelpCause.Theft, null, Math.Max(1, value / 20));
    }

    // ---- 打別人的東西（Physics.CheckBroadcastForHelp）：剩不到一半、或打第 3 下起，看得到的主人求援；意外打到的是剩不到三成、第 5 下 ----

    private const string TimesHitTag = "TimesHit";

    internal void PropertyHit(GameObject o, GameObject attacker, bool accidental, (Zone zone, int x, int y) at)
    {
        if (attacker != Player || o.IsCreature || o.Owner.Length == 0 || o.GetStat(Stats.Hitpoints) is not { } hp) return;
        if (hp.Value >= hp.BaseValue * (accidental ? 0.3 : 0.5))
        {
            var times = int.Parse(o.Tags.GetValueOrDefault(TimesHitTag, "0")) + 1;
            o.Tags[TimesHitTag] = times.ToString();
            if (times < (accidental ? 5 : 3)) return;
        }
        CallForHelp(o, attacker, HelpCause.Trespass, at);
    }
}
