using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 角色面板（照 Qud）：角色（X）、裝備（E）、物品欄（I）、日誌（J）、任務（Q）五頁，用 Num 7／Home、Num 9／End 或點分頁切換
internal sealed class CharacterSheet
{
    public const int StatusPage = 0, EquipmentPage = 1, InventoryPage = 2, JournalPage = 3, QuestPage = 4;
    private static readonly string[] Pages = { "角色", "裝備", "物品欄", "日誌", "任務" };

    private readonly MenuHost host;
    private readonly ItemMenus items;
    private int inventoryScroll;

    public CharacterSheet(MenuHost host, Action<GameObject, ObjectAction> startAction)
    {
        this.host = host;
        items = new ItemMenus(host, Open, startAction);
    }

    public ItemMenus Items => items;

    public void Open(int page)
    {
        var (title, rows) = page switch
        {
            StatusPage => ("", StatusRows()),
            EquipmentPage => (items.Weight, items.EquipmentRows()),
            InventoryPage => ($"{items.Weight}　[S]{(items.SortByName ? "名稱" : "分類")}", items.InventoryRows()),
            JournalPage => ("", JournalRows()),
            _ => ("", QuestRows()),
        };
        host.Open(new WindowSpec(title, rows)
        {
            Tabs = Pages, Tab = page, OnTab = Open, StartAtEnd = page == JournalPage, MinRows = 17,
            // 物品欄：S 切換照分類或照名稱排；做完一件事回來停在原本捲到的地方
            TitleKey = Keys.S, TitleAction = page == InventoryPage ? () => { items.ToggleSort(); inventoryScroll = 0; Open(page); } : null,
            StartScroll = page == InventoryPage ? inventoryScroll : 0, OnScroll = page == InventoryPage ? at => inventoryScroll = at : null,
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
        host.Game.Log.SelectMany((m, i) => UiText.Wrap(":: " + m, ListWindow.Cols - 4, 3)
            .Select(l => new ListRow(null, l, "", null, Tint: Palette.Of(host.Game.ToneOf(i))))).ToList();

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
