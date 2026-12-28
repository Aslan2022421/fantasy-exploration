using System.Globalization;
using System.Text.Json;

namespace FantasyExploration.Engine;

// 把一局寫成存檔：世界、每一區、每樣東西；讀回來在 SaveGame.cs
public static partial class SaveGame
{
    public static void Save(GameState g, string path, bool ended = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        using (var stream = File.Create(tmp))
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteNumber("FormatVersion", FormatVersion);
            WriteInfo(w, g, ended);
            w.WriteNumber("WorldSeed", g.World.WorldSeed);
            w.WriteNumber("Segments", g.Actions.Segments);
            w.WriteString("CurrentZone", g.Zone.Id);
            w.WriteString("MapReturn", g.MapReturn);
            w.WriteStartArray("Log");
            foreach (var m in g.Log.Skip(Math.Max(0, g.Log.Count - LogKept))) w.WriteStringValue(m);
            w.WriteEndArray();
            w.WriteStartArray("LogColors");
            for (var i = Math.Max(0, g.Log.Count - LogKept); i < g.Log.Count; i++) w.WriteStringValue(g.ColorsOf(i) is var c && c.All(x => x == LogColor.Default) ? "" : c);
            w.WriteEndArray();
            w.WritePropertyName("Quests");
            JsonSerializer.Serialize(w, g.Quests);
            w.WritePropertyName("Offers");
            JsonSerializer.Serialize(w, g.Offers);
            w.WritePropertyName("KnownVillages");
            JsonSerializer.Serialize(w, g.KnownVillages);
            w.WritePropertyName("KnownLairs");
            JsonSerializer.Serialize(w, g.KnownLairs);
            w.WriteBoolean("Plain", g.World.Plain);
            w.WritePropertyName("LostLairs");
            JsonSerializer.Serialize(w, g.World.LostLairs);
            w.WritePropertyName("KnownRuins");
            JsonSerializer.Serialize(w, g.KnownRuins);
            w.WritePropertyName("LostRuins");
            JsonSerializer.Serialize(w, g.World.LostRuins);
            w.WritePropertyName("OldVillages");
            JsonSerializer.Serialize(w, g.World.OldVillages);
            w.WritePropertyName("OldWilds");
            JsonSerializer.Serialize(w, g.World.OldWilds);
            w.WritePropertyName("OldMarkets");
            JsonSerializer.Serialize(w, g.World.OldMarkets);
            w.WriteBoolean("OldLairSpots", g.World.OldLairSpots);
            w.WritePropertyName("Deeds");
            JsonSerializer.Serialize(w, g.Deeds);
            w.WritePropertyName("KnownFacts");
            JsonSerializer.Serialize(w, g.KnownFacts);
            w.WritePropertyName("KnownRecipes");
            JsonSerializer.Serialize(w, g.KnownRecipes);
            w.WritePropertyName("KnownDishes");
            JsonSerializer.Serialize(w, g.KnownDishes);
            WriteJournal(w, g);
            w.WritePropertyName("AutoPickOverrides");
            JsonSerializer.Serialize(w, g.AutoPickOverrides);
            w.WritePropertyName("Loadouts");
            JsonSerializer.Serialize(w, g.Loadouts);
            w.WritePropertyName("Reputations");
            JsonSerializer.Serialize(w, g.Reputations);
            w.WritePropertyName("Understanding");
            JsonSerializer.Serialize(w, g.Understanding);
            w.WriteStartArray("Zones");
            foreach (var z in g.World.Zones.Values) WriteZone(w, z);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    private static void WriteZone(Utf8JsonWriter w, Zone z)
    {
        w.WriteStartObject();
        w.WriteNumber("WX", z.WX);
        w.WriteNumber("WY", z.WY);
        w.WriteNumber("Z", z.Z);
        w.WriteString("Name", z.Name);
        w.WriteNumber("ActiveUntil", z.ActiveUntil);
        var seen = new char[Zone.Width * Zone.Height];
        for (var i = 0; i < seen.Length; i++) seen[i] = z.Seen[i % Zone.Width, i / Zone.Width] ? '1' : '0';
        w.WriteString("Seen", new string(seen));
        w.WriteStartArray("Objects");
        foreach (var o in z.AllObjects()) WriteObject(w, o);
        w.WriteEndArray();
        w.WriteEndObject();
    }

    private static void WriteObject(Utf8JsonWriter w, GameObject o)
    {
        w.WriteStartObject();
        w.WriteString("Blueprint", o.Blueprint);
        if (o.Id != 0) w.WriteNumber("Id", o.Id);
        w.WriteNumber("X", o.X);
        w.WriteNumber("Y", o.Y);
        var fresh = GameObjectFactory.Template(o.Blueprint);
        w.WriteStartObject("Stats");
        foreach (var s in o.Statistics.Values)
        {
            if (fresh?.GetStat(s.Name) is { } f && (f.BaseValue, f.Bonus, f.Penalty, f.Min, f.Max) == (s.BaseValue, s.Bonus, s.Penalty, s.Min, s.Max)) continue;
            w.WriteStartArray(s.Name);
            foreach (var v in new[] { s.BaseValue, s.Bonus, s.Penalty, s.Min, s.Max }) w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        if (fresh == null || fresh.Tags.Count != o.Tags.Count || o.Tags.Any(kv => fresh.Tags.GetValueOrDefault(kv.Key) != kv.Value))
        {
            w.WriteStartObject("Tags");
            foreach (var kv in o.Tags) w.WriteString(kv.Key, kv.Value);
            w.WriteEndObject();
        }
        w.WriteStartArray("Parts");
        foreach (var p in o.Parts)
        {
            w.WriteStartObject();
            w.WriteString("Type", p.GetType().Name);
            var same = fresh?.Parts.FirstOrDefault(f => f.GetType() == p.GetType());
            foreach (var prop in GameObjectFactory.SavedProperties(p.GetType()))
                if (same == null || !Equals(prop.GetValue(p), prop.GetValue(same))) w.WriteString(prop.Name, Convert.ToString(prop.GetValue(p), CultureInfo.InvariantCulture) ?? "");
            if (p is Inventory bag)
            {
                w.WriteStartArray("@Objects");
                foreach (var item in bag.Objects) WriteObject(w, item);
                w.WriteEndArray();
            }
            if (p is Body body)
            {
                w.WriteStartObject("@Equipped");
                foreach (var (slot, item) in body.Equipped)
                {
                    w.WritePropertyName(slot);
                    WriteObject(w, item);
                }
                w.WriteEndObject();
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }
}
