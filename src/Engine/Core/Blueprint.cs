using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 藍圖（照 Qud 的 ObjectBlueprints XML）：
//   <object Name="Wolf" Inherits="Creature">
//     <part Name="Render" DisplayName="狼" RenderString="C" Color="LightGray" />
//     <removepart Name="Corpse" />
//     <inventoryobject Blueprint="Club" Equip="true" />   （生出來就帶著；Equip 直接裝備，Count 是一疊幾個，可以寫擲骰「10-20」）
//     <stat Name="Hitpoints" Value="8" />
//     <tag Name="Creature" />
//     <removetag Name="Loot" />                            （不要父藍圖的這個標籤）
//     <description>查看時看到的一句描述</description>
//   </object>
// 繼承：先拿父藍圖的全部內容，同名零件的屬性由子藍圖覆寫、新零件接在後面；數值與標籤同理
public sealed class Blueprint
{
    public string Name { get; init; } = "";
    public string? Inherits { get; init; }
    public List<(string Name, Dictionary<string, string> Attrs)> Parts { get; } = new();
    public HashSet<string> RemoveParts { get; } = new();
    public Dictionary<string, Dictionary<string, string>> Stats { get; } = new();
    public Dictionary<string, string> Tags { get; } = new();
    public HashSet<string> RemoveTags { get; } = new();
    public List<(string Blueprint, bool Equip, string Count)> Items { get; } = new();
    public string Description { get; set; } = "";

    public static IEnumerable<Blueprint> ParseXml(string xml)
    {
        foreach (var o in XDocument.Parse(xml).Root!.Elements("object"))
        {
            var bp = new Blueprint { Name = (string)o.Attribute("Name")!, Inherits = (string?)o.Attribute("Inherits") };
            foreach (var e in o.Elements())
            {
                var name = (string?)e.Attribute("Name") ?? "";
                var attrs = e.Attributes().Where(a => a.Name != "Name").ToDictionary(a => a.Name.LocalName, a => a.Value);
                switch (e.Name.LocalName)
                {
                    case "part": bp.Parts.Add((name, attrs)); break;
                    case "removepart": bp.RemoveParts.Add(name); break;
                    case "stat": bp.Stats[name] = attrs; break;
                    case "description": bp.Description = e.Value.Trim(); break;
                    case "inventoryobject":
                        bp.Items.Add(((string)e.Attribute("Blueprint")!, (bool?)e.Attribute("Equip") ?? false, (string?)e.Attribute("Count") ?? "1"));
                        break;
                    case "tag": bp.Tags[name] = (string?)e.Attribute("Value") ?? ""; break;
                    case "removetag": bp.RemoveTags.Add(name); break;
                }
            }
            yield return bp;
        }
    }

    // 把繼承鏈攤平成一份完整的藍圖
    public Blueprint Flatten(Func<string, Blueprint> lookup)
    {
        if (Inherits == null) return this;
        var parent = lookup(Inherits).Flatten(lookup);
        var flat = new Blueprint { Name = Name };
        foreach (var (n, a) in parent.Parts)
            if (!RemoveParts.Contains(n)) flat.Parts.Add((n, new Dictionary<string, string>(a)));
        foreach (var (n, a) in Parts)
        {
            var i = flat.Parts.FindIndex(p => p.Name == n);
            if (i < 0) flat.Parts.Add((n, new Dictionary<string, string>(a)));
            else foreach (var kv in a) flat.Parts[i].Attrs[kv.Key] = kv.Value;
        }
        foreach (var (n, a) in parent.Stats) flat.Stats[n] = new Dictionary<string, string>(a);
        foreach (var (n, a) in Stats)
        {
            if (!flat.Stats.TryGetValue(n, out var cur)) flat.Stats[n] = cur = new Dictionary<string, string>();
            foreach (var kv in a) cur[kv.Key] = kv.Value;
        }
        flat.Description = Description.Length > 0 ? Description : parent.Description;
        flat.Items.AddRange(parent.Items);
        flat.Items.AddRange(Items);
        foreach (var kv in parent.Tags.Where(kv => !RemoveTags.Contains(kv.Key))) flat.Tags[kv.Key] = kv.Value;
        foreach (var kv in Tags) flat.Tags[kv.Key] = kv.Value;
        return flat;
    }
}
