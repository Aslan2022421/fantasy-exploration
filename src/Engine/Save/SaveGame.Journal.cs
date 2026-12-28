using System.Text.Json;

namespace FantasyExploration.Engine;

// 日誌裡要存的：自己寫的、世界地圖上不標的地點。沒有這一項的存檔照樣能讀，當成都沒有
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
        if (!root.TryGetProperty("Journal", out var journal) || journal.Deserialize<JournalData>() is not { } data) return;
        g.JournalNotes.AddRange(data.Notes);
        g.HiddenPlaces.UnionWith(data.Hidden);
    }
}
