namespace FantasyExploration.Engine;

// 任務的流程：接下、進度、回報、放棄。誰託什麼在 GameState.Givers；每一種自己的做法在 Kinds
public sealed partial class GameState
{
    public List<Quest> Quests { get; } = new();

    // 這個聚落手上還沒結束的任務，先接的那一件
    public Quest? CurrentQuest => ActiveHere(Town.Id).FirstOrDefault();

    private IEnumerable<Quest> ActiveQuests => Quests.Where(q => !q.TurnedIn);

    // 讀檔時放回去
    internal void RestoreQuests(IEnumerable<Quest> quests) => Quests.AddRange(quests);

    public void AcceptQuest(Quest q)
    {
        Offers.Remove(q);
        q.Id = Quests.Count + 1;
        Quests.Add(q);
        Log.Add($"你接下了任務「{q.Title}」。");
        q.Type.Accepted(this, q);
        Remark($"mate.quest.{q.Word}", ("foe", q.TargetName), ("place", q.TargetName));
    }

    // ---- 進度：別枝發生了事就來說一聲 ----

    // 撿起或丟掉東西
    internal void CheckQuestItems()
    {
        foreach (var q in ActiveQuests) q.Type.Recount(this, q);
    }

    // 每過一回合（ActionManager.EachTurn），趕路、睡覺、等待都算
    internal void QuestsEachTurn()
    {
        if (PlayerDead) return;
        foreach (var q in ActiveQuests.ToList()) q.Type.EachTurn(this, q);
    }

    // 冒險者到了另一區
    internal void QuestsArrived()
    {
        foreach (var q in ActiveQuests) q.Type.Arrived(this, q);
    }

    // 死了一隻；ours 是冒險者或同伴打倒的
    internal void QuestsDeath(GameObject dead, bool ours)
    {
        foreach (var q in ActiveQuests.Where(q => q.Progress < q.Need && (ours ? q.Type.CountsKill(q, dead) : q.Type.CountsDeath(q, dead))))
        {
            q.Progress++;
            Log.Add($"任務「{q.Title}」：{q.Status}。");
        }
    }

    // 世界地圖要標哪幾區（區的編號）：做完的標託的那個聚落，沒做完的看那一種標不標目的地
    internal IEnumerable<string> QuestZones => ActiveQuests.Where(q => q.Ready || q.Type.ShowsTarget(q)).Select(q => q.Ready ? q.GiverZone : q.Target);

    // 任務頁右邊寫的：做到哪裡
    public string StatusOf(Quest q) => q.Type.StatusOf(this, q);

    private static bool IsQuestItem(GameObject o, Quest q) => o.Tags.GetValueOrDefault("Quest") == q.Id.ToString();

    // ---- 回報 ----

    // 報酬可以挑幾樣（照 Qud 的 DynamicQuestRewardElement_ChoiceFromPopulation）
    public const int RewardChoices = 3;

    // 報酬有哪些可以挑：照這一區階級的 Loot 表擲出不重複的三樣。同一個任務每次看都一樣，不能反悔重擲
    public List<List<GameObject>> RewardsOf(Quest q)
    {
        if (q.Type.OnlyPay(this, q) is { } pay) return new() { new() { pay } };
        // 送到別的聚落的，報酬照託的那個村子算
        var (wx, wy) = ZoneOf(q.GiverZone);
        var home = World.GetZone(wx, wy, Zone.SurfaceZ);
        var r = new Random(World.ZoneSeed(wx, wy, home.Z, 5000 + q.Id));
        var choices = new List<List<GameObject>>();
        for (var tries = 0; tries < 200 && choices.Count < RewardChoices; tries++)
        {
            var pick = Populations.Create("Loot", home.Tier, r);
            pick.ForEach(Introduce);
            if (pick.Count > 0 && choices.All(c => c[0].Blueprint != pick[0].Blueprint)) choices.Add(pick);
        }
        return choices;
    }

    // 回報：交出東西、拿挑好的那一樣報酬；回傳報酬的名字
    // count 是採東西的交幾份
    public string TurnInQuest(Quest q, int choice = 0, int count = 0)
    {
        if (!q.Type.CanTurnIn(this, q)) return "";
        var rewards = RewardsOf(q)[choice];
        count = q.Type.Amount(this, q, count);
        if (q.Type.HandIn(this, q, count) is { } pay) rewards.Insert(0, pay);
        var reputation = ReputationFor(q);
        q.StoodIn = Gone(q.IsDelivery ? q.ReceiverId : q.GiverId);
        Close(q, "");
        q.Type.Finished(this, q, count);
        var names = string.Join("、", rewards.Select(o => o.Name));
        Log.Add($"任務「{q.Title}」完成了，你拿到{names}。");
        foreach (var o in rewards) Stow(o);
        AwardXp(q.Type.Xp(count));
        var (wx, wy) = ZoneOf(q.GiverZone);
        var (foe, place, thing) = q.Type.Deed(q);
        AddDeed(Enum.Parse<DeedKind>(q.Kind.ToString()), wx, wy, foe, place, thing, q.Giver, q.Type.Tale(this, q), q.IsDelivery && !q.StoodIn ? q.Target : "", q.Receiver);
        // 每次交都加那一村的聲望（自訂：Qud 一村只有一兩個任務）
        ChangeReputation(Factions.OfVillage(wx, wy), reputation);
        return names;
    }

    // 做完這一件加多少聲望；送物品逾期扣的也是這麼多
    private int ReputationFor(Quest q) => q.GiverZone == ZoneManager.MakeId(World.Villages[0].x, World.Villages[0].y, Zone.SurfaceZ)
        && !Quests.Any(o => o.Done && o.GiverZone == q.GiverZone) ? FirstQuestReputation : QuestReputation;

    private void Close(Quest q, string outcome) => (q.TurnedIn, q.Outcome, q.EndTurn) = (true, outcome, (int)Actions.Turns);

    // ---- 放棄 ----

    // 託你的事可以說不做了的
    public bool CanGiveUp(Quest q) => !q.TurnedIn && q.Type.CanGiveUp(this, q);

    // 跟託的人說不做了：東西還回去，信與貨箱掉在別處的也不留
    public void GiveUp(Quest q)
    {
        if (!CanGiveUp(q)) return;
        q.Type.GivenUp(this, q);
        TakeQuestItems(q);
        Close(q, Quest.Dropped);
        Log.Add($"你放棄了任務「{q.Title}」。");
    }

    private void TakeQuestItems(Quest q)
    {
        void Clear(GameObject holder)
        {
            if (holder.GetPart<Inventory>() is not { } bag) return;
            bag.Objects.RemoveAll(o => IsQuestItem(o, q));
            foreach (var o in bag.Objects) Clear(o);
        }
        Clear(Player);
        foreach (var o in World.Zones.Values.Where(z => !z.IsWorldMap).SelectMany(z => z.AllObjects()).ToList())
        {
            if (IsQuestItem(o, q)) o.Zone!.Remove(o);
            else Clear(o);
        }
    }

    private static (int WX, int WY) ZoneOf(string id)
    {
        var at = id.Split('.');
        return (int.Parse(at[0]), int.Parse(at[1]));
    }
}
