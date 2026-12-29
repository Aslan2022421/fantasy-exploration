using System.Text.Json;

namespace FantasyExploration.Engine;

// 日誌裡要存的：自己寫的、世界地圖上不標的地點
public static partial class SaveGame
{
    private sealed record JournalData(List<JournalNote> Notes, List<string> Hidden);

    private static void WriteJournal(Utf8JsonWriter w, GameState g)
    {
        w.WritePropertyName("Journal");
        JsonSerializer.Serialize(w, new JournalData(g.JournalNotes, g.HiddenPlaces.ToList()));
    }

    private static void ReadJournal(JsonElement root, GameState g)
    {
        var data = root.GetProperty("Journal").Deserialize<JournalData>()!;
        g.JournalNotes.AddRange(data.Notes);
        g.HiddenPlaces.UnionWith(data.Hidden);
    }
}
