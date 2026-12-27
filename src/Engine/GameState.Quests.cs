namespace FantasyExploration.Engine;

// 任務與打聽：每個村莊的村長一次給一個任務，回報之後再給下一個
public sealed partial class GameState
{
    private static readonly string[] LostThings = { "銀戒指", "舊族譜", "銅鈴", "家傳的酒杯" };

    public List<Quest> Quests { get; } = new();

    // 打聽到的村莊（世界座標），世界地圖上會標出來
    public HashSet<string> KnownVillages { get; } = new();

    // 這個村莊還沒結束的任務
    public Quest? CurrentQuest => Quests.FirstOrDefault(q => q.GiverZone == Zone.Id && !q.TurnedIn);

    // 村長現在要託付的事；同一個村莊、同一個順位算出來的都一樣，問幾次都不變
    public Quest OfferQuest()
    {
        var done = Quests.Count(q => q.GiverZone == Zone.Id);
        if (OfferSite(done) is { } site) return site;
        // 託過一次事以後，偶爾會講起世界裡有名字的巨獸（G17）：三分之一機會，挑最近、還沒被打倒、冒險者打得過的
        if (done >= 1 && OfferGreatBeast(done) is { } beast) return beast;
        var r = new Random(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, 100 + done));
        var q = new Quest { GiverZone = Zone.Id, Id = Quests.Count + 1 };
        // R21：9 區都有建築的大聚落沒有洞口，不託要進洞找東西的事，改託打倒的事
        var cave = World.IsOldVillage(Zone.WX, Zone.WY) ? (Zone.WX, Zone.WY) : World.VillageCave(Zone.WX, Zone.WY);
        if (r.Next(2) == 0 || cave == null)
        {
            (q.Target, q.TargetName, q.Need) = r.Next(2) == 0 ? ("Wolf", "狼", r.Next(2, 5)) : ("Goblin", "哥布林", r.Next(2, 4));
            q.Kind = QuestKind.Slay;
            q.Title = $"打倒{q.TargetName}";
            // 不在自己的聚落裡；緊鄰的都有建築就往外一區
            var around = new[] { 1, 2 }.Select(r => Neighbors8.Select(d => (dx: d.dx * r, dy: d.dy * r))
                .Where(d => ZoneManager.Exists(Zone.WX + d.dx, Zone.WY + d.dy, Zone.Z) && World.HomeOf(Zone.WX + d.dx, Zone.WY + d.dy) == null).ToList()).First(ways => ways.Count > 0);
            var way = around[r.Next(around.Count)];
            q.HuntZone = ZoneManager.MakeId(Zone.WX + way.dx, Zone.WY + way.dy, Zone.Z);
            q.Place = $"村子{Compass(way.dx, way.dy)}邊";
            q.Text = $"{q.TargetName}最近一直在{q.Place}徘徊，去放羊的人都不敢走遠。幫我們打倒 {q.Need} 隻。";
            return q;
        }
        q.Kind = QuestKind.Fetch;
        q.TargetName = LostThings[r.Next(LostThings.Length)];
        if (World.IsOldVillage(Zone.WX, Zone.WY))
        {
            // 舊存檔的村莊：任務照舊去村子底下
            q.Target = ZoneManager.MakeId(Zone.WX, Zone.WY, Zone.Z + 1);
            q.Place = "村子的地下第1層";
        }
        else
        {
            // 洞口在村外的一區，任務去那一區的地下第 1 層
            q.Target = ZoneManager.MakeId(cave.Value.x, cave.Value.y, Zone.Z + 1);
            q.Place = $"村子{Compass(cave.Value.x - Zone.WX, cave.Value.y - Zone.WY)}邊的洞裡";
        }
        q.Title = $"找回{q.TargetName}";
        q.Text = $"哥布林摸進村子，偷走了{q.TargetName}，躲進{q.Place}。把它拿回來。";
        return q;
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

    // 說好的那一區不夠數就補上，任務才做得完
    private void FillHunt(Quest q)
    {
        if (q.HuntZone.Length == 0) return;
        var id = q.HuntZone.Split('.').Select(int.Parse).ToArray();
        var there = World.GetZone(id[0], id[1], id[2]);
        ZoneBuilder.AddPack(there, q.Target, q.Need - there.Creatures.Count(o => o.Blueprint == q.Target && !o.IsDead), rng);
    }

