using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 角色面板（照 Qud）：角色（X）、裝備（E）、物品欄（I）、日誌（J）、任務（Q）五頁，用 Num 7／Home、Num 9／End 或點分頁切換
internal sealed class CharacterSheet
{
    public const int StatusPage = 0, EquipmentPage = 1, InventoryPage = 2, JournalPage = 3, QuestPage = 4;
    private static readonly string[] Pages = { "角色", "裝備", "物品欄", "日誌", "任務" };

    private readonly MenuHost host;
    private readonly ItemMenus items;

    public CharacterSheet(MenuHost host)
    {
        this.host = host;
        items = new ItemMenus(host, Open);
    }

    public ItemMenus Items => items;

    public void Open(int page)
    {
        var (title, rows) = page switch
        {
            StatusPage => ("", StatusRows()),
            EquipmentPage => (items.Weight, items.EquipmentRows()),
            InventoryPage => (items.Weight, items.InventoryRows()),
            JournalPage => ("", JournalRows()),
            _ => ("", QuestRows()),
        };
        host.Open(new WindowSpec(title, rows)
        {
            Tabs = Pages, Tab = page, OnTab = Open, StartAtEnd = page == JournalPage, MinRows = 17,
        });
    }

    private List<ListRow> StatusRows()
    {
        var me = host.Game.Player;
        var (hp, max) = Cp437.Hp(me);
        ListRow Attribute(string name, string stat, string effect)
        {
            var mod = me.StatMod(stat);
            return new ListRow(null, $"{name}　{me.Stat(stat)}（{mod:+0;-0;0}）", effect, null);
        }
        static ListRow Value(string name, string value, string note = "") => new(null, $"{name}　{value}", note, null);
        return new List<ListRow>
        {
            Attribute("力量", Stats.Strength, "穿透護甲、負重上限"),
            Attribute("敏捷", Stats.Agility, "命中率、閃避值"),
            Attribute("堅韌", Stats.Toughness, "生命上限、回復速度"),
            Attribute("智力", Stats.Intelligence, ""),
            Attribute("意志力", Stats.Willpower, "心靈護甲、回復速度"),
            Attribute("自我", Stats.Ego, ""),
            new(null, "", "", null),
            Value("生命", $"{hp} / {max}"),
            Value("護甲值", me.ArmorValue.ToString()),
            Value("閃避值", me.DodgeValue.ToString()),
            Value("心靈護甲", me.MentalArmor.ToString()),
            Value("迅捷", me.Stat(Stats.Speed, 100).ToString()),
            Value("移動速度", $"{host.Game.PlayerMoveSpeed}（{host.Game.Gait.Name}）"),
            Value("負重", $"{me.CarriedWeight} / {me.MaxCarriedWeight}"),
            Value("經過", $"{host.Game.Actions.Turns:0} 回合"),
        };
    }

    private List<ListRow> JournalRows() =>
        host.Game.Log.SelectMany(m => UiText.Wrap(":: " + m, ListWindow.Cols - 4, 3)).Select(l => new ListRow(null, l, "", null)).ToList();

    private List<ListRow> QuestRows()
    {
        var rows = new List<ListRow>();
        foreach (var q in host.Game.Quests.OrderBy(q => q.TurnedIn).ThenBy(q => q.Id))
        {
            rows.Add(new ListRow(null, q.Title, q.Status, null, Dim: q.TurnedIn));
            if (q.TurnedIn) continue;
            rows.AddRange(UiText.Wrap("  " + q.Text, ListWindow.Cols - 4, 2).Select(l => new ListRow(null, l, "", null, Dim: true)));
            rows.Add(new ListRow(null, "", "", null));
        }
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有任務", "", null, Dim: true));
        return rows;
    }
}
