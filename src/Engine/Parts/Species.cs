namespace FantasyExploration.Engine;

// 是哪一族的人（data/races）：記父母兩邊的種族 Id，不一樣就是混血。字與名稱在套用時就寫進 Render，跟著存檔走
public sealed class Species : Part
{
    public string Race { get; set; } = "";

    // 混血的另一邊；不是混血是空的
    public string Race2 { get; set; } = "";

    // 查看時的一句：那一族的外觀，混血寫是哪兩族（寫法照 v0.1）。資料裡已經沒有這一族就不寫
    public string Look => (Known(Race), Known(Race2)) switch
    {
        ({ } a, { } b) => $"{a.Name}與{b.Name}的混血。",
        ({ } a, null) => a.Look,
        _ => "",
    };

    private static Race? Known(string id) => Races.All.FirstOrDefault(r => r.Id == id);

    // 讓 o 成為這一族：換字、名稱前面加種族；顏色照職業、屬性照藍圖不變。other 是另一個家長，跟 race 不同就是混血，字用 race 的
    public static void Apply(GameObject o, Race race, Race? other = null)
    {
        var mixed = other != null && other.Id != race.Id;
        if (o.GetPart<Render>() is { } look) (look.RenderString, look.DisplayName) = (race.Glyph, (mixed ? "混血" : race.Name) + look.DisplayName);
        o.AddPart(new Species { Race = race.Id, Race2 = mixed ? other!.Id : "" });
    }
}