    public void AcceptQuest(Quest q)
    {
        Quests.Add(q);
        Log.Add($"你接下了任務「{q.Title}」。");
        // 有名字的巨獸只在牠的巢穴裡，不用另外補
        if (q.Kind == QuestKind.Slay && q.SiteId.Length == 0) FillHunt(q);
        if (q.Kind == QuestKind.Site) StartSite(q);
        Remark($"mate.quest.{q.Kind.ToString().ToLowerInvariant()}", ("foe", q.TargetName), ("place", q.TargetName));
        if (q.Kind != QuestKind.Fetch) return;
        var id = q.Target.Split('.').Select(int.Parse).ToArray();
        var cave = World.GetZone(id[0], id[1], id[2]);
        var item = GameObjectFactory.Create("QuestItem", rng);
        item.GetPart<Render>()!.DisplayName = q.TargetName;
        item.Tags["Quest"] = q.Id.ToString();
        var (sx, sy) = World.StairsDownPosition(id[0], id[1], id[2] - 1);
        // 放在離樓梯至少 8 格、從樓梯走得到的地方
        var reach = ZoneBuilder.Reachable(cave, sx, sy);
        var spots = Around(sx, sy).Where(p => Math.Max(Math.Abs(p.x - sx), Math.Abs(p.y - sy)) >= 8 && reach[p.x, p.y] && cave.CanEnter(item, p.x, p.y)).Take(120).ToList();
        var spot = spots.Count > 0 ? spots[rng.Next(spots.Count)] : (x: sx, y: sy);
        cave.Add(item, spot.x, spot.y);
    }

    // 報酬可以挑幾樣（照 Qud 的 DynamicQuestRewardElement_ChoiceFromPopulation）
    public const int RewardChoices = 3;

    // 報酬有哪些可以挑：照這一區階級的 Loot 表擲出不重複的三樣。同一個任務每次看都一樣，不能反悔重擲
    public List<List<GameObject>> RewardsOf(Quest q)
    {
        var r = new Random(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, 5000 + q.Id));
        var choices = new List<List<GameObject>>();
        for (var tries = 0; tries < 200 && choices.Count < RewardChoices; tries++)
        {
            var pick = Populations.Create("Loot", Zone.Tier, r);
            pick.ForEach(Introduce);
            if (pick.Count > 0 && choices.All(c => c[0].Blueprint != pick[0].Blueprint)) choices.Add(pick);
        }
        return choices;
    }

    // 回報：交出東西、拿挑好的那一樣報酬；回傳報酬的名字
    public string TurnInQuest(Quest q, int choice = 0)
    {
        if (!q.Ready) return "";
        if (q.Kind == QuestKind.Fetch) Bag.Objects.RemoveAll(o => IsQuestItem(o, q));
        q.TurnedIn = true;
        var rewards = RewardsOf(q)[choice];
        var names = string.Join("、", rewards.Select(o => o.Name));
        Log.Add($"任務「{q.Title}」完成了，你拿到{names}。");
        foreach (var o in rewards) Stow(o);
        AwardXp(QuestXp);
        AddDeed(Enum.Parse<DeedKind>(q.Kind.ToString()), Zone.WX, Zone.WY, q.Kind == QuestKind.Slay ? q.TargetName : "", q.Kind == QuestKind.Site ? q.TargetName : "", q.Kind == QuestKind.Fetch ? q.TargetName : "");
        // 每次交都加那一村的聲望（自訂：Qud 一村只有一兩個任務）
        var home = q.GiverZone == ZoneManager.MakeId(World.Villages[0].x, World.Villages[0].y, Zone.SurfaceZ);
        ChangeReputation(Factions.OfVillage(Zone.WX, Zone.WY), home && Quests.Count(o => o.TurnedIn && o.GiverZone == q.GiverZone) == 1 ? FirstQuestReputation : QuestReputation);
        return names;
    }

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
            q.Progress++;
            Log.Add($"任務「{q.Title}」：{q.Status}。");
        }
    }

    // 撿起或丟掉任務物品時，進度跟著變
    private void CheckQuestItems()
    {
        foreach (var q in Quests.Where(q => q is { Kind: QuestKind.Fetch, TurnedIn: false }))
            q.Progress = Bag.Objects.Any(o => IsQuestItem(o, q)) ? 1 : 0;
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
