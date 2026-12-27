namespace FantasyExploration.Engine;

// 任務與打聽：每個村莊的村長一次給一個任務，回報之後再給下一個
public sealed partial class GameState
{
    public List<Quest> Quests { get; } = new();

    // 打聽到的村莊（世界座標），世界地圖上會標出來
    public HashSet<string> KnownVillages { get; } = new();

    // 這個村莊還沒結束的任務
    public Quest? CurrentQuest => Quests.FirstOrDefault(q => q.GiverZone == Zone.Id && !q.TurnedIn);

    // 村長現在要託付的事；同一個村莊、同一個順位算出來的都一樣，問幾次都不變。附近沒有狼與哥布林、或剛解決過時改託跑腿的事（GameState.Errands），都託不出來才是 null
    public Quest? OfferQuest()
    {
        var done = Quests.Count(q => q.GiverZone == Zone.Id);
        if (OfferSite(done) is { } site) return site;
        // 託過一次事以後，偶爾會講起世界裡有名字的巨獸（G17）：三分之一機會，挑最近、還沒被打倒、冒險者打得過的
        if (done >= 1 && OfferGreatBeast(done) is { } beast) return beast;
        var r = new Random(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, 100 + done));
        return IntrudersNear() is { Count: > 0 } kinds ? IntruderQuest(new Quest { GiverZone = Zone.Id, Id = Quests.Count + 1 }, kinds[r.Next(kinds.Count)], r) : OfferErrand(done);
    }

    // 有名字的巨獸任務：沿用打倒的任務，SiteId 記著是哪一處據點的巨獸，TargetName 是牠的名字
    private const int GreatBeastQuestSalt = 108, GreatBeastOffers = 3;

    private Quest? OfferGreatBeast(int done)
    {
        var r = new Random(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, GreatBeastQuestSalt + done));
        if (r.Next(GreatBeastOffers) != 0) return null;
        // 這一次的託付已經拒絕過：改託別的事
        if (Zone.Creatures.Any(o => o.GetPart<Talker>() is { QuestGiver: true } && o.GetPart<Person>() is { Refused: > 0 })) return null;
        var prey = GreatBeasts.Of(World)
            .Where(b => !Deeds.Any(d => d.Kind == DeedKind.Big && (d.WX, d.WY) == (b.Lair.WX, b.Lair.WY)))
            .Where(b => !Quests.Any(q => q.SiteId == b.Lair.Id))
            .Where(b => Difficulty.Value(Player, GameObjectFactory.Template(b.Blueprint)!) < Difficulty.Hard)
            .OrderBy(b => Math.Max(Math.Abs(b.Lair.WX - Zone.WX), Math.Abs(b.Lair.WY - Zone.WY))) 
            .ThenBy(b => (b.Lair.WX, b.Lair.WY)).FirstOrDefault();
        if (prey == null) return null;
        var dir = Compass(prey.Lair.WX - Zone.WX, prey.Lair.WY - Zone.WY);
        var place = $"村子{dir}邊的{prey.Name}的巢穴";
        return new Quest
        {
            GiverZone = Zone.Id, Id = Quests.Count + 1, Kind = QuestKind.Slay, Target = prey.Blueprint, TargetName = prey.Name, Need = 1,
            SiteId = prey.Lair.Id, Place = place, Title = $"打倒{prey.Name}",
            Text = $"{prey.Name}住在{place}，已經殺過 {prey.Kills} 個人。去把牠除掉。",
        };
    }

    private static readonly (int dx, int dy)[] Neighbors8 = { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) };

    public void AcceptQuest(Quest q)
    {
        Quests.Add(q);
        Log.Add($"你接下了任務「{q.Title}」。");
        // 有名字的巨獸只在牠的巢穴裡，不用另外補
        if (q.Kind is QuestKind.Slay or QuestKind.Fetch && q.SiteId.Length == 0) LetIn(q);
        if (Errands.Contains(q.Kind)) StartErrand(q);
        if (q.Kind == QuestKind.Site) StartSite(q);
        Remark($"mate.quest.{q.Word}", ("foe", q.TargetName), ("place", q.TargetName));
    }

    // 報酬可以挑幾樣（照 Qud 的 DynamicQuestRewardElement_ChoiceFromPopulation）
    public const int RewardChoices = 3;

    // 報酬有哪些可以挑：照這一區階級的 Loot 表擲出不重複的三樣。同一個任務每次看都一樣，不能反悔重擲。
    // 送信只有錢，沒有東西可挑
    public List<List<GameObject>> RewardsOf(Quest q)
    {
        if (q.Kind == QuestKind.Letter)
        {
            var pay = GameObjectFactory.Create("Coin");
            pay.GetPart<Stacker>()!.Count = PayForLetter(q);
            return new() { new() { pay } };
        }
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
        if (!q.Ready && (!q.IsDelivery || q.TurnedIn || HeldFor(q) == null)) return "";
        if (q.Kind == QuestKind.Gather && GatheredFor(q, important: true) < q.Need) return "";
        var rewards = RewardsOf(q)[choice];
        if (q.IsDelivery) HandIn(HeldFor(q)!);
        if (q.Kind == QuestKind.Gather)
        {
            count = Math.Clamp(count, q.Need, Math.Min(q.Most, GatheredFor(q, important: true)));
            TakeGathered(q, count);
            var pay = GameObjectFactory.Create("Coin", rng);
            pay.GetPart<Stacker>()!.Count = GatherPay(q, count);
            rewards.Insert(0, pay);
        }
        if (q.Kind == QuestKind.Fetch) Bag.Objects.RemoveAll(o => IsQuestItem(o, q));
        var reputation = ReputationFor(q);
        Close(q, "");
        var names = string.Join("、", rewards.Select(o => o.Name));
        Log.Add($"任務「{q.Title}」完成了，你拿到{names}。");
        foreach (var o in rewards) Stow(o);
        AwardXp(q.Kind == QuestKind.Gather ? GatherXp(count) : QuestXp);
        var (wx, wy) = ZoneOf(q.GiverZone);
        AddDeed(Enum.Parse<DeedKind>(q.Kind.ToString()), wx, wy, q.Kind == QuestKind.Slay ? q.TargetName : "",
            q.Kind == QuestKind.Site ? q.TargetName : q.IsDelivery ? q.Place : "", q.Kind is QuestKind.Slay or QuestKind.Site ? "" : q.TargetName);
        // 每次交都加那一村的聲望（自訂：Qud 一村只有一兩個任務）
        ChangeReputation(Factions.OfVillage(wx, wy), reputation);
        return names;
    }

    // 做完這一件加多少聲望；送物品逾期扣的也是這麼多
    private int ReputationFor(Quest q) => q.GiverZone == ZoneManager.MakeId(World.Villages[0].x, World.Villages[0].y, Zone.SurfaceZ)
        && !Quests.Any(o => o.Done && o.GiverZone == q.GiverZone) ? FirstQuestReputation : QuestReputation;

    private static bool IsQuestItem(GameObject o, Quest q) => o.Tags.GetValueOrDefault("Quest") == q.Id.ToString();

    // 冒險者打倒一隻生物：得到經驗，任務的數量跟著加
    private void CountKill(GameObject dead, GameObject killer)
    {
        AwardKillXp(dead, killer);
        KillDeeds(dead);
        foreach (var q in Quests.Where(q => q is { Kind: QuestKind.Slay, TurnedIn: false } && q.Progress < q.Need))
        {
            // 有名字的巨獸要打到那一隻才算（據點標籤對得上）
            if (q.SiteId.Length > 0 ? dead.Tags.GetValueOrDefault(LairBuilder.Tag) != q.SiteId : q.Target != dead.Blueprint) continue;
            Advance(q);
        }
    }

    private void Advance(Quest q)
    {
        q.Progress++;
        Log.Add($"任務「{q.Title}」：{q.Status}。");
    }

    // 撿起或丟掉任務物品時，進度跟著變
    internal void CheckQuestItems()
    {
        foreach (var q in Quests.Where(q => q is { Kind: QuestKind.Gather, TurnedIn: false })) q.Progress = Math.Min(q.Need, GatheredFor(q, important: true));
        foreach (var q in Quests.Where(q => !q.TurnedIn && (q.Kind == QuestKind.Fetch || q.IsDelivery)))
            q.Progress = HeldFor(q) != null ? 1 : 0;
    }

    // 打聽附近：最近、還不知道的村莊，記到世界地圖上；都知道了是 null
    public (int x, int y)? HearOfVillage()
    {
        var near = UnheardVillage;
        if (near is { } v) KnownVillages.Add($"{v.x}.{v.y}");
        return near;
    }

    // 還沒聽說過的村莊裡最近的；這一村不算，在它的市集或別的區裡問也一樣
    public (int x, int y)? UnheardVillage => World.Villages.Where(p => p != HomeHere && !KnownVillages.Contains($"{p.x}.{p.y}"))
        .OrderBy(p => Math.Max(Math.Abs(p.x - Zone.WX), Math.Abs(p.y - Zone.WY))).Cast<(int x, int y)?>().FirstOrDefault();

    // 在世界地圖上直直走到那一區大約幾回合：經過的每一格照地形算，迅捷 100（同 WorldStep）
    public int TravelTurns(int wx, int wy) => TravelTurns((Zone.WX, Zone.WY), (wx, wy));

    public int TravelTurns((int x, int y) from, (int x, int y) to)
    {
        const int size = ZoneManager.ZonesPerCell;
        var (x0, y0, dx, dy) = (from.x / size, from.y / size, to.x / size - from.x / size, to.y / size - from.y / size);
        var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return Enumerable.Range(1, steps).Sum(i =>
        {
            var (x, y) = (x0 + (int)Math.Round(dx * i / (double)steps), y0 + (int)Math.Round(dy * i / (double)steps));
            return 300 * GameObjectFactory.Template(World.TerrainAt(x * size, y * size))!.GetPart<TerrainTravel>()!.Segments / 1000;
        });
    }

    public static string Compass(int dx, int dy)
    {
        string[] names = { "東", "東北", "北", "西北", "西", "西南", "南", "東南" };
        var angle = Math.Atan2(-dy, dx) * 180 / Math.PI;
        return names[(int)Math.Round((angle + 360) % 360 / 45) % 8];
    }
}
