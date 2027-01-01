using System.Diagnostics;
using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 礦岩：每種地形的地表與地底各幾塊、哪一種，出入口通不通，隨便敲要幾塊才碰到礦；每種岩石要敲幾下；地底生成一區要多久
internal static class OreReport
{
    // 量幾個洞穴；前面幾個是暖身，不算
    private const int Timed = 300, Warm = 60;

    // 每種地形地表、地底各看幾區
    private const int Zones = 60;

    public static void Print(int seed)
    {
        var worlds = Enumerable.Range(seed, 3).Select(s => new ZoneManager(s)).ToList();
        var lands = new[] { "WorldCanyon", "WorldHills", "WorldMountains", "WorldCraters", "WorldCrystalLand", "WorldTaiga", "WorldTundra", "WorldGrassland", "WorldDesert", "WorldJungle" };
        foreach (var land in lands)
        {
            var rng = new Random(seed);
            var at = worlds.SelectMany(zm => (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where zm.TerrainAt(x, y) == land && zm.CanReach(x, y) && zm.SettlementAt(x, y) == null && zm.Ruins.At(x, y) == null select (zm, x, y)).ToList()
                .OrderBy(_ => rng.Next()).Take(Zones / worlds.Count)).ToList();
            Console.WriteLine($"{GameObjectFactory.NameOf(land)}：");
            Show("地表", at.Select(p => p.zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList());
            var below = at.Select(p => (p.zm, p.x, p.y, Cave: p.zm.GetZone(p.x, p.y, Zone.SurfaceZ + 1))).ToList();
            Show("地底", below.Select(p => p.Cave).ToList());
            var cut = below.Count(p =>
            {
                var openings = p.zm.CaveOpenings(p.x, p.y, Zone.SurfaceZ + 1);
                var reach = ZoneBuilder.Reachable(p.Cave, openings[0].x, openings[0].y);
                return openings.Any(o => !reach[o.x, o.y]);
            });
            if (cut > 0) Console.WriteLine($"　出入口不通的 {cut} 區");
        }
    }

    private static void Show(string where, List<Zone> zones)
    {
        if (zones.Count == 0) return;
        var rocks = zones.Select(z => z.AllObjects().Select(o => o.GetPart<OreRock>()).OfType<OreRock>().ToList()).ToList();
        var some = rocks.Where(r => r.Count > 0).ToList();
        var walls = zones.Average(z => z.AllObjects().Count(o => o.HasTag("Wall")));
        // 貼著空地、不用先挖別的就敲得到的
        bool Open(Zone z, GameObject o) => GameState.Neighbors(o.X, o.Y).Any(n => !z.ObjectsAt(n.x, n.y).Any(w => w.HasTag("Wall")));
        Console.WriteLine($"　{where} {zones.Count} 區：{100.0 * some.Count / zones.Count:0}% 有，有的平均 {(some.Count == 0 ? 0 : some.Average(r => r.Count)):0.0} 塊（最少 {some.Select(r => r.Count).DefaultIfEmpty().Min()}、最多 {some.Select(r => r.Count).DefaultIfEmpty().Max()}），岩石 {walls:0} 格，"
            + $"貼著空地的礦岩平均 {zones.Average(z => z.AllObjects().Count(o => o.HasPart<OreRock>() && Open(z, o))):0.0} 塊");
        // 看不出哪一塊有礦：只看岩石有顏色的區，隨便挑貼著空地的岩石敲，平均要敲幾塊才碰到第一塊
        var rng = new Random(1);
        var tries = new List<int>();
        foreach (var z in zones.Where(z => z.RockColor != null))
        {
            var face = z.AllObjects().Where(o => o.HasTag(Render.RockTag) && Open(z, o)).ToList();
            if (!face.Any(o => o.HasPart<OreRock>())) { tries.Add(int.MaxValue); continue; }
            for (var i = 0; i < 20; i++) tries.Add(face.OrderBy(_ => rng.Next()).TakeWhile(o => !o.HasPart<OreRock>()).Count() + 1);
        }
        if (tries.Count > 0)
        {
            tries.Sort();
            Console.WriteLine($"　　岩石有顏色的 {zones.Count(z => z.RockColor != null)} 區，其中 {tries.Count(t => t == int.MaxValue)} 區貼著空地的都沒有礦；隨便敲，碰到第一塊要敲：一半的時候 {tries[tries.Count / 2]} 塊以內，九成 {tries[tries.Count * 9 / 10]} 塊以內");
        }
        Console.WriteLine("　　" + string.Join("、", rocks.SelectMany((r, i) => r.GroupBy(o => o.Ore).Select(g => (g.Key, Count: g.Count()))).GroupBy(g => g.Key).OrderByDescending(g => g.Sum(k => k.Count))
            .Select(g => $"{GameObjectFactory.NameOf(g.Key)} {100.0 * g.Count() / zones.Count:0}% 的區、一處 {g.Average(k => k.Count):0.0} 塊")));
    }

    // 剛開局的冒險者拿鎬：打穿一塊要幾回合，挖到 3 塊礦要幾回合（礦岩一塊接一塊排著，走過去也算）
    public static void Dig(int seed)
    {
        foreach (var rock in CaveShapes.Rocks)
        {
            var (hits, turns) = (new List<int>(), new List<long>());
            var g = new GameState(seed, openField: true);
            g.Body.Equipped.Clear();
            g.Equip(g.Bag.Add(GameObjectFactory.Create("Pickaxe")), Body.Slots.Single(s => s.Id == "RightHand"));
            foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
            for (var run = 0; run < 150; run++)
            {
                foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
                g.Bag.Objects.RemoveAll(o => o.Blueprint == "TinOre");
                g.Zone.TryMove(g.Player, 20, 12);
                for (var i = 0; i < 4; i++) OreBuilder.Put(g.Zone, "TinOre", rock, 21 + 3 * i, 11, new Random(run * 10 + i));
                // 只留中間那一排，補滿成一條
                foreach (var o in g.Zone.AllObjects().Where(o => o.HasPart<OreRock>() && o.Y != 12).ToList()) g.Zone.Remove(o);
                var start = g.TurnsSurvived;
                for (var i = 0; i < 400 && g.Bag.Objects.Where(o => o.Blueprint == "TinOre").Sum(o => o.Count) < 3; i++)
                {
                    var front = g.Zone.ObjectsAt(g.Player.X + 1, 12).FirstOrDefault(o => o.HasPart<OreRock>());
                    var before = g.TurnsSurvived;
                    if (front == null) { g.PlayerStep(1, 0); continue; }
                    var n = 0;
                    while (!front.IsDead && g.Bag.Objects.Where(o => o.Blueprint == "TinOre").Sum(o => o.Count) < 3) { g.PlayerStep(1, 0); n++; }
                    if (front.IsDead) hits.Add(n);
                }
                turns.Add(g.TurnsSurvived - start);
            }
            Console.WriteLine($"{GameObjectFactory.NameOf(rock)}：打穿一塊平均 {hits.Average():0.0} 下（{hits.Min()}～{hits.Max()}），挖到 3 塊平均 {turns.Average():0.0} 回合（{turns.Min()}～{turns.Max()}）");
        }
    }

    public static void Time(int seed)
    {
        var (zm, rng) = (new ZoneManager(seed), new Random(seed));
        var spent = new List<double>();
        while (spent.Count < Warm + Timed)
        {
            var (x, y, z) = (rng.Next(ZoneManager.WorldWidth), rng.Next(ZoneManager.WorldHeight), rng.Next(Zone.SurfaceZ + 1, Zone.SurfaceZ + 9));
            if (!zm.CanReach(x, y) || zm.RuinLevel(x, y, z) != null) continue;
            var watch = Stopwatch.StartNew();
            zm.GetZone(x, y, z);
            spent.Add(watch.Elapsed.TotalMilliseconds);
        }
        var sorted = spent.Skip(Warm).Order().ToList();
        Console.WriteLine($"地底生成 {Timed} 區：中位數 {sorted[Timed / 2]:0.00} 毫秒，平均 {sorted.Average():0.00} 毫秒，九成在 {sorted[Timed * 9 / 10]:0.00} 毫秒內");
    }
}
