using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 角色面板（照 Qud）：角色（X）、裝備與物品欄（E、I 同一頁，見 GearWindow）、日誌（J）、任務（Q）、聲望（Ctrl＋F）五頁，用 Q／E、Num 7／Num 9、Home／End 或點分頁切換
internal sealed class CharacterSheet
{
    public const int StatusPage = 0, EquipmentPage = 1, JournalPage = 2, QuestPage = 3, ReputationPage = 4;
    public static readonly string[] Pages = { "角色", "裝備", "日誌", "任務", "聲望" };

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
        var (title, rows) = page switch
        {
            StatusPage => ("", StatusRows()),
            JournalPage => historyOpen ? ("[S]看訊息", HistoryRows()) : ("[S]看史事", JournalRows()),
            QuestPage => ("", QuestRows()),
            _ => ($"[S]{SortNames[reputationSort]}", ReputationRows()),
        };
        host.Open(new WindowSpec(title, rows)
        {
            Tabs = Pages, Tab = page, OnTab = Open, StartAtEnd = page == JournalPage && !historyOpen, Size = host.SheetSize,
            // S 換排法；做完一件事回來停在原本捲到的地方
            TitleKey = Keys.S, TitleAction = page switch
            {
                JournalPage => () => { historyOpen = !historyOpen; places[page] = new(); Open(page); },
                ReputationPage => () => { reputationSort = (reputationSort + 1) % SortNames.Length; places[page] = new(); Open(page); },
                _ => null,
            },
            Place = places[page],
        });
    }

    private List<ListRow> StatusRows()
    {
        var me = host.Game.Player;
        var (hp, max) = Cp437.Hp(me);
        ListRow Attribute(string name, string stat, string effect)
        {
            var mod = me.StatMod(stat);
            return new ListRow(null, $"{name}　{me.Stat(stat)}（{mod:+0;-0;0}）", effect, host.Game.CanRaise(stat) ? () => AskRaise(name, stat) : null);
        }
        static ListRow Value(string name, string value, string note = "") => new(null, $"{name}　{value}", note, null);
        var game = host.Game;
        return new List<ListRow>
        {
            Value("等級", game.Level.ToString(), $"經驗 {game.Xp} / {GameState.XpForLevel(game.Level + 1)}"),
            Value("屬性點", game.AttributePoints.ToString(), game.AttributePoints > 0 ? "選一項屬性來加" : ""),
            Attribute("力量", Stats.Strength, "穿透護甲、負重上限"),
            Attribute("敏捷", Stats.Agility, "命中率、閃避值"),
            Attribute("堅韌", Stats.Toughness, "生命上限、回復速度"),
            Attribute("智力", Stats.Intelligence, ""),
            Attribute("意志力", Stats.Willpower, "回復速度"),
            Attribute("自我", Stats.Ego, "交易價格"),
            new(null, "", "", null),
            Value("生命", $"{hp} / {max}"),
            Value("護甲值", me.ArmorValue.ToString()),
            Value("閃避值", me.DodgeValue.ToString()),
            Value("抗性", string.Join("　", Damage.Resistances.Select(r => $"{r.Name} {me.Stat(r.Stat)}"))),
            Value("迅捷", me.Stat(Stats.Speed, 100).ToString()),
            Value("移動速度", $"{host.Game.PlayerMoveSpeed}（{host.Game.Gait.Name}）"),
            Value("負重", $"{me.CarriedWeight} / {me.MaxCarriedWeight}"),
            Value("時間", $"{game.Now.Year} 年 {game.Now.DateText} {game.Now.TimeText}", $"經過 {game.TurnsSurvived} 回合"),
        };
    }

    private void AskRaise(string name, string stat) => host.Open(new WindowSpec("屬性點", new List<ListRow>
    {
        new(null, "是", "", () => { host.Game.RaiseAttribute(stat); host.Refresh(); Open(StatusPage); }),
        new(null, "否", "", () => Open(StatusPage)),
    }) { Text = $"要花 1 點屬性點，把{name}從 {host.Game.Player.Stat(stat)} 提高到 {host.Game.Player.Stat(stat) + 1} 嗎？", Back = () => Open(StatusPage) });

    private List<ListRow> JournalRows() =>
        host.Game.Log.SelectMany((m, i) => UiText.WrapLog(m, host.Game.ColorsOf(i), Wide))
            .Select(l => new ListRow(null, l.Text, "", null, Colors: l.Colors)).ToList();

    // 日誌的史事（照 Qud 的 JournalStatusScreen 古代統治者那一頁）：一座遺跡、一個古國一組，選了展開或收合，知道幾段列幾段。
    // 自訂：Qud 那一頁一開始是收合的，我們的組少，一開始就展開。記到關遊戲為止
    private bool historyOpen;
    private readonly HashSet<string> closedHistory = new();

    private List<ListRow> HistoryRows()
    {
        var rows = new List<ListRow>();
        foreach (var (group, facts) in host.Game.KnownHistory)
        {
            var closed = closedHistory.Contains(group);
            rows.Add(new ListRow(null, $"{(closed ? "[+]" : "[-]")} {group}的歷史", $"{facts.Count} 段", () =>
            {
                if (!closedHistory.Remove(group)) closedHistory.Add(group);
                Open(JournalPage);
            }, Tint: Palette.Of(DfColor.Yellow)));
            if (!closed) rows.AddRange(facts.SelectMany(f => UiText.Wrap("    " + f.Text, Wide - 2, 4)).Select(l => new ListRow(null, l, "", null)));
        }
        if (rows.Count == 0) rows.Add(new ListRow(null, "還不知道任何史事", "", null, Dim: true));
        return rows;
    }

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
            rows.Add(new ListRow(null, q.Title, q.Status, null, Dim: q.TurnedIn));
            if (q.TurnedIn) continue;
            rows.AddRange(UiText.Wrap("  " + q.Text, Wide, 2).Select(l => new ListRow(null, l, "", null, Dim: true)));
            rows.Add(new ListRow(null, "", "", null));
        }
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有任務", "", null, Dim: true));
        return rows;
    }
}
