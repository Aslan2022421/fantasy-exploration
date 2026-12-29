using System.Text.Json;
using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 把幾個世界的地形、聚落、道路、國界、據點寫成 JSON，給畫地圖的腳本用
internal static class SiteMap
{
    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight, Side = ZoneManager.ZonesPerCell;

    public static void Write(string file, IEnumerable<int> seeds) => File.WriteAllText(file, JsonSerializer.Serialize(seeds.Select(seed =>
    {
        var zm = new ZoneManager(seed);
        T[][] Grid<T>(Func<int, int, T> of) => Enumerable.Range(0, H).Select(y => Enumerable.Range(0, W).Select(x => of(x, y)).ToArray()).ToArray();
        return new
        {
            seed, shape = LandReport.Names.First(n => n.Key == zm.Terrains.Land.Shape).Value,
            land = Grid((x, y) => zm.Terrains.At(x, y)),
            big = Grid((x, y) => zm.Terrains.Land.IsBigRiver(x, y)),
            nation = Grid((x, y) => zm.Terrains.Land.IsLand(x, y) ? zm.Nations.At(x, y).Id : -1),
            road = Grid((x, y) => (int)zm.Roads.OnMap(x, y)),
            towns = zm.Villages.Select((v, i) => new { x = v.x / Side, y = v.y / Side, kind = i == 0 ? "開局村" : zm.KindName(v.x, v.y) }),
            lairs = zm.Lairs.All.Select(l => new[] { l.WX / (double)Side, l.WY / (double)Side }),
            passes = zm.Passages.Passes.Select(p => new[] { p.x, p.y }), fords = zm.Passages.Fords.Select(p => new[] { p.x, p.y }),
        };
    })));
}
