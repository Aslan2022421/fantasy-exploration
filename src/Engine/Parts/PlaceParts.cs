namespace FantasyExploration.Engine;

// 門（照 Qud 的 Door）：關著時擋路也擋視線，走進去就打開；開著時可以用「使用」關上
public sealed class Door : Part, IHandle<EnteringCellEvent>
{
    public bool Open { get; set; }
    public string ClosedGlyph { get; set; } = "+";
    public string OpenGlyph { get; set; } = "'";

    public bool HandleEvent(EnteringCellEvent e) => Open;

    public void Set(bool open)
    {
        Open = open;
        if (Parent.GetPart<Render>() is not { } r) return;
        r.RenderString = open ? OpenGlyph : ClosedGlyph;
        r.Occluding = !open;
    }
}

// 容器：裡面的東西放在同一個物件的 Inventory
public sealed class Container : Part { }

// 會說話的人：Lines 用 | 分開，每聊一次換一句；QuestGiver 是會給任務的人
public sealed class Talker : Part
{
    public string Lines { get; set; } = "";
    public int Next { get; set; }
    public bool QuestGiver { get; set; }

    public string NextLine()
    {
        var lines = Lines.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? "……" : lines[Next++ % lines.Length];
    }
}
