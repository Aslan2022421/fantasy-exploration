namespace FantasyExploration.Engine;

// 在隘口與大河渡口上蓋要地與要塞，照舊版 v0.1.7 的 findForts：路上夾在山之間的地方，大路的先、夾得長的先。
// 每蓋一座就拿掉一座沒接路、最不適合住人的一般聚落，總數不變。哪一座是大的由 Settlements 抽
public sealed class Strongholds
{
    // 兩座至少隔幾格世界地圖：舊版 PASS.spacing 是 4 區，一格是 3 區，進位成 2 格
    public const int Spacing = 2;

    // 沒蓋成的原因
    public enum Reason { Settled, Terrain, Close, Full, NoSpare }

    public Roads Roads { get; }
    public Passages Passages { get; }

    // 全部的聚落（正中央那一區），開局的在第一個；Built 是其中蓋在隘口與渡口上的
    public IReadOnlyList<(int x, int y)> Villages { get; }
    public IReadOnlySet<(int x, int y)> Built { get; }

    // 大的與中的名額
    public (int Large, int Medium) Slots { get; }

    // 有隘口或渡口卻沒蓋成的，一處一個原因（中間那一格的）
    public IReadOnlyList<Reason> Skipped { get; }

    // homes 是先放好的一般聚落，roads 是照它們連的路，allowed 是世界地圖那一格能不能放聚落
    public Strongholds(Terrains terrains, Nations nations, IReadOnlyList<(int x, int y)> homes, Roads roads, Func<(int x, int y), bool> allowed, Random rng)
    {
        (Roads, Passages, Slots) = (roads, new Passages(terrains.Land, roads.OnMap), Settlements.SlotsFor(homes.Count, rng));
        var (cells, skipped) = (new List<(int x, int y)>(), new List<Reason>());
        var score = SettlementSites.Scores(terrains.Land);
        // 沒接路的拿掉，路網不會多出斷頭路
        var spare = new Queue<(int x, int y)>(homes.Skip(1).Where(v => !roads.HasRoad(v.x, v.y)).OrderBy(v => score[v.x / ZoneManager.ZonesPerCell, v.y / ZoneManager.ZonesPerCell]).ThenBy(v => v));
        var left = homes.ToList();

        // 大的各在不同的國家，所以大的名額也受國家數限制
        bool Fits((int x, int y) p) => cells.Count + 1 <= Slots.Medium + Math.Min(Slots.Large, cells.Append(p).Select(c => nations.At(c.x, c.y).Id).Distinct().Count());
        Reason? WhyNot((int x, int y) p) => left.Contains(ZoneManager.CenterOf(p)) ? Reason.Settled
            : !allowed(p) ? Reason.Terrain
            : cells.Any(c => Math.Max(Math.Abs(c.x - p.x), Math.Abs(c.y - p.y)) < Spacing) ? Reason.Close
            : !Fits(p) ? Reason.Full
            : spare.Count == 0 ? Reason.NoSpare : null;

        foreach (var spot in Ruins.Shuffled(Passages.Spots, rng).OrderByDescending(s => s.Cells.Any(OnWide)).ThenByDescending(s => s.Length))
        {
            var middle = spot.Cells.Count / 2;
            var tries = spot.Cells.Select((c, i) => (At: c, Off: Math.Abs(i - middle))).OrderBy(c => c.Off).Select(c => (c.At, Why: WhyNot(c.At))).ToList();
            if (tries.All(t => t.Why != null))
            {
                skipped.Add(tries[0].Why!.Value);
                continue;
            }
            var cell = tries.First(t => t.Why == null).At;
            cells.Add(cell);
            left.Remove(spare.Dequeue());
            roads.JoinCenter(ZoneManager.CenterOf(cell));
        }
        Built = cells.Select(ZoneManager.CenterOf).ToHashSet();
        Villages = left.Concat(cells.Select(ZoneManager.CenterOf)).ToList();
        Skipped = skipped;
    }

    private bool OnWide((int x, int y) cell)
    {
        var (x, y) = ZoneManager.CenterOf(cell);
        return Enumerable.Range(0, 9).Any(i => Roads.IsWide(x + i % 3 - 1, y + i / 3 - 1));
    }
}
