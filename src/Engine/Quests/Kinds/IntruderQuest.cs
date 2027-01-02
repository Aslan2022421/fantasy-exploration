namespace FantasyExploration.Engine;

// 一、兩隻狼或哥布林跑進聚落：附近真的有來源，才會有人託這件事（使用者定）。
// 哥布林來郊外有兩種來由（使用者定）：偷了東西（QuestKind.Fetch），或是來偵查地形；都不用進洞。
// 來源有兩種：附近還沒清掉的巢穴，或旁邊的地形會出現狼群。解決一次之後，同一個村子隔 30 天才會再有。接下任務才放
public sealed partial class GameState
{
    // 解決一次之後隔幾天（使用者定，跟草藥採完再長一樣；跑腿的也是）、一次最多幾隻
    public const int IntruderDays = 30, MostIntruders = 2;

    // 跑進來的帶著這個標籤，值是任務的編號
    public const string IntruderTag = "Intruder";

    // 現在可能跑進這個聚落的是哪幾種；剛解決過、附近沒有來源是空的
    public List<string> IntrudersNear() => IntruderQuest.Near(this);

    private sealed class IntruderQuest : QuestType
    {
        private const string Goblin = "Goblin";
        private static readonly string[] Kinds = { "Wolf", Goblin };
        private static readonly string[] LostThings = { "銀戒指", "舊族譜", "銅鈴", "家傳的酒杯" };

        public override QuestKind Kind => QuestKind.Slay;
        public override bool Is(Quest q) => q.Kind == QuestKind.Fetch || q.Kind == Kind && q.SiteId.Length == 0;
        private static bool IsTheft(Quest q) => q.Kind == QuestKind.Fetch;

        private static bool IsGoblins(Quest q) => IsTheft(q) || q.Story == Quest.Scouting;

        // 哥布林又來了：上一件也是哥布林
        public override bool Follows(Quest before, Quest q) => IsGoblins(before) && IsGoblins(q);
        private static bool IsAgain(GameState g, Quest q) => g.IsSequel(q);

        public override string Word(Quest q) => IsTheft(q) ? "fetch" : q.Story == Quest.Scouting ? Quest.Scouting : "slay";

        // 狼、偷東西、偵查合起來是一種（Near 也是合起來算）
        public override string Group => "intruder";
        public override bool CountsUp(Quest q) => !IsTheft(q);
        public override bool ShowsTarget(Quest q) => IsTheft(q);

        // ---- 託 ----

        public static List<string> Near(GameState g)
        {
            var town = g.Town;
            var names = Kinds.Select(GameObjectFactory.NameOf).ToHashSet();
            if (g.Deeds.Any(d => (d.WX, d.WY) == (town.WX, town.WY) && (d.Kind == DeedKind.Fetch || d.Kind == DeedKind.Slay && names.Contains(d.Foe))
                && g.Actions.Turns < d.Turn + (long)IntruderDays * Calendar.TurnsPerDay)) return new();
            var lairs = g.LairsAround(town).Where(l => !g.IsCleared(l)).Select(l => l.Owner).ToHashSet();
            return Kinds.Where(kind => lairs.Contains(kind) || (kind == "Wolf" && WolvesRoam(g))).ToList();
        }

        // 聚落那一格與周圍 8 格（世界地圖的格）有沒有會出現狼群的地形
        private static bool WolvesRoam(GameState g)
        {
            const int size = ZoneManager.ZonesPerCell;
            return (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
                let x = g.Town.WX + dx * size
                let y = g.Town.WY + dy * size
                where ZoneManager.Exists(x, y, Zone.SurfaceZ)
                select g.World.WildAt(x, y)).Distinct().Any(land => Populations.BlueprintsIn(Terrains.Tag(land, "Creatures")).Contains("Wolf"));
        }

        private static readonly (int dx, int dy)[] Sides = { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) };

        // 跑進哪一區：郊外挑一區；9 區都有建築的聚落沒有郊外，挑中心以外的
        private static (int dx, int dy) Side(GameState g, Random r)
        {
            var town = g.Town;
            var around = Sides.Where(d => ZoneManager.Exists(town.WX + d.dx, town.WY + d.dy, town.Z)).ToList();
            var outskirts = around.Where(d => g.World.HomeOf(town.WX + d.dx, town.WY + d.dy) == null).ToList();
            var ways = outskirts.Count > 0 ? outskirts : around;
            return ways[r.Next(ways.Count)];
        }

