using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 測試用：從專案的 data/blueprints 讀藍圖（往上找到方案檔所在的資料夾）
internal static class TestData
{
    // 這個聚落第一件有人要託的事；wanted 是只找這一種
    public static Quest? OfferQuest(this GameState g, Func<Quest, bool>? wanted = null) => g.OffersHere.FirstOrDefault(q => wanted == null || wanted(q));

    // 沒有事、或是要先拿東西的跑腿（ErrandTests 另外測），就自己做一個打倒狼的
    public static Quest AnyQuest(GameState g)
    {
        if (g.OfferQuest(q => q.Kind <= QuestKind.Site) is not { } q)
            return new Quest { GiverZone = g.Zone.Id, Id = g.Quests.Count + 1, Kind = QuestKind.Slay, Target = "Wolf", TargetName = "狼", Title = "打倒狼" };
        g.Offers.Remove(q);
        return q;
    }

    private static readonly Lazy<bool> Loaded = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "FantasyExploration.sln"))) dir = dir.Parent;
        GameObjectFactory.LoadDirectory(Path.Combine(dir!.FullName, "data", "blueprints"));
        Factions.LoadDirectory(Path.Combine(dir!.FullName, "data", "factions"));
        Races.LoadDirectory(Path.Combine(dir!.FullName, "data", "races"));
        Names.LoadDirectory(Path.Combine(dir!.FullName, "data", "names"));
        Speech.LoadDirectory(Path.Combine(dir!.FullName, "data", "dialogue"));
        Liquid.LoadDirectory(Path.Combine(dir!.FullName, "data", "liquids"));
        Populations.LoadDirectory(Path.Combine(dir!.FullName, "data", "populations"));
        WorldCards.LoadDirectory(Path.Combine(dir!.FullName, "data", "world"));
        Recipes.LoadDirectory(Path.Combine(dir!.FullName, "data", "recipes"));
        CookbookRecipes.LoadDirectory(Path.Combine(dir!.FullName, "data", "recipes"));
        return true;
    });

    public static void Load() => _ = Loaded.Value;

    // 附加特性會讓名字與數值隨機改變，測試一律不擲；要測的（ItemModTests）自己開。天氣也是，要測的（WeatherTests）自己開
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void NothingRandom()
    {
        ItemMods.Chance = 0;
        Weather.OnByDefault = false;
        GameState.StartsAs = "Adventurer";
    }

    // 跑很久的測試用：冒險者不會累，也不帶水袋
    public static void NeverTired(GameState g)
    {
        g.Player.RemovePart(g.Player.GetPart<Fatigue>()!);
        g.Bag.Objects.RemoveAll(o => o.HasPart<LiquidVolume>());
    }

    // 直接到地表的另一區，途中過了 turns 回合（不走世界地圖）
    public static void Travel(GameState g, int wx, int wy, int turns = 100)
    {
        g.GoTo(wx, wy);
        g.Actions.PassAlone(g.Player, turns, ActionManager.SegmentsPerTurn * g.Player.Stat(Stats.Speed, 100));
    }

    // 讓一個生物對冒險者敵對（跟哥布林同一派，彼此不打）或中立（沒有派系、沒有恩怨）
    public static void SetHostile(GameObject o, bool hostile)
    {
        var brain = o.GetPart<Brain>()!;
        (brain.Faction, brain.Calm, brain.Opinions) = (hostile ? "Goblins" : "", false, "");
    }

    // 一疊木箭
    public static GameObject Arrows(int count)
    {
        var o = GameObjectFactory.Create("WoodenArrow");
        o.GetPart<Stacker>()!.Count = count;
        return o;
    }

    // 直接把冒險者搬走、或拿掉東西之後，重算看得到哪裡
    public static void Look(GameState g) =>
        typeof(GameState).GetMethod("UpdateFov", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(g, null);

    // 冒險者四周第一個走得進去的方向
    public static (int dx, int dy) FreeDir(GameState g)
    {
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
            if (Zone.Inside(g.Player.X + dx, g.Player.Y + dy) && g.Zone.CanEnter(g.Player, g.Player.X + dx, g.Player.Y + dy))
                return (dx, dy);
        throw new InvalidOperationException("冒險者四周都走不過去");
    }
}
