using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 食譜書上的一道菜（R18）：由 1～2 種現有的煮食材料（有 Ingredient 零件的東西）組成，效果種類就是那些材料本身的種類。
// 菜名由程式照材料名字拼：材料名直接接起來加「燉菜」（例如 野豬肉乾寒地漿果醬燉菜）。
public sealed record Dish(string Id, IReadOnlyList<string> Ingredients, IReadOnlyList<string> Kinds)
{
    public string Name => string.Concat(Ingredients.Select(GameObjectFactory.NameOf)) + "燉菜";
    public string IngredientText => string.Join("、", Ingredients.Select(GameObjectFactory.NameOf));
    public string EffectText => string.Join("、", Kinds.Select(Ingredient.PromiseOf).Where(s => s != "沒有效果"));
}

// 所有的菜：data/recipes/Cookbook.xml 的 dish。要在藍圖之後讀（Recipes.LoadDirectory 會略過 dish）
public static class CookbookRecipes
{
    private static readonly List<Dish> Known = new();

    public static IReadOnlyList<Dish> All
    {
        get { lock (Known) return Known.ToList(); }
    }

    public static Dish? Find(string id)
    {
        lock (Known) return Known.Find(d => d.Id == id);
    }

    // 灶上固定菜色的名字（data/recipes/Cookbook.xml 的 preset Name，暫時是「漿果餅」，改資料檔就好）
    public static string PresetName { get; private set; } = "漿果餅";

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        var root = XDocument.Parse(xml).Root!;
        if (root.Elements("preset").FirstOrDefault() is { } preset && (string?)preset.Attribute("Name") is { Length: > 0 } presetName)
            PresetName = presetName;
        lock (Known)
            foreach (var e in root.Elements("dish"))
            {
                var ingredients = e.Elements("need").Select(n => (string)n.Attribute("Of")!).ToList();
                // 效果種類從材料本身的 Ingredient 零件來；沒有 Ingredient 的不能當材料（不採用）
                var kinds = new List<string>();
                var ok = ingredients.Count is >= 1 and <= Cooking.MostIngredients;
                foreach (var bp in ingredients)
                {
                    if (!GameObjectFactory.Has(bp) || GameObjectFactory.Create(bp, new Random(0), mods: false).GetPart<Ingredient>() is not { } ing) { ok = false; break; }
                    if (ing.Kind != "" && !kinds.Contains(ing.Kind)) kinds.Add(ing.Kind);
                }
                if (!ok) continue;
                var dish = new Dish((string)e.Attribute("Id")!, ingredients, kinds);
                Known.RemoveAll(d => d.Id == dish.Id);
                Known.Add(dish);
            }
    }

    // 從全部菜裡平均挑 count 道不同的（食譜書用）
    public static List<Dish> Pick(Random rng, int count)
    {
        var pool = All.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
        var picked = new List<Dish>();
        while (picked.Count < count && pool.Count > 0)
        {
            var i = rng.Next(pool.Count);
            picked.Add(pool[i]);
            pool.RemoveAt(i);
        }
        return picked;
    }
}
