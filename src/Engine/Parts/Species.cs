namespace FantasyExploration.Engine;

// 是哪一族的人（data/races）：只記種族的 Id。字、名稱、屬性在套用時就寫進 Render 與數值表，跟著存檔走
public sealed class Species : Part
{
    public string Race { get; set; } = "";

    // 查看時的一句外觀；資料裡已經沒有這一族就不寫
    public string Look => Races.All.FirstOrDefault(r => r.Id == Race)?.Look ?? "";

    // 讓 o 成為這一族：換字、名稱前面加種族、寫進那一族的屬性；顏色照職業不變。
    // 直接寫 BaseValue，不走 ChangeBase：堅韌不同，生命上限照樣是藍圖的
    public static void Apply(GameObject o, Race race)
    {
        if (o.GetPart<Render>() is { } look) (look.RenderString, look.DisplayName) = (race.Glyph, race.Name + look.DisplayName);
        foreach (var (stat, value) in race.Stats) o.GetStat(stat)!.BaseValue = value;
        o.AddPart(new Species { Race = race.Id });
    }
}
