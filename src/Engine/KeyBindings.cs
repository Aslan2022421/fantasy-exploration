namespace FantasyExploration.Engine;

// 一個按法：鍵的名稱（SadConsole 的 Keys，例如 Up、NumPad8、OemPeriod）加上 Ctrl、Shift、Alt。寫成「Ctrl+Shift+Up」
public readonly record struct KeyChord(string Key, bool Ctrl = false, bool Shift = false, bool Alt = false)
{
    public static KeyChord Parse(string text)
    {
        var parts = text.Split('+');
        return new KeyChord(parts[^1], parts[..^1].Contains("Ctrl"), parts[..^1].Contains("Shift"), parts[..^1].Contains("Alt"));
    }

    public override string ToString() => $"{(Ctrl ? "Ctrl+" : "")}{(Shift ? "Shift+" : "")}{(Alt ? "Alt+" : "")}{Key}";

    // 畫面上怎麼寫
    public string Label => $"{(Ctrl ? "Ctrl+" : "")}{(Shift ? "Shift+" : "")}{(Alt ? "Alt+" : "")}{NameOf(Key)}";

    private static string NameOf(string key) => key switch
    {
        "Up" => "↑", "Down" => "↓", "Left" => "←", "Right" => "→",
        "Space" => "空白鍵", "Back" => "Backspace", "Escape" => "Esc",
        "OemPeriod" => ".", "OemComma" => ",", "OemTilde" => "`", "OemPipe" or "OemBackslash" => "\\",
        "OemPlus" => "=", "OemMinus" => "-", "OemQuestion" => "/", "OemSemicolon" => ";", "OemQuotes" => "'",
        "OemOpenBrackets" => "[", "OemCloseBrackets" => "]",
        "Add" => "Num +", "Subtract" => "Num -", "Multiply" => "Num *", "Divide" => "Num /", "Decimal" => "Num .",
        _ when key.StartsWith("NumPad") => "Num " + key[6..],
        _ when key.Length == 2 && key[0] == 'D' && char.IsDigit(key[1]) => key[1..],
        _ => key,
    };
}

// 一個可以改鍵的指令；Required 是一定要有鍵的
public sealed record KeyCommand(string Id, string Name, string Category, string[] Defaults, bool Required = false);

public enum BindResult { Done, Conflict, Refused }

// 哪個鍵做什麼（照 Qud 的 Commands.xml、KeybindsScreen）。只管走在地圖上時的指令；
// Ctrl＋方向強制攻擊、Alt＋方向走到邊緣是跟著方向的鍵走的，不另外設
public sealed class KeyBindings
{
    private const string Move = "移動", Act = "動作", Fight = "戰鬥", Wait = "等待", Pages = "畫面", System = "系統";

    public static readonly IReadOnlyList<KeyCommand> All = new KeyCommand[]
    {
        new("MoveN", "往北", Move, ["Up", "W", "NumPad8"], true),
        new("MoveS", "往南", Move, ["Down", "S", "NumPad2"], true),
        new("MoveW", "往西", Move, ["Left", "A", "NumPad4"], true),
        new("MoveE", "往東", Move, ["Right", "D", "NumPad6"], true),
        new("MoveNW", "往西北", Move, ["NumPad7", "Shift+Up"]),
        new("MoveNE", "往東北", Move, ["NumPad9", "Shift+Right"]),
        new("MoveSW", "往西南", Move, ["NumPad1", "Shift+Left"]),
        new("MoveSE", "往東南", Move, ["NumPad3", "Shift+Down"]),
        new("GoUp", "上樓、世界地圖", Move, ["Subtract", "OemComma", "Shift+OemComma"]),
        new("GoDown", "下樓、離開世界地圖", Move, ["Add", "OemPeriod", "Shift+OemPeriod"]),
        new("MoveTo", "走到指定的格子", Move, ["Ctrl+Enter"]),
        new("MoveToEdge", "走到哪一側", Move, ["Shift+Enter"]),
        new("MoveToCenter", "走到中央", Move, ["Alt+NumPad5"]),
        new("Points", "走到重要地點", Move, ["Back"]),
        new("Explore", "自動探索", Move, ["NumPad0"]),
        new("Gait", "步態", Move, ["M"]),

        new("Use", "使用", Act, ["Space"]),
        new("Talk", "說話", Act, ["C"]),
        new("Companions", "跟同伴互動", Act, ["Ctrl+C"]),
        new("Get", "撿起", Act, ["G"]),
        new("Open", "打開", Act, ["O"]),
        new("Interact", "跟附近互動", Act, ["Ctrl+Space", "Ctrl+G"]),
        new("Look", "查看", Act, ["L"]),

        new("Fire", "射擊", Fight, ["F"]),
        new("Throw", "投擲", Fight, ["T"]),
        new("Reload", "裝上別種箭", Fight, ["R"]),
        new("Target", "選目標", Fight, ["Ctrl+T"]),
        new("AutoAttack", "自動攻擊目標", Fight, ["Ctrl+A"]),
        new("ForceAttack", "強制攻擊一個方向", Fight, ["OemPipe", "OemBackslash"]),
        new("ForceAttackCell", "強制攻擊一格", Fight, ["Ctrl+OemPipe", "Ctrl+OemBackslash"]),
        new("ForceAttackUp", "強制攻擊樓梯上面", Fight, ["Ctrl+Subtract"]),
        new("ForceAttackDown", "強制攻擊樓梯下面", Fight, ["Ctrl+Add"]),

        new("Wait1", "等 1 回合", Wait, ["Shift+Space"]),
        new("Wait20", "等 20 回合", Wait, ["Decimal"]),
        new("Wait100", "等 100 回合", Wait, ["Ctrl+Decimal"]),
        new("Rest", "休息到回滿", Wait, ["OemTilde"]),
        new("RestParty", "休息到同伴也回滿", Wait, []),
        new("WaitMenu", "等待選單", Wait, ["Ctrl+OemTilde"]),

        new("Character", "角色", Pages, ["Tab", "X"]),
        new("Equipment", "裝備", Pages, ["E"]),
        new("Inventory", "物品欄", Pages, ["I"]),
        new("Crafting", "製作", Pages, ["N"]),
        new("Journal", "日誌", Pages, ["J"]),
        new("Quests", "任務", Pages, ["Q"]),
        new("Reputation", "聲望", Pages, ["Ctrl+F"]),
        new("Messages", "訊息紀錄", Pages, []),
        new("Effects", "生效中的效果", Pages, ["Ctrl+E"]),

        new("Menu", "選單", System, ["Escape"], true),
        new("Quit", "存檔並回主選單", System, ["Ctrl+Q"]),
    };

