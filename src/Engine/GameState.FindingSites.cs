namespace FantasyExploration.Engine;

// 「找一個沒去過的地點」的任務（照 Qud 的 FindASiteDynamicQuestTemplate、FindASiteDynamicQuestManager）。
// 挑哪裡、怎麼指路在 Landmarks；台詞在 data/dialogue/Villagers.xml 的 quest.site
public sealed partial class GameState
{
    // 挑目的地用的亂數
    private const int SiteSalt = 75;

    // 目的地那一區的階級最高到哪：村子的階級，至少 2；開局村一律 2（VillageDynamicQuestContext.IsValidQuestDestination）
    private const int LeastSiteTier = 2;

    // 各村開過口、還沒接的找地點任務。Qud 一開局就排好、之後不換，所以跟著存檔走
    public List<Quest> SiteOffers { get; } = new();

    public bool Knows(Site s) => s.Kind switch
    {
        Site.Village => KnowsVillage(s.WX, s.WY),
        Site.Lair => KnowsLair(s.WX, s.WY),
        _ => KnowsRuin(s.WX, s.WY),
    };

    // 說話時怎麼稱呼一個地方。村莊沒有名字，說是哪一國的
    public string SiteName(Site s) => s.Kind switch
    {
        Site.Village => $"{World.NationAt(s.WX, s.WY).Name}的村莊",
        Site.Lair => LairName(World.Lairs.At(s.WX, s.WY)!),
        _ => World.Ruins.At(s.WX, s.WY)!.Name,
    };

    // 佔著那裡的怪物（藍圖名）；村莊沒有
    public string OwnerOf(Site s) => s.Kind switch
    {
        Site.Lair => World.Lairs.At(s.WX, s.WY)!.Owner,
        Site.Ruin => World.Ruins.At(s.WX, s.WY)!.Enemy,
        _ => "",
    };

    // 這一次輪到找地點的任務就給出來；不是、或沒有地方可以找是 null。
    // Qud 三種任務機會一樣（Dynamic Village Quests），我們沒有「到遠處做一件事」，找地點照樣三分之一，其餘是狼與哥布林的事（GameState.Intruders）
    private Quest? OfferSite(int done)
    {
        var rng = new Random(unchecked(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, SiteSalt) * 31 + done * 7919));
        if (rng.Next(3) != 0) return null;
        if (SiteOffers.FirstOrDefault(o => o.GiverZone == Zone.Id) is not { } q)
        {
            if (MakeSiteQuest(rng) is not { } made) return null;
            SiteOffers.Add(q = made);
        }
        q.Id = Quests.Count + 1;
        return q;
    }

    private Quest? MakeSiteQuest(Random rng)
    {
        var village = new Site(Site.Village, Zone.WX, Zone.WY);
        var cap = village == new Site(Site.Village, World.Villages[0].x, World.Villages[0].y) ? LeastSiteTier : Math.Max(LeastSiteTier, World.SurfaceTierAt(Zone.WX, Zone.WY));
        // 這個村子叫人找過的不再叫（usedLocations）
        var used = Quests.Where(o => o.Kind == QuestKind.Site && o.GiverZone == Zone.Id).Select(o => o.Target).ToHashSet();
        var places = new Landmarks(World, Knows, s => World.SurfaceTierAt(s.WX, s.WY) <= cap && !used.Contains(ZoneManager.MakeId(s.WX, s.WY, Zone.SurfaceZ)), rng);
        if (places.Target(village) is not { } target || places.RouteTo(target) is not { } route) return null;
        // 回哪裡、找誰（b_return 那一步的字）
        var elder = Zone.Creatures.FirstOrDefault(o => !o.IsDead && o.GetPart<Talker>() is { QuestGiver: true });
        var back = VillageName(Zone.WX, Zone.WY) + (elder == null ? "告訴村長" : $"告訴村長{Person.Of(elder).Name}");
        var name = SiteName(target);
        return new Quest
        {
            Kind = QuestKind.Site, GiverZone = Zone.Id, Target = ZoneManager.MakeId(target.WX, target.WY, Zone.SurfaceZ), TargetName = name, SiteId = target.Id, Route = route,
            // 兩種來由機會一樣（QuestStoryType_FindASite：Travelers、Records）
            Story = rng.Next(2) == 0 ? "travelers" : "records",
            Title = $"找到{name}", Text = $"找到{name}。{RouteText(route)}。找到以後，回{back}。",
        };
    }

    // 任務頁寫的方向；距離照 Qud 寫數字，單位是世界地圖的格
    private string RouteText(Route r)
    {
        var mark = r.Mark.Kind == Site.Village ? VillageName(r.Mark.WX, r.Mark.WY) : $"{SiteName(r.Mark)}（村子{Compass(r.Mark.WX - Zone.WX, r.Mark.WY - Zone.WY)}邊）";
        return r.Kind switch
        {
            WayKind.Road => $"有一條路穿過{mark}，沿路往{r.Dir}走就會到",
            WayKind.River => $"有一條河流過{mark}，沿河往{r.Dir}走就會到",
            WayKind.Direction => $"它在{mark}的{r.Dir}方，世界地圖 {(r.Min == r.Max ? $"{r.Min}" : $"{r.Min}～{r.Max}")} 格遠",
            WayKind.Beside => $"它就在{mark}旁邊",
            _ => $"它離{mark}不遠，世界地圖 {r.Max} 格以內",
        };
    }

    // 接下的時候把地標標上地圖（RevealMapNote）；目的地去過了就直接算找到（AfterQuestAdded 的 CheckCompleted）
    private void StartSite(Quest q)
    {
        SiteOffers.Remove(q);
        Reveal(q.Route!.Mark);
        CheckSites();
    }

    private void Reveal(Site s)
    {
        if (Knows(s)) return;
        (s.Kind switch { Site.Village => KnownVillages, Site.Lair => KnownLairs, _ => KnownRuins }).Add($"{s.WX}.{s.WY}");
    }

    // 已經知道在哪：不用跑一趟，接下就算找到（「sequence break choice」）
    public bool KnowsAlready(Quest q) => q.Kind == QuestKind.Site && Knows(Site.Parse(q.SiteId));

    public void TellSite(Quest q)
    {
        AcceptQuest(q);
        q.Progress = q.Need;
    }

    // 到了目的地那一區的地表就算找到，不用進去；只聽說在哪不算（CheckCompleted 先看去過沒有）
    private void CheckSites()
    {
        foreach (var q in Quests.Where(q => q is { Kind: QuestKind.Site, TurnedIn: false } && q.Progress < q.Need && Been(q.Target)))
        {
            q.Progress = q.Need;
            Log.Add($"你找到了{q.TargetName}。任務「{q.Title}」：{q.Status}。");
        }
        // 先生成好的隔壁區不算去過
        bool Been(string id) => Zone.Id == id || World.Zones.TryGetValue(id, out var zone) && zone.Seen.Cast<bool>().Any(s => s);
    }
}
