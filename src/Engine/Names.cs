using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 各族的人名與國名：data/names/*.xml，用、分開
public static class Names
{
    // 替一村的人取名用的 salt，不動村子生成的亂數
    public const int PeopleSalt = 33;

    private static readonly Dictionary<string, (string[] People, string[] Nations)> Known = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order())
        {
            var root = XDocument.Load(file).Root!;
            lock (Known)
                foreach (var r in root.Elements("race"))
                    Known[(string)r.Attribute("Name")!] = (Split(r.Element("people")), Split(r.Element("nations")));
            Heroes.Read(root);
        }
    }

    private static string[] Split(XElement? e) => ((string?)e ?? "").Split('、', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static IReadOnlyList<string> People(string race) { lock (Known) return Known[race].People; }
    public static IReadOnlyList<string> Nations(string race) { lock (Known) return Known[race].Nations; }

    // 從名單裡挑一個還沒用過的；都用過了就隨便挑一個
    public static string Pick(IReadOnlyList<string> from, ICollection<string> used, Random rng)
    {
        var left = from.Where(n => !used.Contains(n)).ToList();
        return left.Count > 0 ? left[rng.Next(left.Count)] : from[rng.Next(from.Count)];
    }
}
