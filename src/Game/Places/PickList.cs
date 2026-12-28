using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 撿東西與開箱的清單（照 Qud 的 PickGameObjectScreen）：照分類收合或照名稱排（S 換）；Tab 全部拿走，
// F3 只拿平常會自動撿的，F2 放東西進去（箱子才有）。排法記到關遊戲為止，收合每次重開清單就清掉
internal sealed class PickList(MenuHost host)
{
    private readonly HashSet<string> collapsed = new();
    private ListPlace place = new();
    private bool byName;

    private GameState Game => host.Game;

    // 重新開一份清單；拿了一樣再回來的不用叫
    public void Begin()
    {
        collapsed.Clear();
        place = new ListPlace();
    }

    // items 現在有哪些、box 是箱子（null 是腳下）、take 是選了一樣要做的事、store 是放東西進去（null 就沒有）
    public void Open(string title, Func<List<GameObject>> items, GameObject? box, Action<GameObject> take, Action? store = null)
    {
        void Again() => Open(title, items, box, take, store);
        var now = items();
        var rows = new List<ListRow>();
        var keys = new List<(Keys, Action)>();
        void Add(ListRow row, Keys key)
        {
            rows.Add(row);
            keys.Add((key, row.Choose!));
        }
        if (TakeRow("全部拿走", "Tab", box, false, Again) is { } all) Add(all, Keys.Tab);
        if (TakeRow("拿平常會自動撿的", "F3", box, true, Again) is { } auto) Add(auto, Keys.F3);
        if (store != null) Add(new ListRow(null, "放東西進去", "F2", store), Keys.F2);
        var first = rows.Count + (byName ? 0 : 1);
        ListRow Item(GameObject o) => host.Row(o, () => take(o));
        if (byName) rows.AddRange(ItemSorting.ByName(now).Select(Item));
        else
            foreach (var (category, group) in ItemSorting.ByCategory(now))
            {
                var closed = collapsed.Contains(category);
                rows.Add(new ListRow(null, $"{(closed ? "[+]" : "[-]")} {category}", $"{group.Sum(o => o.Count)} 件　重 {group.Sum(o => o.Weight)}", () =>
                {
                    if (!collapsed.Remove(category)) collapsed.Add(category);
                    Again();
                }, Tint: Palette.Of(DfColor.Yellow)));
                if (!closed) rows.AddRange(group.Select(Item));
            }
        // 一開始亮著第一樣東西
        if (place.Selected < 0) place.Selected = first;
        host.Open(new WindowSpec($"{title}　[S]{(byName ? "名稱" : "分類")}", rows)
        {
            Place = place, Keys = keys, TitleKey = Keys.S, TitleAction = () => { byName = !byName; Begin(); Again(); },
        });
    }

    // 一次拿好幾樣的那一列（照 Qud 的 PickItem.TakeAll、TakeAuto）：裡面有別人的先問；本來不重、拿了會太重也先問。拿完就關掉
    private ListRow? TakeRow(string name, string key, GameObject? box, bool auto, Action back)
    {
        var list = Game.TakeAllOf(box, auto);
        if (list.Count == 0) return null;
        void Take() { host.Close(); Game.TakeAll(box, auto); host.Refresh(); }
        void Ask(string text, Action yes) => host.Open(WindowSpec.YesNo("確定嗎", text, yes, back, no: true));
        void AskWeight()
        {
            if (Game.TakeAllOverloads(box, auto)) Ask("這些拿了會超過負重上限。真的要拿嗎？", Take);
            else Take();
        }
        return new ListRow(null, name, $"{list.Sum(o => o.Count)} 件　重 {list.Sum(o => o.Weight)}　{key}", () =>
        {
            if (list.Any(Game.WouldOffend)) Ask("裡面有別人的東西，被看到會惹上麻煩。真的要拿嗎？", AskWeight);
            else AskWeight();
        });
    }
}
