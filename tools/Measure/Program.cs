using System.Diagnostics;
using FantasyExploration.Engine;
using FantasyExploration.Tools;

// 量世界生成：一個行程只看一個世界。用法：dotnet run --project tools/Measure -c Release -- <種子>
// 後面加「地圖」印出路網，加「隻數」量據點總隻數的分布，加「遺跡」只量遺跡，加「史事」印出每一段，加「分布」看 100 個世界的遺跡，加「走訪」把 30 個世界的遺跡都走到最底層，加「種族」只看種族與國家的分布，加「卡」只看各國各村抽到什麼，加「村莊」只看 6 個世界的村莊格局（再加「多」看 20 個，加「畫」用字畫出前 4 座），加「村民」看 4 個開局村的人白天多少時間在走、傍晚在哪裡（再加「多」看 12 個），加「市集」只看市集，加「聚落」只看 25 個世界的聚落大小（再加「多」看 100 個，加「畫」用字畫出大中小各一座），加「地理」只看 60 個世界的海陸、山脈、河、湖（再加「多」看 1000 個；加「圖」、最後接資料夾，每種形狀各畫 3 個種子），加「地形」看 60 個世界的開局村、難度的圈與各種地形（加「圖」、最後接資料夾，每種形狀各畫 2 個種子），加「選址」看 100 個世界的聚落、路、隘口與渡口、國界、據點合不合地形（再加「多」看 1000 個；加「圖」、最後接檔名，把 6 個世界寫成 JSON；加「逐區」走 20 個世界的要地與要塞，看路接不接得進廣場），加「冷地」看 40 個世界的針葉林、凍原、冰原與旁邊的山地一區有什麼
var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root != null && !File.Exists(Path.Combine(root.FullName, "FantasyExploration.sln"))) root = root.Parent;
var data = Path.Combine(root!.FullName, "data");
GameObjectFactory.LoadDirectory(Path.Combine(data, "blueprints"));
Factions.LoadDirectory(Path.Combine(data, "factions"));
Races.LoadDirectory(Path.Combine(data, "races"));
Names.LoadDirectory(Path.Combine(data, "names"));
Speech.LoadDirectory(Path.Combine(data, "dialogue"));
Liquid.LoadDirectory(Path.Combine(data, "liquids"));
Populations.LoadDirectory(Path.Combine(data, "populations"));
WorldCards.LoadDirectory(Path.Combine(data, "world"));
Recipes.LoadDirectory(Path.Combine(data, "recipes"));
var seed = args.Length > 0 ? int.Parse(args[0]) : 1;
if (args.Contains("卡"))
{
    CardReport.Print(seed);
    CardReport.PrintMany(100);
    return;
}
if (args.Contains("村莊"))
{
    if (args.Contains("畫")) VillageLayoutReport.Draw(seed, 4);
    else VillageLayoutReport.Print(args.Contains("多") ? 20 : 6);
    return;
}
if (args.Contains("礦岩"))
{
    if (args.Contains("速度")) OreReport.Time(seed);
    else if (args.Contains("敲")) OreReport.Dig(seed);
    else OreReport.Print(seed);
    return;
}
if (args.Contains("村民"))
{
    FolkReport.Print(seed, args.Contains("多") ? 12 : 4);
    return;
}
if (args.Contains("市集"))
{
    MarketReport.Print(seed, args.Contains("地圖"));
    return;
}
if (args.Contains("聚落"))
{
    if (args.Contains("畫")) SettlementReport.Draw(seed);
    else SettlementReport.Print(seed, args.Contains("多") ? 100 : 25);
    return;
}
if (args.Contains("地理"))
{
    if (args.Contains("圖")) LandReport.Draw(seed, args[^1], 3);
    else LandReport.Print(seed, args.Contains("多") ? 1000 : 60);
    return;
}
if (args.Contains("地形"))
{
    if (args.Contains("圖")) TerrainReport.Draw(seed, args[^1], 2);
    else TerrainReport.Print(seed, args.Contains("多") ? 1000 : 60);
    return;
}
if (args.Contains("選址"))
{
    if (args.Contains("圖")) SiteMap.Write(args[^1], new[] { 1, 2, 4, 5, 19, 20 });
    else if (args.Contains("逐區")) RoadReport.Strongholds(seed, 20);
    else SiteReport.Print(seed, args.Contains("多") ? 1000 : 100);
    return;
}
if (args.Contains("冷地"))
{
    WildsReport.Print(seed, 40, new[] { "WorldTaiga", "WorldTundra", "WorldIceField", Terrains.ColdMountains });
    return;
}
if (args.Contains("種族"))
{
    RaceReport.Print(seed);
    RaceReport.PrintMany(100);
    return;
}

// 建新世界要多久：開新的一局再打開世界地圖。第一次含程式暖身，後面取中位數
double NewWorld(int s)
{
    var watch = Stopwatch.StartNew();
    var g = new GameState(s);
    g.RefreshWorldMap();
    return watch.Elapsed.TotalMilliseconds;
}
var first = NewWorld(seed);
var later = Enumerable.Range(1, 7).Select(i => NewWorld(seed + i * 1000)).Order().ToList();
Console.WriteLine($"種子 {seed}　建新世界：第一次 {first:0} 毫秒，暖身後中位數 {later[3]:0} 毫秒");

var watch = Stopwatch.StartNew();
var world = new ZoneManager(seed);
if (!args.Contains("遺跡"))
{
    RoadReport.Print(world);
    LairReport.Print(world);
}
RuinReport.Print(world, args.Contains("史事"));
VillageReport.Print(world);
if (args.Contains("分布")) RuinReport.PrintMany(100);
if (args.Contains("走訪")) RuinReport.PrintWalks(30);
if (args.Contains("隻數")) LairReport.PrintTotals();
if (args.Contains("地圖"))
    for (var y = 0; y < ZoneManager.MapHeight; y++)
        Console.WriteLine(string.Concat(Enumerable.Range(0, ZoneManager.MapWidth).Select(x => world.Villages.Any(v => (v.x / 3, v.y / 3) == (x, y)) ? "O" : Roads.Glyph(world.Roads.OnMap(x, y)))));
Console.WriteLine($"量測花了 {watch.Elapsed.TotalSeconds:0} 秒");
