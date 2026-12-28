using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 對話的台詞：data/dialogue/*.xml。一個 Id 可以有好幾句，照說話的人輪流分；有 Temper 的照脾氣挑
public static class Speech
{
    private static readonly Dictionary<string, List<(Temper? Temper, string Text)>> Known = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order())
        {
            var says = XDocument.Load(file).Root!.Elements("say").GroupBy(e => (string)e.Attribute("Id")!).ToList();
            lock (Known)
                foreach (var g in says)
                    Known[g.Key] = g.Select(e => ((string?)e.Attribute("Temper") is { } t ? Enum.Parse<Temper>(t) : (Temper?)null, e.Value.Trim())).ToList();
        }
    }

    public static IReadOnlyCollection<string> Ids { get { lock (Known) return Known.Keys.ToList(); } }

    public static bool Has(string id) { lock (Known) return Known.ContainsKey(id); }

    // 每一句的原文（測試用）
    public static IEnumerable<string> Raw(string id) { lock (Known) return Known[id].Select(s => s.Text).ToList(); }

    // 某個人說的這一句，{ } 換成 with 裡的字
    public static string Say(string id, Person? by, params (string Key, string Value)[] with)
    {
        List<(Temper? Temper, string Text)> all;
        lock (Known) all = Known[id];
        var mine = all.Where(s => s.Temper == null || by != null && s.Temper == by.Temper).ToList();
        var text = mine[(by?.Voice ?? 0) % mine.Count].Text;
        foreach (var (key, value) in with) text = text.Replace($"{{{key}}}", value);
        return text;
    }
}
