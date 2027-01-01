using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 各族的人名、國名與聚落名：data/names/*.xml，用、分開
public static class Names
{
    // 替一村的人取名用的 salt，不動村子生成的亂數
    public const int PeopleSalt = 33;

    private static readonly Dictionary<string, (string[] People, string[] Nations, string[] Towns)> Known = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order())
        {
            var root = XDocument.Load(file).Root!;
            lock (Known)
                foreach (var r in root.Elements("race"))
                    Known[(string)r.Attribute("Name")!] = (Split(r.Element("people")), Split(r.Element("nations")), Split(r.Element("towns")));
            Heroes.Read(root);
        }
    }

    private static string[] Split(XElement? e) => ((string?)e ?? "").Split('、', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static IReadOnlyList<string> People(string race) { lock (Known) return Known[race].People; }
    public static IReadOnlyList<string> Nations(string race) { lock (Known) return Known[race].Nations; }
    public static IReadOnlyList<string> Towns(string race) { lock (Known) return Known[race].Towns; }

    // 先避開 elsewhere（別處已經有人用的），那樣一個都不剩才只避開 used
    public static string Pick(IReadOnlyList<string> from, ICollection<string> used, ICollection<string> elsewhere, Random rng) =>
        from.Where(n => !used.Contains(n) && !elsewhere.Contains(n)).ToList() is { Count: > 0 } left ? left[rng.Next(left.Count)] : Pick(from, used, rng);

    // 從名單裡挑一個還沒用過的；都用過了就隨便挑一個
    public static string Pick(IReadOnlyList<string> from, ICollection<string> used, Random rng)
    {
        var left = from.Where(n => !used.Contains(n)).ToList();
        return left.Count > 0 ? left[rng.Next(left.Count)] : from[rng.Next(from.Count)];
    }
}
