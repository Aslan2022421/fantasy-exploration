namespace FantasyExploration.Engine;

public enum Sky { Clear, Rain, Snow }

// 哪天、哪裡下雨下雪（規格見 design/plan/world.md「雨雪」）。世界地圖每一格每天抽一次，抽到就從那天的某一刻起下幾個小時，可能下過半夜。
// 由世界種子、位置、日期算出來，不存檔。機率寫在地形的標籤 Rain、Snow（幾天裡有一天）；
// 沒寫的地形（河、湖、海、廢墟這類）照最近的、有寫的那一格
public sealed class Weather
{
    // 一次下 6～12 小時（估的，沒有出處）
    public const int LeastTurns = 6 * Calendar.TurnsPerHour, MostTurns = 12 * Calendar.TurnsPerHour;

    // 下雪時看得清幾格，跟夜裡拿火把一樣
    public const int SnowSight = 4;

    // 新的一局有沒有天氣；測試關掉，要測天氣的自己開（GameState.UseWeather）
    public static bool OnByDefault { get; set; } = true;

    private const int Salt = 126;

    private readonly ZoneManager world;
    private readonly (Sky Kind, int OneIn)[,] lands = new (Sky, int)[ZoneManager.MapWidth, ZoneManager.MapHeight];

    public Weather(ZoneManager world)
    {
        this.world = world;
        var queue = new Queue<(int x, int y)>();
        foreach (var (x, y) in Geography.Cells)
        {
            var land = world.Terrains.At(x, y);
            var (rain, snow) = (Terrains.Number(land, "Rain"), Terrains.Number(land, "Snow"));
            if (rain == 0 && snow == 0) continue;
            lands[x, y] = snow > 0 ? (Sky.Snow, snow) : (Sky.Rain, rain);
            queue.Enqueue((x, y));
        }
        while (queue.TryDequeue(out var at))
            foreach (var n in Geography.Beside(at))
                if (lands[n.x, n.y].OneIn == 0)
                {
                    lands[n.x, n.y] = lands[at.x, at.y];
                    queue.Enqueue(n);
                }
    }

    // 世界地圖第 (x, y) 格下的是雨還是雪、幾天裡有一天會下
    public (Sky Kind, int OneIn) LandAt(int x, int y) => lands[x, y];

    // 那一刻（Calendar.Ticks）的天氣。昨天開始下的可能還沒停
    public Sky At(int x, int y, long ticks)
    {
        var day = ticks / Calendar.TurnsPerDay;
        return During(day) || During(day - 1) ? lands[x, y].Kind : Sky.Clear;

        bool During(long d) => SpellOn(x, y, d) is { } spell && ticks >= spell.From && ticks < spell.To;
    }

    // 第 day 天開始下的那一場，從哪一刻到哪一刻；那天沒下是 null
    public (long From, long To)? SpellOn(int x, int y, long day)
    {
        var rng = new Random(Geography.Seed(world.ZoneSeed(x, y, 0, Salt), (int)day));
        if (rng.Next(lands[x, y].OneIn) != 0) return null;
        var from = day * Calendar.TurnsPerDay + rng.Next(Calendar.TurnsPerDay);
        return (from, from + rng.Next(LeastTurns, MostTurns + 1));
    }
}
