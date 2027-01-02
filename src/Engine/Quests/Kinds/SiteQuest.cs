namespace FantasyExploration.Engine;

// 找一個沒去過的地點（照 Qud 的 FindASiteDynamicQuestTemplate、FindASiteDynamicQuestManager）。
// 挑哪裡、怎麼指路在 Landmarks；台詞在 data/dialogue/Villagers.xml 的 quest.site
public sealed partial class GameState
{
    private sealed class SiteQuest : QuestType
    {
        // 挑目的地用的亂數
        private const int Salt = 75;

        // 目的地那一區的階級最高到哪：村子的階級，至少 2；開局村一律 2（VillageDynamicQuestContext.IsValidQuestDestination）
        private const int LeastTier = 2;

        public override QuestKind Kind => QuestKind.Site;

        // Qud 三種任務機會一樣（Dynamic Village Quests），我們沒有「到遠處做一件事」，找地點照樣三分之一
        public override Quest? Offer(GameState g, int turn)
        {
            var (world, town) = (g.World, g.Town);
            var rng = new Random(unchecked(world.ZoneSeed(town.WX, town.WY, town.Z, Salt) * 31 + turn * 7919));
            if (rng.Next(3) != 0) return null;
            var village = new Site(Site.Village, town.WX, town.WY);
            var cap = village == new Site(Site.Village, world.Villages[0].x, world.Villages[0].y) ? LeastTier : Math.Max(LeastTier, world.SurfaceTierAt(town.WX, town.WY));
            // 這個村子叫人找過的不再叫（usedLocations）
            var used = g.Quests.Where(o => o.Kind == Kind && o.GiverZone == town.Id).Select(o => o.Target).ToHashSet();
            var places = new Landmarks(world, g.Knows, s => world.SurfaceTierAt(s.WX, s.WY) <= cap && !used.Contains(ZoneManager.MakeId(s.WX, s.WY, Zone.SurfaceZ)), rng);
            if (places.Target(village) is not { } target || places.RouteTo(target) is not { } route) return null;
            var name = g.SiteName(target);
            return new Quest
            {
                Kind = Kind, Target = ZoneManager.MakeId(target.WX, target.WY, Zone.SurfaceZ), TargetName = name, SiteId = target.Id, Route = route,
                // 兩種來由機會一樣（QuestStoryType_FindASite：Travelers、Records）
                Story = rng.Next(2) == 0 ? "travelers" : "records",
                Title = $"找到{name}", Text = $"找到{name}。{RouteText(g, route)}。",
            };
        }

        // 任務頁寫的方向；距離照 Qud 寫數字，單位是世界地圖的格
        private static string RouteText(GameState g, Route r)
        {
            var mark = r.Mark.Kind == Site.Village ? g.VillageName(r.Mark.WX, r.Mark.WY) : $"{g.SiteName(r.Mark)}（{g.TownWord}{Compass(r.Mark.WX - g.Town.WX, r.Mark.WY - g.Town.WY)}邊）";
            return r.Kind switch
            {
                WayKind.Road => $"有一條路穿過{mark}，沿路往{r.Dir}走就會到",
                WayKind.River => $"有一條河流過{mark}，沿河往{r.Dir}走就會到",
                WayKind.Direction => $"它在{mark}的{r.Dir}方，世界地圖 {(r.Min == r.Max ? $"{r.Min}" : $"{r.Min}～{r.Max}")} 格遠",
                WayKind.Beside => $"它就在{mark}旁邊",
                _ => $"它離{mark}不遠，世界地圖 {r.Max} 格以內",
            };
        }

        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => folk.Where(o => IsElder(o) || IsVillager(o)).ToList();
        public override string Closing(Quest q, string giver, string home) => $"找到以後，回{home}告訴{giver}。";

        // 接下的時候把地標標上地圖（RevealMapNote）；目的地去過了就直接算找到（AfterQuestAdded 的 CheckCompleted）
        public override void Accepted(GameState g, Quest q)
        {
            g.Reveal(q.Route!.Mark);
            g.QuestsArrived();
        }

        // 到了目的地那一區的地表就算找到，不用進去；只聽說在哪不算（CheckCompleted 先看去過沒有）
        public override void Arrived(GameState g, Quest q)
        {
            if (q.Progress >= q.Need || !Been(q.Target)) return;
            q.Progress = q.Need;
            g.Log.Add($"你找到了{q.TargetName}。任務「{q.Title}」：{q.Status}。");

            // 先生成好的隔壁區不算去過
            bool Been(string id) => g.Zone.Id == id || g.World.Zones.TryGetValue(id, out var zone) && zone.Seen.Cast<bool>().Any(s => s);
        }

        public override (string Foe, string Place, string Thing) Deed(Quest q) => ("", q.TargetName, "");

        public override string Favor(Quest q) => $"找到{q.TargetName}";
        public override string Ask(Conversation c, Quest q) => c.Line(c.Suited($"quest.site.{q.Story}"), ("place", q.TargetName)) + c.WayTo(q);
        public override (string You, string Answer) Why(Conversation c, Quest q) => ("you.site.why", c.Line(c.Suited("site.why")));
        // 那裡住著誰
        public override string Foe(GameState g, Quest q) => g.OwnerOf(Site.Parse(q.SiteId));
        public override string Progress(Conversation c, Quest q) => c.Line("progress.site", ("place", q.TargetName)) + c.WayTo(q);
    }

    // 已經知道在哪：不用跑一趟，接下就算找到（「sequence break choice」）
    public bool KnowsAlready(Quest q) => q.Kind == QuestKind.Site && Knows(Site.Parse(q.SiteId));

    public void TellSite(Quest q)
    {
        AcceptQuest(q);
        q.Progress = q.Need;
    }
}