        public override Quest? Offer(GameState g, int turn)
        {
            var town = g.Town;
            var r = new Random(g.World.ZoneSeed(town.WX, town.WY, town.Z, 100 + turn));
            return Near(g) is { Count: > 0 } kinds ? Of(g, kinds[r.Next(kinds.Count)], r) : null;
        }

        // 巢穴還在，隔了三十天又來：上次打探的還是打探，偷東西的還是偷東西，失物不抽這裡丟過的
        public override Quest? Follow(GameState g, Quest before, Random r)
        {
            bool Here(Quest q) => q.GiverZone == g.Town.Id && IsGoblins(q);
            if (!IsGoblins(before) || g.Quests.Last(q => Here(q) && q.Done) != before || g.After(before).Any(IsGoblins) || !Near(g).Contains(Goblin)) return null;
            var lost = g.Quests.Where(q => Here(q) && IsTheft(q)).Select(q => q.TargetName);
            return Of(g, Goblin, r, !IsTheft(before), LostThings.Except(lost).ToArray());
        }

        public override string Tale(GameState g, Quest q) => IsAgain(g, q) ? "again" : base.Tale(g, q);

        // 附近沒有來源也照樣有
        public override Quest? ForTest(GameState g, string word, Random r) => word is "slay" or "fetch" or "scout" ? Of(g, word == "slay" ? "Wolf" : Goblin, r) : null;

        public override void MakeReady(GameState g, Quest q)
        {
            if (IsTheft(q)) g.FetchQuestItem(q);
            else base.MakeReady(g, q);
        }

        // scouting 是指定哥布林來打探還是偷東西，things 是能丟的東西；平常都用抽的
        private static Quest Of(GameState g, string kind, Random r, bool? scouting = null, string[]? things = null)
        {
            var town = g.Town;
            var count = r.Next(1, MostIntruders + 1);
            var way = Side(g, r);
            var q = new Quest
            {
                Kind = QuestKind.Slay, Target = kind, TargetName = GameObjectFactory.NameOf(kind), Need = count,
                HuntZone = ZoneManager.MakeId(town.WX + way.dx, town.WY + way.dy, town.Z), Place = $"{g.TownWord}{Compass(way.dx, way.dy)}邊",
            };
            if (kind == Goblin) return Goblins(q, count, g.TownWord, r, scouting ?? r.Next(2) == 0, things is { Length: > 0 } ? things : LostThings);
            q.Title = $"打倒{q.TargetName}";
            q.Text = $"{CountWord(q.Need)}隻{q.TargetName}跑進聚落，在{q.Place}徘徊，放羊的人都不敢過去。幫我們處理掉。";
            return q;
        }

        // 偷東西、偵查地形機會一樣
        private static Quest Goblins(Quest q, int count, string town, Random r, bool scouting, string[] things)
        {
            if (scouting)
            {
                q.Story = Quest.Scouting;
                q.Title = "處理來打探的哥布林";
                q.Text = $"{CountWord(count)}隻哥布林躲在{q.Place}，打探{town}裡有多少人、路怎麼走。趁還沒回去報信，先處理掉。";
                return q;
            }
            // 世界地圖標在牠們那一區
            (q.Kind, q.Target, q.TargetName, q.Need, q.Thieves) = (QuestKind.Fetch, q.HuntZone, things[r.Next(things.Length)], 1, count);
            q.Title = $"找回{q.TargetName}";
            q.Text = $"哥布林摸進{town}，偷走了{q.TargetName}。{CountWord(count)}隻哥布林還在{q.Place}，東西帶在身上。去把它拿回來。";
            return q;
        }

        private static string CountWord(int count) => count == 1 ? "一" : "兩";

        // 來打探的由首領開口，其他是村民
        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => q.Story == Quest.Scouting ? folk.Where(IsElder).ToList() : Villagers(folk);

        // 狼與哥布林還有來源
        public override bool StillNeeded(GameState g, Quest q) => Near(g).Contains(IsTheft(q) ? Goblin : q.Target);

        // ---- 做 ----

