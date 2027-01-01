using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 物品的選單：撿（G）、裝備頁（GearWindow）上做的事、對一樣東西做什麼
internal sealed class ItemMenus(MenuHost host, Action<int> openSheet, Action<GameObject, ObjectAction> startAction)
{
    public GameState Game => host.Game;
    public GearPlace Place { get; } = new();
    public void Refresh() => host.Refresh();

    // 腳下只有一樣就直接撿；好幾樣就列出來選，撿完還有就繼續列
    public void PickUp()
    {
        var here = Game.TakeableHere;
        if (here.Count == 0) Game.Log.Add("這裡沒有東西可以撿。");
        if (here.Count == 1) Take(here[0]);
        if (here.Count == 0) host.Refresh();
        if (here.Count <= 1) return;
        picks.Begin();
        PickUpList();
    }

    // 走動作選單的那一條路，別人的東西才會先問
    private void Take(GameObject o) => startAction(o, Game.ActionsFor(o).First(a => a.Command == Physics.Take));

    private readonly PickList picks = new(host);

    private void PickUpList() => picks.Open("撿起什麼？", () => Game.TakeableHere, null, o =>
    {
        if (Game.WouldOffend(o)) { Take(o); return; }
        Game.PickUp(o);
        host.Refresh();
        if (!Game.PlayerDead && Game.TakeableHere.Count > 0) PickUpList(); else host.Close();
    });

    public string Weight => $"負重 {Game.Player.CarriedWeight}/{Game.Player.MaxCarriedWeight}";

    // ---- 裝備頁的快速鍵與拖拉 ----

    // 人形圖與清單互換，跟選項一起存
    public void ToggleEquipmentView()
    {
        Game.Options.EquipmentAsList = !Game.Options.EquipmentAsList;
        host.SaveSettings();
        openSheet(CharacterSheet.EquipmentPage);
    }

    public void QuickDrop(GameObject o)
    {
        var back = () => openSheet(CharacterSheet.EquipmentPage);
        DropItem(o, CharacterSheet.EquipmentPage, back);
    }

    // 吃、喝、用：做得到第一個就做；做不到的沒有反應
    public void Quick(GameObject o, params string[] commands)
    {
        if (Game.ActionsFor(o).FirstOrDefault(a => commands.Contains(a.Command)) is { } action) startAction(o, action);
    }

    // 點兩下：穿戴用的直接穿上，吃的、喝的、藥、書這類直接用；都不是就列出能做什麼
    public void Use(GameObject o)
    {
        if (Game.SlotToFill(o) is { } slot)
        {
            Game.Equip(o, slot);
            Done(CharacterSheet.EquipmentPage);
        }
        else if (Game.ActionsFor(o).FirstOrDefault(a => Uses.Contains(a.Command)) is { } action) startAction(o, action);
        else OpenItem(o);
    }

    private static readonly string[] Uses = { Food.Eat, LiquidVolume.Drink, Tonic.Apply, Bandage.Apply, Salve.Apply, Schematic.LearnIt, Cookbook.Read, Book.Read };

    // 拖到部位：不能放那裡的不動；原本就在身上的先卸下
    public void MoveTo(GameObject o, BodySlot? from, BodySlot to)
    {
        if (from == to || !Body.EquipSlotsFor(o).Contains(to)) return;
        if (from != null) Game.Unequip(from);
        if (!Game.PlayerDead) Game.Equip(o, to);
        Done(CharacterSheet.EquipmentPage);
    }

    public void TakeOff(BodySlot from)
    {
        Game.Unequip(from);
        Done(CharacterSheet.EquipmentPage);
    }

    // 亮著背包裡的東西時，換上去差在哪
    public string ChangeText(GameObject o) => string.Concat(Body.SlotsFor(o).Select(s => (Slot: s, Changes: Replaces(s, o))).Where(c => c.Changes.Count > 0)
        .Select(c => $"　{c.Slot.Name}：{string.Join("　", c.Changes)}"));

    // 背包裡的一樣東西：裝備到能放的部位，或丟下（重要的先問）
    public void OpenItem(GameObject o)
    {
        // 只是拿在手上的排在後面，常用的先看到
        var slots = Body.EquipSlotsFor(o).ToLookup(s => s.Type != "Hand" || Body.Suggests(o, s));
        var rows = slots[true].SelectMany(s => EquipRows(s, o)).ToList();
        rows.AddRange(PartActions(o));
        rows.AddRange(slots[false].SelectMany(s => EquipRows(s, o)));
        rows.Add(new ListRow(null, "丟下", "", () => DropItem(o, CharacterSheet.EquipmentPage, () => OpenItem(o))));
        host.Open(new WindowSpec(Game.ShownName(o), rows) { Text = About(o), Back = () => openSheet(CharacterSheet.EquipmentPage) });
    }

