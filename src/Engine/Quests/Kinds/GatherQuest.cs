namespace FantasyExploration.Engine;

// 託採藥、採礦（使用者定）：這裡不產的去找回來，交的是背包裡一般的東西，交越多拿越多。
// 最少與最多幾份照舊版 v37 的份數範圍；每一份照原價給錢，另外每份多 1 點經驗（也是 v37），再加上一般的任務報酬
public sealed partial class GameState
{
    public const int HerbsMost = 10, OreMost = 6, GatherXpEach = 1;

    public static bool IsOre(string blueprint) => GameObjectFactory.Template(blueprint)!.Category == "礦石";

    // 背包裡交得出幾份；important 是連標成重要的也算
    public int GatheredFor(Quest q, bool important) => Bag.Objects.Where(o => o.Blueprint == q.Item && (important || !o.IsImportant)).Sum(o => o.Count);

    // 交幾份拿多少
    public static int GatherPay(Quest q, int count) => (int)Math.Round(GameObjectFactory.Template(q.Item)!.ValueEach * count);
    public static int GatherXp(int count) => QuestXp + GatherXpEach * count;

    private sealed class GatherQuest : QuestType
    {
        public override QuestKind Kind => QuestKind.Gather;
        public override bool IsErrand => true;
        public override bool CountsUp(Quest q) => true;

        // 離村子幾格世界地圖以內採得到才託（Landmarks.Most 是 18 區）
        private const int Cells = Landmarks.Most / ZoneManager.ZonesPerCell;

        // 每種地形採得到的藥草與礦石
        private static IEnumerable<string> GatheredIn(string land)
        {
            var plant = Terrains.Tag(land, "Plant");
            var herbs = plant.Length > 0 ? new[] { GameObjectFactory.Template(plant)!.GetPart<Harvestable>()!.Product } : Array.Empty<string>();
            return herbs.Concat(OreBuilder.OnSurface(land).Keys).Where(b => GameObjectFactory.Template(b)!.Category is "草藥" or "礦石");
        }

        // 那個聚落長不長得出、產不產這一種
        public static bool GrowsAt(ZoneManager world, int x, int y, string blueprint) =>
            GatheredIn(world.TerrainAt(x, y)).Contains(blueprint) || VillageTrades.ProductHere(world, x, y) == blueprint;

        // 藥師拿去做藥，隔天託你送（SalveQuest）；還沒好也先占著名額
        public override void Finished(GameState g, Quest q, int count)
        {
            if (!q.StoodIn && SalveQuest.Brew(g, q, count) is { } next) g.Offers.Add(next);
        }

        public override Quest? Make(GameState g, Random r)
        {
            const int size = ZoneManager.ZonesPerCell;
            var (world, town) = (g.World, g.Town);
            var here = GatheredIn(world.TerrainAt(town.WX, town.WY)).Append(VillageTrades.ProductHere(world, town.WX, town.WY)).ToHashSet();
            // 每一種最近在哪裡，由近到遠找
            var found = new Dictionary<string, (int x, int y)>();
            foreach (var (x, y) in (from dx in Enumerable.Range(-Cells, 2 * Cells + 1) from dy in Enumerable.Range(-Cells, 2 * Cells + 1)
                let at = (x: town.WX + dx * size, y: town.WY + dy * size)
                where ZoneManager.Exists(at.x, at.y, Zone.SurfaceZ) && world.CanReach(at.x, at.y)
                orderby Math.Max(Math.Abs(dx), Math.Abs(dy)), Math.Abs(dx) + Math.Abs(dy), dx, dy select at))
                foreach (var b in GatheredIn(world.TerrainAt(x, y)))
                    if (!here.Contains(b) && !found.ContainsKey(b) && (!IsOre(b) || HasOre(world, x, y, b))) found[b] = (x, y);
            if (found.Count == 0) return null;
            var (want, source) = found.OrderBy(f => f.Key, StringComparer.Ordinal).ElementAt(r.Next(found.Count));
            var (ore, name) = (IsOre(want), GameObjectFactory.NameOf(want));
            var q = new Quest
            {
                Kind = Kind, Item = want, TargetName = name, Need = ore ? OreLeast : HerbsLeast, Most = ore ? OreMost : HerbsMost,
                Place = $"{Compass(source.x - town.WX, source.y - town.WY)}邊的{GameObjectFactory.NameOf(world.TerrainAt(source.x, source.y))}", Title = $"找{name}回來",
                Source = ZoneManager.MakeId(source.x, source.y, Zone.SurfaceZ),
            };
            q.Text = $"{g.TownWord}缺{name}。{q.Place}{(ore ? "挖" : "採")}得到，帶 {q.Need}～{q.Most} {UnitOf(q)}回來，交越多拿越多。";
            return q;
        }