        // 接下任務時放進說好的那一區；那裡本來就有同一種的先算進去
        public override void Accepted(GameState g, Quest q)
        {
            if (q.HuntZone.Length == 0) return;
            var id = q.HuntZone.Split('.').Select(int.Parse).ToArray();
            var there = g.World.GetZone(id[0], id[1], id[2]);
            var (kind, count) = IsTheft(q) ? (Goblin, q.Thieves) : (q.Target, q.Need);
            var pack = there.Creatures.Where(o => o.Blueprint == kind && !o.IsDead && !o.IsCompanion).Take(count).ToList();
            pack.AddRange(ZoneBuilder.AddPack(there, kind, count - pack.Count, g.rng));
            foreach (var o in pack) o.Tags[IntruderTag] = q.Id.ToString();
            if (IsTheft(q)) HideLoot(g, q, there, pack);
        }

        // 失物在其中一隻身上，誰打倒牠都會掉在地上（Inventory 的 DeathEvent）；一隻都放不下時直接掉在那一區
        private static void HideLoot(GameState g, Quest q, Zone there, List<GameObject> pack)
        {
            var item = GameObjectFactory.Create("QuestItem", g.rng);
            item.GetPart<Render>()!.DisplayName = q.TargetName;
            item.Tags["Quest"] = q.Id.ToString();
            if (pack.Count > 0) { pack[g.rng.Next(pack.Count)].GetPart<Inventory>()!.Add(item); return; }
            var (x, y) = Around(Zone.Width / 2, Zone.Height / 2).First(p => there.CanEnter(g.Player, p.x, p.y) && !there.IsDeep(p.x, p.y));
            there.Add(item, x, y);
        }

        public override void Recount(GameState g, Quest q)
        {
            if (IsTheft(q)) q.Progress = g.HeldFor(q) != null ? 1 : 0;
        }

        // 冒險者與同伴打倒的，同一種就算
        public override bool CountsKill(Quest q, GameObject dead) => !IsTheft(q) && q.Target == dead.Blueprint;

        // 跑進來的被村民打倒、或流血死掉：一樣算處理掉了，不然任務做不完
        public override bool CountsDeath(Quest q, GameObject dead) => !IsTheft(q) && dead.Tags.GetValueOrDefault(IntruderTag) == q.Id.ToString();

        public override GameObject? HandIn(GameState g, Quest q, int count)
        {
            if (IsTheft(q)) g.Bag.Objects.RemoveAll(o => IsQuestItem(o, q));
            return null;
        }

        public override (string Foe, string Place, string Thing) Deed(Quest q) => IsTheft(q) ? ("", "", q.TargetName) : (q.TargetName, "", "");

        // ---- 說話 ----

        public override string Favor(Quest q) => IsTheft(q) ? $"找回{q.TargetName}" : $"打倒{q.TargetName}";

        public override string Ask(Conversation c, Quest q) => IsTheft(q)
            ? c.Line(!IsAgain(c.Game, q) ? "quest.fetch" : c.Game.QuestBefore(q)!.GiverId == q.GiverId ? "quest.fetch.again" : "quest.fetch.again.other",
                ("thing", q.TargetName), ("place", q.Place), ("count", CountWord(q.Thieves)), ("name", c.Game.QuestBefore(q)?.Giver ?? ""))
            : IsAgain(c.Game, q) ? c.Line("quest.scout.again", ("place", q.Place), ("count", CountWord(q.Need))) : c.Line($"quest.{q.Word}", ("place", q.Place), ("foe", q.TargetName), ("count", CountWord(q.Need)));

        // 附近還沒清掉的哥布林巢穴
        private static Lair? Nest(GameState g) => g.LairsAround(g.Town).FirstOrDefault(l => l.Owner == Goblin && !g.IsCleared(l));

        public override string Done(Conversation c, Quest q) => IsAgain(c.Game, q) && (IsTheft(q) || Nest(c.Game) != null) ? $"done.{q.Word}.again" : base.Done(c, q);

        public override (string You, string Answer) Why(Conversation c, Quest q) => IsAgain(c.Game, q) && Nest(c.Game) is { } nest ? ("you.again", c.Line("again.why", ("way", c.Way(nest.WX, nest.WY)))) : IsTheft(q) ? ("you.matter", c.Line($"matter.{q.TargetName}")) : ("you.harm", c.Line("harm"));
        public override string Foe(GameState g, Quest q) => IsTheft(q) ? Goblin : q.Target;

        public override string Progress(Conversation c, Quest q) => IsTheft(q) ? c.Line("progress.fetch", ("thing", q.TargetName))
            : q.Progress == 0 ? c.Line("progress.slay.none", ("foe", q.TargetName)) : c.Line("progress.slay.some", ("count", q.Progress.ToString()));
    }
}
