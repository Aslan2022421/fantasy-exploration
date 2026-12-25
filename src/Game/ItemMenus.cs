using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 選單共用的東西：現在這一局、開視窗、關視窗、重畫地圖與右欄、問一個數字、開交易畫面
internal sealed record MenuHost(Func<GameState> State, Action<WindowSpec> Open, Action Close, Action Refresh, Action<NumberSpec> Ask, Action<TextSpec> AskText, Action<GameObject> OpenTrade)
{
    public GameState Game => State();

    // 一疊的先問要幾個（預設全部），只有一個就直接做
    public void AskCount(string title, GameObject o, Action<int> done, Action back)
    {
        if (o.Count == 1) done(1);
        else Ask(new NumberSpec(title, o.Count, o.Count, done, back));
    }

    // 不寫數量的名字
    public static string PlainName(GameObject o) => o.BaseName;

    public ListRow Row(GameObject o, Action choose) => new(o.GetPart<Render>(), Game.DisplayName(o), Describe(o), choose, Tint: TintOf(o));

    // 遺物的名字是洋紅色（Qud 的 M），其他照平常
    public static SadRogue.Primitives.Color? TintOf(GameObject o) => o.HasPart<Relic>() ? Palette.OfQud('M') : null;

    // 一樣東西的數字。清單裡一行放不下，寫短的；wielder 有值時（選了那一樣東西）寫全，力量加成連他現在有多少一起寫
    public static string Describe(GameObject o, GameObject? wielder = null)
    {
        var parts = new List<string>();
        if (o.GetPart<MeleeWeapon>() is { } w) parts.Add($"傷害 {w.MinDamage}～{w.MaxDamage}　"
            + (wielder == null ? $"力量上限 {w.MaxStrengthBonus}" : $"力量加成最多 +{w.MaxStrengthBonus}（你有 {w.StatModOf(wielder):+0;-0;+0}）")
            + (w.PenBonus == 0 ? "" : $"　穿透 {w.PenBonus:+0;-0}") + (w.UsesTwoSlots ? "　要兩隻手拿" : "") + (wielder == null ? "" : $"　{WeaponKinds.Text(WeaponKinds.Of(o))}"));
        if (wielder != null && o.GetPart<DiggingTool>() is { } dig) parts.Add($"對牆的穿透 +{dig.PenetrationBonus}　打穿 {dig.HitsRequired} 下打壞牆");
        if (o.GetPart<MissileWeapon>() is { } m)
            parts.Add($"每發多偏 {m.WeaponAccuracy} 度" + (wielder == null ? "" : $"（正負）{(m.PenetrationStat == Stats.Strength ? "　力量加進穿透（上限看箭）" : "")}"));
        // 遺物的弓寫在自己的加成裡，這裡不重複
        if (wielder != null && !o.HasPart<Relic>() && o.GetPart<MissileWeapon>() is { MaxDamageBonus: > 0 } strong)
            parts.Add($"箭的穿透 +{strong.PenetrationBonus}　傷害多 {strong.MinDamageBonus}～{strong.MaxDamageBonus}");
        if (o.GetPart<Ammo>() is { } am)
            parts.Add($"傷害 {am.MinDamage}～{am.MaxDamage}　穿透上限 {am.BasePenetration + am.StrengthPenetration}");
        if (o.GetPart<ThrownWeapon>() is { } tw && (wielder != null || !o.HasPart<MeleeWeapon>())) parts.Add($"投擲傷害 {tw.MinDamage}～{tw.MaxDamage}　穿透上限 {tw.Penetration + tw.PenetrationBonus}");
        if (o.GetPart<Armor>() is { } a) parts.Add($"護甲值 {o.WornArmorValue:+0;-0;0}{(a.DV == 0 ? "" : $"　閃避值 {a.DV:+0;-0}")}{(wielder == null ? "" : string.Concat(a.BonusTexts.Select(t => "　" + t)))}");
        if (o.GetPart<Shield>() is { } s) parts.Add($"格擋時護甲值 {s.AV:+0;-0;0}　閃避值 {s.DV:+0;-0;0}");
        if (wielder != null && o.GetPart<ReflectDamage>() is { } r) parts.Add($"彈回 {r.Percent}% 傷害");
        if (wielder != null && o.GetPart<LightSource>() is { } l) parts.Add($"照亮 {l.Radius} 格");
        if (wielder != null && o.BlueprintTag("Greased") != null) parts.Add("穿著不會卡住");
        parts.Add($"重 {o.Weight}");
        return string.Join("　", parts);
    }

    // 名字放不下時省略附加特性，只留本名：「…鋼長劍」
    public static string Fit(string name, GameObject o, int room) =>
        UiText.Width(name) > room && o.GetPart<ItemMods>()?.Prefix is { Length: > 0 } prefix && name.StartsWith(prefix) ? "…" + name[prefix.Length..] : name;

