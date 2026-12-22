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
        var r = new Random(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, 100 + done));
        var q = new Quest { GiverZone = Zone.Id, Id = Quests.Count + 1 };
        if (r.Next(2) == 0)
        {
            (q.Target, q.TargetName, q.Need) = r.Next(2) == 0 ? ("Wolf", "狼", r.Next(2, 5)) : ("Goblin", "哥布林", r.Next(2, 4));
            q.Kind = QuestKind.Slay;
            q.Title = $"打倒{q.TargetName}";
            q.Place = "村子外面";
            q.Text = $"{q.TargetName}最近一直在村子外面徘徊，去放羊的人都不敢走遠。幫我們打倒 {q.Need} 隻。";
            return q;
        }
        q.Kind = QuestKind.Fetch;
        q.TargetName = LostThings[r.Next(LostThings.Length)];
        var spots = new List<(int dx, int dy)> { (0, 0), (0, -1), (0, 1), (-1, 0), (1, 0) }
            .Where(d => ZoneManager.Exists(Zone.WX + d.dx, Zone.WY + d.dy, Zone.Z + 1)).ToList();
        var (dx, dy) = spots[r.Next(spots.Count)];
        q.Target = ZoneManager.MakeId(Zone.WX + dx, Zone.WY + dy, Zone.Z + 1);
        q.Place = (dx == 0 && dy == 0 ? "村子" : $"村子{Compass(dx, dy)}邊那一區") + "的地下第1層";
        q.Title = $"找回{q.TargetName}";
        q.Text = $"哥布林摸進村子，偷走了{q.TargetName}，躲進{q.Place}。把它拿回來。";
        return q;
    }

    public void AcceptQuest(Quest q)
    {
        Quests.Add(q);
        Log.Add($"你接下了任務「{q.Title}」。");
        if (q.Kind != QuestKind.Fetch) return;
        var id = q.Target.Split('.').Select(int.Parse).ToArray();
        var cave = World.GetZone(id[0], id[1], id[2]);
        var item = GameObjectFactory.Create("QuestItem", rng);
        item.GetPart<Render>()!.DisplayName = q.TargetName;
        item.Tags["Quest"] = q.Id.ToString();
        var (sx, sy) = World.StairsDownPosition(id[0], id[1], id[2] - 1);
        // 放在離樓梯至少 8 格、走得到的地方（洞穴每一格都和樓梯相連）
        var spots = Around(sx, sy).Where(p => Math.Max(Math.Abs(p.x - sx), Math.Abs(p.y - sy)) >= 8 && cave.CanEnter(item, p.x, p.y)).Take(120).ToList();
        var spot = spots.Count > 0 ? spots[rng.Next(spots.Count)] : (x: sx, y: sy);
        cave.Add(item, spot.x, spot.y);
    }

    // 回報：交出東西、拿報酬（照這一區階級的 Loot 表擲一次）；回傳報酬的名字
    public string TurnInQuest(Quest q)
    {
        if (!q.Ready) return "";
        if (q.Kind == QuestKind.Fetch) Bag.Objects.RemoveAll(o => IsQuestItem(o, q));
        q.TurnedIn = true;
        var rewards = Populations.Create("Loot", Zone.Tier, rng);
        var names = string.Join("、", rewards.Select(o => o.Name));
        Log.Add($"任務「{q.Title}」完成了，你拿到{names}。");
        foreach (var o in rewards) Stow(o);
        AwardXp(QuestXp);
        return names;
    }

    private static bool IsQuestItem(GameObject o, Quest q) => o.Tags.GetValueOrDefault("Quest") == q.Id.ToString();

    // 冒險者打倒一隻生物：得到經驗，任務的數量跟著加
    private void CountKill(GameObject dead)
    {
        AwardKillXp(dead);
        foreach (var q in Quests.Where(q => q is { Kind: QuestKind.Slay, TurnedIn: false } && q.Target == dead.Blueprint && q.Progress < q.Need))
        {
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

    // 打聽附近：說出最近、還不知道的村莊在哪，並記到世界地圖上
    public string AskAround()
    {
        var near = (from x in Enumerable.Range(0, ZoneManager.WorldWidth)
            from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where World.IsVillage(x, y) && (x != Zone.WX || y != Zone.WY) && !KnownVillages.Contains($"{x}.{y}")
            orderby Math.Max(Math.Abs(x - Zone.WX), Math.Abs(y - Zone.WY))
            select (x, y)).Cast<(int x, int y)?>().FirstOrDefault();
        if (near is not { } v) return "別的村子你都知道了。";
        KnownVillages.Add($"{v.x}.{v.y}");
        return $"往{Compass(v.x - Zone.WX, v.y - Zone.WY)}走，過 {Math.Max(Math.Abs(v.x - Zone.WX), Math.Abs(v.y - Zone.WY))} 區有另一個村莊。";
    }

    public static string Compass(int dx, int dy)
    {
        string[] names = { "東", "東北", "北", "西北", "西", "西南", "南", "東南" };
        var angle = Math.Atan2(-dy, dx) * 180 / Math.PI;
        return names[(int)Math.Round((angle + 360) % 360 / 45) % 8];
    }
}