    // 「裝備在哪裡」一列，右邊寫換下誰、差在哪；一行放不下就寫在下面幾行
    private IEnumerable<ListRow> EquipRows(BodySlot s, GameObject o)
    {
        var text = $"裝備在{s.Name}";
        var changes = Replaces(s, o);
        var detail = string.Join("　", changes);
        var fits = UiText.Width(text) + UiText.Width(detail) + 8 <= ListWindow.Cols;
        yield return new ListRow(null, text, fits ? detail : "", () =>
        {
            Game.Equip(o, s);
            Done(CharacterSheet.EquipmentPage);
        });
        if (fits) yield break;
        // 換行只斷在兩項之間
        var line = "";
        foreach (var change in changes)
        {
            if (line != "" && UiText.Width(line) + UiText.Width(change) + 2 > ListWindow.Cols - 8)
            {
                yield return new ListRow(null, "    " + line, "", null, Dim: true);
                line = "";
            }
            line += (line == "" ? "" : "　") + change;
        }
        yield return new ListRow(null, "    " + line, "", null, Dim: true);
    }

    // 丟下：重要的東西先問一次；一疊的再問幾個
    private void DropItem(GameObject o, int page, Action back)
    {
        void DoDrop() => host.AskCount($"要丟下幾個{MenuHost.PlainName(o)}？", o,
            n => { Game.Drop(o, n); Done(page); }, back);
        if (o.IsImportant) Confirm($"{o.BaseName}很重要。真的要丟下嗎？", DoDrop, back);
        else DoDrop();
    }

    private void Confirm(string text, Action yes, Action no) => host.Open(WindowSpec.YesNo("確定嗎", text, yes, no, no: true));

    // 零件加的動作（喝、倒、封口、看狀態、標記重要、筆記……）；裝備在哪個部位物品欄自己列，這裡不重複
    private IEnumerable<ListRow> PartActions(GameObject o) =>
        Game.ActionsFor(o).Where(a => !a.Command.StartsWith(Physics.EquipAtPrefix))
            .Select(a => new ListRow(null, a.Text, "", () => startAction(o, a)));

    private string About(GameObject o) =>
        $"{o.Description}\n{MenuHost.Describe(o, Game.Player)}{string.Concat(MenuHost.ModLines(o).Select(l => "\n" + l))}{(Game.DeliveryTextOf(o) is { Length: > 0 } delivery ? "\n" + delivery : "")}{(Game.NoteOf(o) is { } note ? $"\n筆記：{note}" : "")}".Trim();

    // 換下哪一件，以及差在哪；一樣好就只寫換下誰
    private List<string> Replaces(BodySlot s, GameObject now) =>
        Game.Body.In(s.Id) is not { } old ? AlsoFreed(s, now).ToList() : GearCompare.Changes(old, now, s).Prepend($"換下{old.Name}").Concat(AlsoFreed(s, now)).ToList();

    // 要兩隻手拿的東西，成對那一格原本的也會換下
    private IEnumerable<string> AlsoFreed(BodySlot s, GameObject now)
    {
        if (Body.TakesBoth(now, s.Id) && Game.Body.In(Body.OtherSlot(s.Id)!) is { } other && other != Game.Body.In(s.Id)) yield return $"也換下{other.Name}";
    }

    public void OpenSlot(BodySlot s)
    {
        if (Game.Body.In(s.Id) is { } o) OpenWorn(s, o); else OpenFitting(s);
    }

    private void OpenWorn(BodySlot s, GameObject o) => host.Open(new WindowSpec(Game.ShownName(o), new List<ListRow>
    {
        new(null, "卸下", "", () => { Game.Unequip(s); Done(CharacterSheet.EquipmentPage); }),
        new(null, "換下", "卸下後選別的裝上", () => UnequipAndChoose(s, o)),
        new(null, "丟下", "", () => DropItem(o, CharacterSheet.EquipmentPage, () => Done(CharacterSheet.EquipmentPage))),
    }.Concat(PartActions(o)).ToList()) { Text = About(o), Back = () => openSheet(CharacterSheet.EquipmentPage) });

    // 卸下之後馬上列出能裝在那個部位的其他東西（T6）
    private void UnequipAndChoose(BodySlot s, GameObject old)
    {
        Game.Unequip(s);
        var rows = Game.Bag.Objects.Where(o => o != old && !o.IsBusted && Body.Suggests(o, s))
            .Select(o => host.Row(o, () => { Game.Equip(o, s); Done(CharacterSheet.EquipmentPage); })).ToList();
        if (rows.Count == 0)
        {
            Game.Log.Add($"背包裡沒有其他能裝備在{s.Name}的東西。");
            Done(CharacterSheet.EquipmentPage);
            return;
        }
        host.Open(new WindowSpec($"裝備在{s.Name}", rows) { Back = () => Done(CharacterSheet.EquipmentPage) });
    }

    // 空的部位：列出背包裡能放在這裡的東西
    private void OpenFitting(BodySlot s)
    {
        var rows = Game.Bag.Objects.Where(o => !o.IsBusted && Body.Suggests(o, s)).Select(o => host.Row(o, () =>
        {
            Game.Equip(o, s);
            Done(CharacterSheet.EquipmentPage);
        })).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "背包裡沒有能裝備在這裡的東西", "", null, Dim: true));
        host.Open(new WindowSpec($"裝備在{s.Name}", rows) { Back = () => openSheet(CharacterSheet.EquipmentPage) });
    }

    // 做完一件事：重畫，冒險者還活著就回到原本那一頁
    private void Done(int page)
    {
        host.Refresh();
        if (Game.PlayerDead) host.Close(); else openSheet(page);
    }
}
