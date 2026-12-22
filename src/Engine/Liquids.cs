using System.Globalization;
using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 一種液體的性質（照 Qud 的 Liquids.xml），放在 data/liquids/*.xml：
//   <liquid Name="Water" DisplayName="水" Adjective="摻水" Color="Blue" Weight="0.25" Evaporativity="2" Value="1" />
// Weight、Value 是每一份的；Evaporativity 是地上每一份每回合有百分之幾會乾掉；Dangerous 是喝之前要先問
public sealed record Liquid(string Name, string DisplayName, string Adjective, DfColor Color, double Weight, int Evaporativity, double Value, bool Dangerous)
{
    private static readonly Dictionary<string, Liquid> All = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (All)
            foreach (var e in XDocument.Parse(xml).Root!.Elements("liquid"))
            {
                string Text(string name, string fallback) => (string?)e.Attribute(name) ?? fallback;
                double Number(string name, double fallback) => double.Parse(Text(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
                var id = Text("Name", "");
                All[id] = new Liquid(id, Text("DisplayName", id), Text("Adjective", ""), Enum.Parse<DfColor>(Text("Color", "Blue")),
                    Number("Weight", 0.25), (int)Number("Evaporativity", 0), Number("Value", 0), bool.Parse(Text("Dangerous", "false")));
            }
    }

    public static Liquid Get(string name)
    {
        lock (All) return All.GetValueOrDefault(name) ?? throw new KeyNotFoundException($"沒有液體 {name}");
    }
}

// 喝了一份液體：每種成分各送一次給喝的人；Permille 是這種成分佔千分之幾
public sealed class DrankLiquidEvent : MinEvent<DrankLiquidEvent>
{
    public string Liquid { get; set; } = "";
    public int Permille { get; set; }

    public override void Reset()
    {
        Liquid = "";
        Permille = 0;
    }
}
