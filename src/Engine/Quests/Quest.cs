namespace FantasyExploration.Engine;

// 存檔寫的是第幾個，新的加在後面
public enum QuestKind { Slay, Fetch, Site, Letter, Goods, Parcel, Gather }

// 一個任務：打倒幾隻某種生物、把某樣東西找回來、找到一個地點，把東西送去給人，或採東西回來（GameState.Errands）。屬性都可公開讀寫，存檔直接序列化
public sealed class Quest
{
    public int Id { get; set; }
    public QuestKind Kind { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string GiverZone { get; set; } = "";

    // 是誰託的：編號與名字（GameState.Givers）。GiverZone 是他那個聚落的中心
    public int GiverId { get; set; }
    public string Giver { get; set; } = "";
    public string Place { get; set; } = "";
    public string Target { get; set; } = "";
    public string TargetName { get; set; } = "";

    // 打倒幾隻、找回東西的任務：牠們在哪一區（區的編號）；沒有就是空的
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

    // 送東西、採東西的任務：是哪一種（藍圖名）、收件人的編號與名字；Target 是他那一區，Place 是那個聚落
    public string Item { get; set; } = "";
    public int ReceiverId { get; set; }
    public string Receiver { get; set; } = "";

    // 採東西的：最多收幾份（最少是 Need）；說好去哪一格世界地圖採（中間那一區的編號）
    public int Most { get; set; }
    public string Source { get; set; } = "";

    // 送一件物品的：抽到哪一件用的亂數、第幾回合以前要送到（接下時才算）
    public int Seed { get; set; }
    public int Due { get; set; }

    // 結束了（TurnedIn）是怎麼結束的，做完是空的；第幾回合結束
    public const string Dropped = "放棄", Overdue = "逾期";
    public string Outcome { get; set; } = "";
    public int EndTurn { get; set; }

    // 接在哪一件後面（Id；GameState.Followups），0 是沒有
    public int Before { get; set; }

    // 第幾回合起才開口（藥師要隔天才做好藥）；在那之前也占一個名額
    public int From { get; set; }

    // 回報時是首領代收的，後面不接下去
    public bool StoodIn { get; set; }

    // 還沒接就拒絕了、或開口的人沒了：第幾回合，0 是沒有
    public int Declined { get; set; }

    // 做完、拿到報酬了
    public bool Done => TurnedIn && Outcome == "";

    // 要送到別人手上的；交給收件人，不是回去找託的人
    public bool IsDelivery => Type.IsDelivery;

    // 台詞編號後面的字：slay、fetch、site、letter、goods、parcel、gather；偵查地形的是 scout，有名字的巨獸是 great
    public string Word => Type.Word(this);

    public bool Ready => !TurnedIn && !IsDelivery && Progress >= Need;
    public string Status => Done ? "完成" : TurnedIn ? Outcome : Ready ? "可以回報" : Type.CountsUp(this) ? $"{Progress}/{Need}" : "還沒找到";

    // 這一種任務怎麼做（Kinds）
    internal GameState.QuestType Type => GameState.QuestType.Of(this);
}
