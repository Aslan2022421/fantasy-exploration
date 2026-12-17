using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 物品的選單內容：撿（G）、物品欄（I）、裝備（E）。每一層是一個清單視窗，open 換上新的一層，refresh 重畫地圖與右欄。
// 沒花時間的事情只要 refresh；花時間的（撿、裝備）做完也是同一個 refresh
internal sealed class ItemMenus(Func<GameState> state, Action<string, List<ListRow>, Action?> open, Action close, Action refresh)
{
    private GameState Game => state();

    // 腳下只有一樣就直接撿；好幾樣就列出來選，撿完還有就繼續列
    public void PickUp()
    {
        var here = Game.TakeableHere;
        if (here.Count == 0)
        {
            Game.Log.Add("這裡沒有東西可以撿。");
            refresh();
            return;
        }
        if (here.Count == 1) { Take(here[0]); return; }
        PickUpList();
    }

    private void PickUpList() => open("撿起什麼？", Game.TakeableHere.Select(o => Row(o, () =>
    {
        Take(o);
        if (!Game.PlayerDead && Game.TakeableHere.Count > 0) PickUpList();
        else close();
    })).ToList(), null);

    private void Take(GameObject o)
    {
        Game.PickUp(o);
        refresh();
    }

    public void OpenInventory()
    {
        var rows = Game.Bag.Objects.Select(o => Row(o, () => OpenItem(o))).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有東西", "", null));
        open($"物品欄　負重 {Game.Player.CarriedWeight}／{Game.Player.MaxCarriedWeight}", rows, null);
    }

    // 背包裡的一樣東西：裝備到能放的部位，或丟下
    private void OpenItem(GameObject o)
    {
        var rows = Body.SlotsFor(o).Select(s => new ListRow(null, $"裝備在{s.Name}", Replaces(s), () =>
        {
            Game.Equip(o, s);
            refresh();
            After(OpenInventory);
        })).ToList();
        rows.Add(new ListRow(null, "丟下", "", () => { Game.Drop(o); refresh(); OpenInventory(); }));
        open($"{o.Name}　{Describe(o)}", rows, OpenInventory);
    }

    private string Replaces(BodySlot s) => Game.Body.In(s.Id) is { } old ? $"換下{old.Name}" : "";

    public void OpenEquipment()
    {
        var rows = Body.Slots.Select(s => Game.Body.In(s.Id) is { } o
            ? new ListRow(o.GetPart<Render>(), $"{s.Name}　{o.Name}", Describe(o), () => OpenWorn(s, o))
            : new ListRow(null, $"{s.Name}　—", "", () => OpenFitting(s))).ToList();
        open($"裝備　負重 {Game.Player.CarriedWeight}／{Game.Player.MaxCarriedWeight}", rows, null);
    }

    private void OpenWorn(BodySlot s, GameObject o) => open($"{o.Name}　{Describe(o)}", new List<ListRow>
    {
        new(null, "卸下", "", () => { Game.Unequip(s); refresh(); OpenEquipment(); }),
        new(null, "丟下", "", () => { Game.Drop(o); refresh(); OpenEquipment(); }),
    }, OpenEquipment);

    // 空的部位：列出背包裡能放在這裡的東西
    private void OpenFitting(BodySlot s)
    {
        var rows = Game.Bag.Objects.Where(o => Body.SlotsFor(o).Contains(s)).Select(o => Row(o, () =>
        {
            Game.Equip(o, s);
            refresh();
            After(OpenEquipment);
        })).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "背包裡沒有能裝備在這裡的東西", "", null));
        open($"裝備在{s.Name}", rows, OpenEquipment);
    }

    // 花時間的動作做完，冒險者還活著才回到清單
    private void After(Action next)
    {
        if (Game.PlayerDead) close(); else next();
    }

    private static ListRow Row(GameObject o, Action choose) => new(o.GetPart<Render>(), o.Name, Describe(o), choose);

    public static string Describe(GameObject o)
    {
        var parts = new List<string>();
        if (o.GetPart<MeleeWeapon>() is { } w) parts.Add($"傷害 {w.MinDamage}～{w.MaxDamage}　力量上限 {w.MaxStrengthBonus}");
        if (o.GetPart<Armor>() is { } a) parts.Add($"護甲值 {a.AV:+0;-0;0}{(a.DV == 0 ? "" : $"　閃避值 {a.DV:+0;-0}")}");
        if (o.GetPart<Shield>() is { } s) parts.Add($"格擋時護甲值 {s.AV:+0;-0;0}　閃避值 {s.DV:+0;-0;0}");
        parts.Add($"重 {o.GetPart<Physics>()?.Weight ?? 0}");
        return string.Join("　", parts);
    }
}