    // 方向指令往哪裡
    public static (int dx, int dy)? Way(string id) => id switch
    {
        "MoveN" => (0, -1), "MoveS" => (0, 1), "MoveW" => (-1, 0), "MoveE" => (1, 0),
        "MoveNW" => (-1, -1), "MoveNE" => (1, -1), "MoveSW" => (-1, 1), "MoveSE" => (1, 1),
        _ => null,
    };

    private readonly Dictionary<string, List<KeyChord>> binds = new();

    public KeyBindings() => Restore();

    public void Restore()
    {
        foreach (var c in All) binds[c.Id] = c.Defaults.Select(KeyChord.Parse).ToList();
    }

    public IReadOnlyList<KeyChord> Of(string id) => binds[id];

    public KeyCommand? Find(KeyChord chord) => All.FirstOrDefault(c => binds[c.Id].Contains(chord));

    // 按下去是哪個指令；多按了 Shift 而沒有那個按法時，當成沒按 Shift
    public string? CommandOf(KeyChord chord) => (Find(chord) ?? (chord.Shift ? Find(chord with { Shift = false }) : null))?.Id;

    // 按下去是哪個方向，不管 Ctrl、Alt（那兩個決定要走、強制攻擊還是走到邊緣）
    public (int dx, int dy)? WayOf(KeyChord chord) => CommandOf(chord with { Ctrl = false, Alt = false }) is { } id ? Way(id) : null;

    // 把一個鍵給某個指令。已經有別人用的回傳 Conflict 與那個指令，force 才換過來；
    // 換過來之後那個指令會沒有鍵、而它一定要有鍵的，不讓換（Refused）
    public BindResult Bind(string id, KeyChord chord, bool force, out KeyCommand? other)
    {
        other = Find(chord);
        if (other?.Id == id) return BindResult.Done;
        if (other != null)
        {
            if (other.Required && binds[other.Id].Count == 1) return BindResult.Refused;
            if (!force) return BindResult.Conflict;
            binds[other.Id].Remove(chord);
        }
        binds[id].Add(chord);
        return BindResult.Done;
    }

    // 拿掉一個鍵；一定要有鍵的指令，最後一個不能拿掉
    public bool Unbind(string id, KeyChord chord)
    {
        if (All.First(c => c.Id == id).Required && binds[id].Count == 1) return false;
        return binds[id].Remove(chord);
    }

    // 存檔用：只寫跟預設不一樣的
    public Dictionary<string, string[]> Changed() => All
        .Where(c => !binds[c.Id].Select(b => b.ToString()).SequenceEqual(c.Defaults))
        .ToDictionary(c => c.Id, c => binds[c.Id].Select(b => b.ToString()).ToArray());

    // 放回存下來的；不認得的指令略過。沒改過的指令，預設鍵已經給了別人就不要
    public void Apply(IReadOnlyDictionary<string, string[]> changed)
    {
        Restore();
        var taken = changed.Where(c => binds.ContainsKey(c.Key)).SelectMany(c => c.Value).Select(KeyChord.Parse).ToHashSet();
        foreach (var c in All)
            if (changed.TryGetValue(c.Id, out var keys)) binds[c.Id] = keys.Select(KeyChord.Parse).ToList();
            else if (binds[c.Id].Any(b => !taken.Contains(b)) || !c.Required) binds[c.Id].RemoveAll(taken.Contains);
    }
}
