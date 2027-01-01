using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 村民在做什麼：幾個開局村，冒險者站著不動過一天。白天（6:30～18:15）多少時間在走、為了什麼走、斜走占多少，只算一般村民，守著店的與村長不算；
// 傍晚（18:15～22:00）村裡的人在哪裡，全部都算
internal static class FolkReport
{
    private sealed class Tally
    {
        public long Turns, Diagonal, Steps;
        public readonly SortedDictionary<string, long> Walking = new(), Standing = new(), Evening = new();
        public static void Add(SortedDictionary<string, long> to, string key, long by = 1) => to[key] = to.GetValueOrDefault(key) + by;
    }

    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.HasPart<Talker>() && !o.IsDead && !o.IsCompanion).ToList();

    private static bool Indoors(Zone z, int x, int y) => z.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");

    private static string Why(Brain b) => b.WanderX >= 0 || b.StrollSteps > 0 ? "隨機走" : b.Errand != "" ? b.Errand : "";

    private static Tally Day(int seed)
    {
        var (g, t) = (new GameState(seed), new Tally());
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        while (g.Now.IsDay)
        {
            var before = Folk(g).Where(o => o.GetPart<Brain>()!.Wanders).Select(o => (o, o.X, o.Y, Why: Why(o.GetPart<Brain>()!))).ToList();
            g.Wait();
            foreach (var (o, x, y, why) in before)
            {
                t.Turns++;
                if (o.Zone != g.Zone || (o.X, o.Y) == (x, y))
                {
                    Tally.Add(t.Standing, o.GetEffect<WorkingEffect>() != null ? "工作" : o.GetEffect<SittingEffect>()?.Seat is { } seat ? seat.Blueprint == "TavernChair" ? "坐旅店" : "坐椅子"
                        : o.HasEffect<AsleepEffect>() ? "睡覺" : Indoors(g.Zone, o.X, o.Y) ? "站在屋裡" : "站在屋外");
                    continue;
                }
                t.Steps++;
                if (o.X != x && o.Y != y) t.Diagonal++;
                var now = why != "" ? why : Why(o.GetPart<Brain>()!);
                Tally.Add(t.Walking, now == "" ? "回原位" : now);
            }
        }
        while (g.Now.TurnOfDay is > 300 and < GameState.Bedtime)
        {
            g.Wait();
            foreach (var o in Folk(g))
                Tally.Add(t.Evening, !Indoors(g.Zone, o.X, o.Y) ? "屋外" : VillagePlan.Of(g.World, g.Zone.WX, g.Zone.WY).HouseAt(o.X, o.Y)?.Use switch
                {
                    VillageBuilder.Innkeeper => "旅店", "" or null => "住家", _ => "別的房子",
                });
        }
        return t;
    }

    public static void Print(int first, int count)
    {
        var days = Enumerable.Range(first, count).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(Day).ToList();
        string Share(IEnumerable<KeyValuePair<string, long>> of, double all) => string.Join("、", of.GroupBy(k => k.Key).Select(k => (k.Key, Sum: k.Sum(v => v.Value))).OrderByDescending(k => k.Sum).Select(k => $"{k.Key} {k.Sum * 100 / all:0.0}%"));
        for (var i = 0; i < days.Count; i++)
        {
            var t = days[i];
            Console.WriteLine($"種子 {first + i}：白天在走 {t.Steps * 100.0 / t.Turns:0.0}%，其中隨機走 {t.Walking.GetValueOrDefault("隨機走") * 100.0 / t.Turns:0.0}%，斜走占步數 {t.Diagonal * 100.0 / Math.Max(1, t.Steps):0}%");
        }
        double turns = days.Sum(t => t.Turns), evening = days.Sum(t => t.Evening.Values.Sum());
        Console.WriteLine($"合計：白天在走 {days.Sum(t => t.Steps) * 100 / turns:0.0}%（{Share(days.SelectMany(t => t.Walking), turns)}）");
        Console.WriteLine($"　沒在走：{Share(days.SelectMany(t => t.Standing), turns)}");
        Console.WriteLine($"　傍晚：{Share(days.SelectMany(t => t.Evening), evening)}");
    }
}