        // 還沒接以前，說好的那裡挖光了就收回；已經接的照樣能交
        public override bool StillNeeded(GameState g, Quest q)
        {
            if (!IsOre(q.Item) || q.Source == "") return true;
            var (x, y) = ZoneOf(q.Source);
            return HasOre(g.World, x, y, q.Item);
        }

        // 這一格世界地圖（中間那一區是 (x, y)）的地表，或從那裡下得去的地底，有沒有那種礦岩
        private static bool HasOre(ZoneManager world, int x, int y, string ore) => (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select (x: x + dx, y: y + dy)).ToList() is var around
            && (around.Any(p => world.HoldsOre(p.x, p.y, ore)) || around.Any(p => world.HoldsOreBelow(p.x, p.y, ore)));

        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => Keeper(folk, IsOre(q.Item) ? "Blacksmith" : "Apothecary");

        private static string UnitOf(Quest q) => IsOre(q.Item) ? "顆" : "份";

        // 本來就帶著的也算
        public override void Accepted(GameState g, Quest q) => g.CheckQuestItems();
        public override void Recount(GameState g, Quest q) => q.Progress = Math.Min(q.Need, g.GatheredFor(q, important: true));

        public override string StatusOf(GameState g, Quest q) => q.Ready ? $"可以回報，有 {g.GatheredFor(q, important: true)} {UnitOf(q)}" : q.Status;

        public override void MakeReady(GameState g, Quest q)
        {
            if (q.Need - g.GatheredFor(q, important: true) is > 0 and var missing) g.TestGive(q.Item, missing);
            g.CheckQuestItems();
        }

        public override bool CanGiveUp(GameState g, Quest q) => true;

        // ---- 交 ----

        public override bool CanTurnIn(GameState g, Quest q) => q.Ready && g.GatheredFor(q, important: true) >= q.Need;
        public override int Amount(GameState g, Quest q, int count) => Math.Clamp(count, q.Need, Math.Min(q.Most, g.GatheredFor(q, important: true)));
        public override int Xp(int count) => GatherXp(count);

        // 從背包拿 count 份交出去，標成重要的最後才拿
        public override GameObject HandIn(GameState g, Quest q, int count)
        {
            var left = count;
            foreach (var o in g.Bag.Objects.Where(o => o.Blueprint == q.Item).OrderBy(o => o.IsImportant).ToList())
            {
                if (left <= 0) break;
                var part = o.Split(Math.Min(left, o.Count));
                if (part == o) g.Bag.Objects.Remove(o);
                left -= part.Count;
            }
            var pay = GameObjectFactory.Create("Coin", g.rng);
            pay.GetPart<Stacker>()!.Count = GatherPay(q, count);
            return pay;
        }

        // ---- 說話 ----

        public override string Favor(Quest q) => $"找{q.TargetName}";
        public override string Ask(Conversation c, Quest q) => c.Line(c.Suited("quest.gather"), ("thing", q.TargetName), ("place", q.Place));
        public override (string You, string Answer) Why(Conversation c, Quest q) => ("you.gather.why", c.Line("gather.why", ("least", AmountText(q, q.Need)), ("most", AmountText(q, q.Most))));
        public override string Progress(Conversation c, Quest q) => c.Line(q.Progress == 0 ? "progress.gather.none" : "progress.gather.some", ("thing", q.TargetName));
        public override TalkOption Report(Conversation c, Quest q) => Conversation.Topic("you.done.gather", () => AskHowMany(c, q), ("thing", q.TargetName));

        // 交幾份，每一列寫拿多少；要動到標成重要的先問
        private static void AskHowMany(Conversation c, Quest q)
        {
            var (plain, all) = (c.Game.GatheredFor(q, important: false), c.Game.GatheredFor(q, important: true));
            var rows = Enumerable.Range(q.Need, Math.Max(0, Math.Min(q.Most, all) - q.Need + 1)).Select(n =>
            {
                var label = $"交 {n} {UnitOf(q)}：{GatherPay(q, n)} 枚錢幣、{GatherXp(n)} 點經驗";
                var hand = new TalkOption(label, TalkAct.Reward, () => c.Finish(q, c.Line("done.gather.all") + (SalveQuest.Brew(c.Game, q, n) != null ? c.Line("gather.brew") : ""), n));
                return n <= plain ? hand : new TalkOption(label + "（有標成重要的）", TalkAct.Say, () =>
                    c.Show($"裡面有 {n - plain} {UnitOf(q)}{q.TargetName}標成重要。真的要交出去嗎？", new List<TalkOption> { hand with { Label = "交出去" }, new("換一個數量", TalkAct.Say, () => AskHowMany(c, q)) }));
            }).ToList();
            rows.Add(Conversation.Topic("you.gather.later", () => c.Say(c.Line("gather.later"))));
            c.Show(c.Line("done.gather"), rows);
        }

        // 「五份」「三顆」
        private static string AmountText(Quest q, int count) => count switch { 3 => "三", 5 => "五", 6 => "六", 10 => "十", _ => count.ToString() } + UnitOf(q);
    }
}
