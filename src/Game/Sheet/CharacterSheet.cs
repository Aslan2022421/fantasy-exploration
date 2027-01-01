using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 角色面板（照 Qud）：角色（X）、裝備與物品欄（E、I 同一頁，見 GearWindow）、製作（N）、日誌（J）、任務（Q）、聲望（Ctrl＋F）、訊息紀錄七頁，用 Q／E、Num 7／Num 9、Home／End 或點分頁切換
internal sealed partial class CharacterSheet
{
    public const int StatusPage = 0, EquipmentPage = 1, CraftPage = 2, JournalPage = 3, QuestPage = 4, ReputationPage = 5, MessagePage = 6;
    public static readonly string[] Pages = { "角色", "裝備", "製作", "日誌", "任務", "聲望", "訊息紀錄" };

    private readonly MenuHost host;
    private readonly ItemMenus items;
    // 每一頁停在哪裡
    private readonly ListPlace[] places = Pages.Select(_ => new ListPlace()).ToArray();

    public CharacterSheet(MenuHost host, Action<GameObject, ObjectAction> startAction)
    {
        this.host = host;
        items = new ItemMenus(host, Open, startAction);
    }

    public ItemMenus Items => items;

    // 一列放得下幾格字
    private int Wide => host.SheetSize.X - 4;

    // E 從部位那一欄開始，I 從物品那一欄（照 Qud 的 EnteringFromEquipmentSide）
    public void OpenGear(bool onEquipment)
    {
        (items.Place.OnEquipment, items.Place.OnBar, items.Place.Search) = (onEquipment, false, "");
        Open(EquipmentPage);
    }

    public void Open(int page)
    {
        if (page == EquipmentPage) { host.OpenGear(page); return; }
        if (page == CraftPage) { OpenCrafting(""); return; }
        if (page == JournalPage) { OpenJournal(); return; }
        var (title, rows) = page switch
        {
            StatusPage => ("", StatusRows()),
            MessagePage => ("", MessageRows()),
            QuestPage => ("", QuestRows()),
            _ => ($"[S]{SortNames[reputationSort]}", ReputationRows()),
        };
        host.Open(new WindowSpec(title, rows)
        {
            Tabs = Pages, Tab = page, OnTab = Open, StartAtEnd = page == MessagePage, Size = host.SheetSize, HelpAt = page == StatusPage ? StatusCols : 0,
            // S 換排法；做完一件事回來停在原本捲到的地方
            TitleKey = Keys.S, TitleAction = page switch
            {
                ReputationPage => () => { reputationSort = (reputationSort + 1) % SortNames.Length; places[page] = new(); Open(page); },
                _ => null,
            },
            Place = places[page],
        });
    }

    private List<ListRow> MessageRows() =>
        host.Game.Log.SelectMany((m, i) => UiText.WrapLog(m, host.Game.ColorsOf(i), Wide))
            .Select(l => new ListRow(null, l.Text, "", null, Colors: l.Colors)).ToList();

    // 聲望頁（照 Qud 的 FactionsStatusScreen）：一派一列，選了展開或收合態度說明；S 換排法。記到關遊戲為止
    private static readonly string[] SortNames = { "照名稱", "聲望高的在前", "聲望低的在前" };
    private static readonly StringComparer ByName = StringComparer.Create(new System.Globalization.CultureInfo("zh-TW"), false);
    private int reputationSort;
    private readonly HashSet<string> closedFactions = new();

    private List<ListRow> ReputationRows()
    {
        var game = host.Game;
        var all = game.KnownFactions.OrderBy(game.FactionName, ByName).ToList();
        if (reputationSort == 1) all = all.OrderByDescending(game.ReputationWith).ToList();
        if (reputationSort == 2) all = all.OrderBy(game.ReputationWith).ToList();
        var anyOpen = all.Any(f => !closedFactions.Contains(f));
        var rows = new List<ListRow> { new(null, anyOpen ? "全部收合" : "全部展開", $"{all.Count} 個派系", () =>
        {
            if (anyOpen) closedFactions.UnionWith(all);
            else closedFactions.Clear();
            Open(ReputationPage);
        }) };
        foreach (var f in all)
        {
            var closed = closedFactions.Contains(f);
            var reputation = game.ReputationWith(f);
            rows.Add(new ListRow(null, $"{(closed ? "[+]" : "[-]")} {game.FactionName(f)}", reputation.ToString(), () =>
            {
                if (!closedFactions.Remove(f)) closedFactions.Add(f);
                Open(ReputationPage);
            }, Tint: Palette.OfQud(GameState.ReputationColor(reputation))));
            if (!closed) rows.AddRange(UiText.Wrap("    " + game.AttitudeDetails(f), Wide - 2, 4).Select(l => new ListRow(null, l, "", null, Dim: true)));
        }
        return rows;
    }

    private List<ListRow> QuestRows()
    {
        var rows = new List<ListRow>();
        foreach (var q in host.Game.Quests.OrderBy(q => q.TurnedIn).ThenBy(q => q.Id))
        {
            rows.Add(new ListRow(null, q.Title, host.Game.StatusOf(q), null, Dim: q.TurnedIn));
            if (q.TurnedIn) continue;
            rows.AddRange(UiText.Wrap("  " + q.Text, Wide, 2).Select(l => new ListRow(null, l, "", null, Dim: true)));
            // 託的人與首領都翻臉了，沒有人可以說不做，在這裡放棄
            if (host.Game.NobodyToTell(q) && host.Game.CanGiveUp(q)) rows.Add(new ListRow(null, "  放棄這個任務", "", () =>
                host.Open(WindowSpec.YesNo("確定嗎", $"真的要放棄任務「{q.Title}」嗎？", () => { host.Game.GiveUp(q); Open(QuestPage); }, () => Open(QuestPage), no: true))));
            rows.Add(new ListRow(null, "", "", null));
        }
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有任務", "", null, Dim: true));
        return rows;
    }
}
