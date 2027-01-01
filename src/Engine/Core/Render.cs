namespace FantasyExploration.Engine;

// 外觀（照 Qud 的 Render）：名稱、地圖上的字（Unicode 字元，畫面那一側換成 CP437 字碼）、顏色、圖層、擋不擋視線。
// 圖層照 Qud：0 地面、2 牆與岩石、4 物品（樓梯、屍體、樹）、10 生物；同一格只畫層數最高的
public sealed class Render : Part
{
    public string DisplayName { get; set; } = "";
    public string RenderString { get; set; } = "?";
    public DfColor Color { get; set; } = DfColor.LightGray;
    public int RenderLayer { get; set; }

    // 走開之後還記得那裡有這個：地形與東西會，生物與氣體不會
    public bool Remembered => RenderLayer < 10 && Parent?.HasPart<Gas>() != true;

    // 天然的岩石（珊瑚、人砌的牆不算）
    public const string RockTag = "NaturalRock";

    // 畫出來的顏色：藥水照這一局的瓶子顏色，岩石照那一區產的礦（Zone.RockColor），其他就是 Color
    public DfColor ShownColor => Parent?.GetPart<Examiner>()?.BottleColor ?? (Parent?.Zone?.RockColor is { } rock && Parent.HasTag(RockTag) ? rock : Color);

    private bool occluding;
    public bool Occluding
    {
        get => occluding;
        set
        {
            if (value == occluding) return;
            occluding = value;
            Parent?.Zone?.Sights.Clear();
        }
    }

    public override void Attach() => Parent.Zone?.Sights.Clear();
    public override void Remove() => Parent.Zone?.Sights.Clear();
}

// 生出來時從 Glyphs 裡隨機挑一個字（地面的 . , ` ' 這類），同一區同一個種子挑出來一樣
public sealed class RandomGlyph : Part, IHandle<ObjectCreatedEvent>
{
    public string Glyphs { get; set; } = "";

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        var r = Parent.GetPart<Render>();
        if (r != null && Glyphs.Length > 0) r.RenderString = Glyphs[e.Rng.Next(Glyphs.Length)].ToString();
        return true;
    }
}
