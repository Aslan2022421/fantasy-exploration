namespace FantasyExploration.Engine;

public enum QuestKind { Slay, Fetch, Site }

// 一個任務：打倒幾隻某種生物、把某樣東西找回來，或找到一個地點。屬性都可公開讀寫，存檔直接序列化
public sealed class Quest
{
    public int Id { get; set; }
    public QuestKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string GiverZone { get; set; } = "";
    public string Place { get; set; } = "";
    public string Target { get; set; } = "";
    public string TargetName { get; set; } = "";

    // 打倒幾隻、找回東西的任務：牠們在哪一區（區的編號）；沒有就是空的（舊存檔裡東西在洞裡的）
    public string HuntZone { get; set; } = "";

    // 找回東西的任務：偷東西的有幾隻
    public int Thieves { get; set; }

    // 打倒的是來偵查地形的哥布林（Story）
    public const string Scouting = "scout";

    // 找地點的任務：找哪裡（Site.Id，Target 是它那一區）、怎麼指路、是過路的人講的還是舊紀錄寫的（Story）
    public string SiteId { get; set; } = "";
    public Route? Route { get; set; }
    public string Story { get; set; } = "";
    public int Need { get; set; } = 1;
    public int Progress { get; set; }
    public bool TurnedIn { get; set; }

    // 台詞編號後面的字：slay、fetch、site；偵查地形的是 scout，有名字的巨獸是 great
    public string Word => Kind != QuestKind.Slay ? Kind.ToString().ToLowerInvariant() : SiteId.Length > 0 ? "great" : Story == Scouting ? Scouting : "slay";

    public bool Ready => !TurnedIn && Progress >= Need;
    public string Status => TurnedIn ? "完成" : Ready ? "可以回報" : Kind == QuestKind.Slay ? $"{Progress}/{Need}" : "還沒找到";
}