    // 附加特性與遺物的加成，一個一行；沒有就是空的
    public static IEnumerable<string> ModLines(GameObject o) => (o.GetPart<ItemMods>()?.Lines ?? Enumerable.Empty<string>()).Concat(o.GetPart<Relic>()?.Lines ?? Enumerable.Empty<string>());
}

// 物品的選單：撿（G）、物品欄與裝備兩頁的內容、對一樣東西做什麼
internal sealed class ItemMenus(MenuHost host, Action<int> openSheet, Action<GameObject, ObjectAction> startAction)
{
    private GameState Game => host.Game;

    // 腳下只有一樣就直接撿；好幾樣就列出來選，撿完還有就繼續列
    public void PickUp()
    {
        var here = Game.TakeableHere;
        if (here.Count == 0) Game.Log.Add("這裡沒有東西可以撿。");
        if (here.Count == 1) Take(here[0]);
        if (here.Count == 0) host.Refresh();
        if (here.Count <= 1) return;
        PickUpList();
    }

    // 走動作選單的那一條路，別人的東西才會先問
    private void Take(GameObject o) => startAction(o, Game.ActionsFor(o).First(a => a.Command == Physics.Take));

    // 「全部拿走」那一列（V10，撿東西與開箱共用）：裡面有別人的先問；本來不重、拿了會太重也先問（照 Qud 的 PickItem.TakeAll）。
    // 拿完就關掉
    public static IEnumerable<ListRow> TakeAllRow(MenuHost host, GameObject? box, Action back)
    {
        var list = host.Game.TakeAllOf(box);
        if (list.Count == 0) yield break;
        void Take() { host.Close(); host.Game.TakeAll(box); host.Refresh(); }
        void Ask(string text, Action yes) => host.Open(new WindowSpec("確定嗎", new List<ListRow> { new(null, "是", "", yes), new(null, "否", "Esc", back) })
            { Text = text, Back = back });
        void AskWeight()
        {
            if (host.Game.TakeAllOverloads(box)) Ask("全部拿走會超過負重上限。真的要拿嗎？", Take);
            else Take();
        }
        yield return new ListRow(null, "全部拿走", $"{list.Sum(o => o.Count)} 件　重 {list.Sum(o => o.Weight)}", () =>
        {
            if (list.Any(host.Game.WouldOffend)) Ask("裡面有別人的東西，被看到會惹上麻煩。真的要全部拿走嗎？", AskWeight);
            else AskWeight();
        });
    }

    private void PickUpList() => host.Open(new WindowSpec("撿起什麼？", TakeAllRow(host, null, PickUpList).Concat(Game.TakeableHere.Select(o => host.Row(o, () =>
    {
        if (Game.WouldOffend(o)) { Take(o); return; }
        Game.PickUp(o);
        host.Refresh();
        if (!Game.PlayerDead && Game.TakeableHere.Count > 0) PickUpList(); else host.Close();
    }))).ToList()));

    public string Weight => $"負重 {Game.Player.CarriedWeight}/{Game.Player.MaxCarriedWeight}";

    // 物品欄怎麼排、哪些分類收合起來：記到關遊戲為止
    public bool SortByName { get; private set; }
    private readonly HashSet<string> collapsed = new();

    public void ToggleSort() => SortByName = !SortByName;

    // 照分類排時分類自己一行，寫件數與重量，選了收合或展開
    public List<ListRow> InventoryRows()
    {
        ListRow Item(GameObject o) => host.Row(o, () => OpenItem(o));
        var rows = new List<ListRow>();
        if (SortByName) rows.AddRange(ItemSorting.ByName(Game.Bag.Objects).Select(Item));
        else
            foreach (var (category, group) in ItemSorting.ByCategory(Game.Bag.Objects))
            {
                var closed = collapsed.Contains(category);
                rows.Add(new ListRow(null, $"{(closed ? "[+]" : "[-]")} {category}", $"{group.Sum(o => o.Count)} 件　重 {group.Sum(o => o.Weight)}", () =>
                {
                    if (!collapsed.Remove(category)) collapsed.Add(category);
                    openSheet(CharacterSheet.InventoryPage);
                }, Tint: Palette.Of(DfColor.Yellow)));
                if (!closed) rows.AddRange(group.Select(Item));
            }
        if (rows.Count == 0) rows.Add(new ListRow(null, "沒有東西", "", null, Dim: true));
        return rows;
    }

    // 背包裡的一樣東西：裝備到能放的部位，或丟下（重要的先問）
    private void OpenItem(GameObject o)
    {
        // 只是拿在手上的排在後面，常用的先看到
        var slots = Body.EquipSlotsFor(o).ToLookup(s => s.Type != "Hand" || Body.Suggests(o, s));
        var rows = slots[true].SelectMany(s => EquipRows(s, o)).ToList();
        rows.AddRange(PartActions(o));
        rows.AddRange(slots[false].SelectMany(s => EquipRows(s, o)));
        rows.Add(new ListRow(null, "丟下", "", () => DropItem(o, CharacterSheet.InventoryPage, () => OpenItem(o))));
        host.Open(new WindowSpec(Game.DisplayName(o), rows) { Text = About(o), Back = () => openSheet(CharacterSheet.InventoryPage) });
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
            Done(CharacterSheet.InventoryPage);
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

    private void Confirm(string text, Action yes, Action no) => host.Open(new WindowSpec("確定嗎", new List<ListRow>
    {
        new(null, "是", "", yes),
        new(null, "否", "Esc", no),
    }) { Text = text, Back = no });

    // 零件加的動作（喝、倒、封口、看狀態、標記重要、筆記……）；裝備在哪個部位物品欄自己列，這裡不重複
    private IEnumerable<ListRow> PartActions(GameObject o) =>
        Game.ActionsFor(o).Where(a => !a.Command.StartsWith(Physics.EquipAtPrefix))
            .Select(a => new ListRow(null, a.Text, "", () => startAction(o, a)));

    private string About(GameObject o) =>
        $"{o.Description}\n{MenuHost.Describe(o, Game.Player)}{string.Concat(MenuHost.ModLines(o).Select(l => "\n" + l))}{(Game.NoteOf(o) is { } note ? $"\n筆記：{note}" : "")}".Trim();

    // 換下哪一件，以及差在哪；一樣好就只寫換下誰
    private List<string> Replaces(BodySlot s, GameObject now) =>
        Game.Body.In(s.Id) is not { } old ? AlsoFreed(s, now).ToList() : GearCompare.Changes(old, now, s).Prepend($"換下{old.Name}").Concat(AlsoFreed(s, now)).ToList();

    // 要兩隻手拿的東西，成對那一格原本的也會換下
    private IEnumerable<string> AlsoFreed(BodySlot s, GameObject now)
    {
        if (Body.TakesBoth(now, s.Id) && Game.Body.In(Body.OtherSlot(s.Id)!) is { } other && other != Game.Body.In(s.Id)) yield return $"也換下{other.Name}";
    }

    public List<ListRow> EquipmentRows()
    {
        var rows = Body.Slots.Select(s => Game.Body.In(s.Id) is { } o
            ? new ListRow(o.GetPart<Render>(), $"{s.Name}　{Game.DisplayName(o)}", MenuHost.Describe(o), () => OpenWorn(s, o), Tint: MenuHost.TintOf(o))
            : new ListRow(new Render { RenderString = " " }, $"{s.Name}　—", "", () => OpenFitting(s))).ToList();
        // 裝備組（T2）：存成一組、換上哪一組
        rows.Add(new ListRow(null, "存成一組", Game.Loadouts.Count == 0 ? "" : $"現在有 {Game.Loadouts.Count} 組", () =>
        {
            Game.SaveLoadout();
            Done(CharacterSheet.EquipmentPage);
        }));
        rows.Add(new ListRow(null, "換上哪一組", Game.Loadouts.Count == 0 ? "還沒有存的組" : "",
            Game.Loadouts.Count == 0 ? null : OpenLoadouts, Dim: Game.Loadouts.Count == 0));
        return rows;
    }

    private string LoadoutSummary(Loadout loadout)
    {
        var worn = Body.Slots.Where(s => loadout.Slots.ContainsKey(s.Id))
            .Select(s => $"{s.Name}：{loadout.NameAt(s.Id, Game)}");
        return string.Join("　", worn);
    }

    private void OpenLoadouts()
    {
        var rows = Game.Loadouts.Select(l => new ListRow(null, l.Name, LoadoutSummary(l), () => OpenLoadout(l))).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "還沒有存的裝備組", "", null, Dim: true));
        host.Open(new WindowSpec("換上哪一組", rows) { Back = () => openSheet(CharacterSheet.EquipmentPage) });
    }

    private void OpenLoadout(Loadout loadout) => host.Open(new WindowSpec(loadout.Name, new List<ListRow>
    {
        new(null, "換上", LoadoutSummary(loadout), () => { Game.EquipLoadout(loadout); Done(CharacterSheet.EquipmentPage); }),
        new(null, "覆蓋成現在身上的裝備", "", () => { Game.OverwriteLoadout(loadout); Done(CharacterSheet.EquipmentPage); }),
        new(null, "刪除", "", () => { Game.DeleteLoadout(loadout); OpenLoadouts(); }),
    }) { Back = OpenLoadouts });

    private void OpenWorn(BodySlot s, GameObject o) => host.Open(new WindowSpec(Game.DisplayName(o), new List<ListRow>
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
