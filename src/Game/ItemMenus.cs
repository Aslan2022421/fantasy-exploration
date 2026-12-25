using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 選單共用的東西：現在這一局、開視窗、關視窗、重畫地圖與右欄、問一個數字、開交易畫面、開裝備頁（給它第幾個分頁）、把選項存起來；SheetSize 是角色面板的寬高
internal sealed record MenuHost(Func<GameState> State, Action<WindowSpec> Open, Action Close, Action Refresh, Action<NumberSpec> Ask, Action<TextSpec> AskText, Action<GameObject> OpenTrade, Action<int> OpenGear, Action SaveSettings, SadRogue.Primitives.Point SheetSize)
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
            + (wielder == null ? $"力量上限 {w.MaxStrengthBonus}" : $"力量加成最多 +{w.MaxStrengthBonus}（你有 {wielder.StatMod(Stats.Strength):+0;-0;+0}）")
            + (w.PenBonus == 0 ? "" : $"　穿透 {w.PenBonus:+0;-0}") + (w.UsesTwoSlots ? "　要兩隻手拿" : ""));
        if (wielder != null && o.GetPart<DiggingTool>() is { } dig) parts.Add($"對牆的穿透 +{dig.PenetrationBonus}　打穿 {dig.HitsRequired} 下打壞牆");
        if (o.GetPart<MissileWeapon>() is { } m)
            parts.Add($"每發多偏 {m.WeaponAccuracy} 度" + (wielder == null ? "" : $"（正負）{(m.PenetrationStat == Stats.Strength ? "　力量加進穿透（上限看箭）" : "")}"));
        if (o.GetPart<Ammo>() is { } am)
            parts.Add($"傷害 {am.MinDamage}～{am.MaxDamage}　穿透上限 {am.BasePenetration + am.StrengthPenetration}");
        if (o.GetPart<ThrownWeapon>() is { } tw && (wielder != null || !o.HasPart<MeleeWeapon>())) parts.Add($"投擲傷害 {tw.MinDamage}～{tw.MaxDamage}　穿透上限 {tw.Penetration + tw.PenetrationBonus}");
        if (o.GetPart<Armor>() is { } a) parts.Add($"護甲值 {o.WornArmorValue:+0;-0;0}{(a.DV == 0 ? "" : $"　閃避值 {a.DV:+0;-0}")}{(wielder == null ? "" : string.Concat(a.BonusTexts.Select(t => "　" + t)))}");
        if (o.GetPart<Shield>() is { } s) parts.Add($"格擋時護甲值 {s.AV:+0;-0;0}　閃避值 {s.DV:+0;-0;0}");
        parts.Add($"重 {o.Weight}");
        return string.Join("　", parts);
    }

    // 名字放不下時省略附加特性，只留本名：「…鋼長劍」
    public static string Fit(string name, GameObject o, int room) =>
        UiText.Width(name) > room && o.GetPart<ItemMods>()?.Prefix is { Length: > 0 } prefix && name.StartsWith(prefix) ? "…" + name[prefix.Length..] : name;

    // 附加特性與遺物的加成，一個一行；沒有就是空的
    public static IEnumerable<string> ModLines(GameObject o) => (o.GetPart<ItemMods>()?.Lines ?? Enumerable.Empty<string>()).Concat(o.GetPart<Relic>()?.Lines ?? Enumerable.Empty<string>());
}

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
        void Ask(string text, Action yes) => host.Open(WindowSpec.YesNo("確定嗎", text, yes, back, no: true));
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
        var rows = Body.EquipSlotsFor(o).SelectMany(s => EquipRows(s, o)).ToList();
        rows.AddRange(PartActions(o));
        rows.Add(new ListRow(null, "丟下", "", () => DropItem(o, CharacterSheet.EquipmentPage, () => OpenItem(o))));
        host.Open(new WindowSpec(Game.DisplayName(o), rows) { Text = About(o), Back = () => openSheet(CharacterSheet.EquipmentPage) });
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
        $"{o.Description}\n{MenuHost.Describe(o, Game.Player)}{string.Concat(MenuHost.ModLines(o).Select(l => "\n" + l))}{(Game.NoteOf(o) is { } note ? $"\n筆記：{note}" : "")}".Trim();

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

    private string LoadoutSummary(Loadout loadout)
    {
        var worn = Body.Slots.Where(s => loadout.Slots.ContainsKey(s.Id))
            .Select(s => $"{s.Name}：{loadout.NameAt(s.Id, Game)}");
        return string.Join("　", worn);
    }

    // 裝備組（T2）：存成一組、換上哪一組
    public void OpenLoadouts()
    {
        var rows = Game.Loadouts.Select(l => new ListRow(null, l.Name, "", () => OpenLoadout(l))).ToList();
        rows.Add(new ListRow(null, "把現在身上的存成一組", "", () => { Game.SaveLoadout(); OpenLoadouts(); }));
        host.Open(new WindowSpec("裝備組", rows) { Back = () => openSheet(CharacterSheet.EquipmentPage) });
    }

    private void OpenLoadout(Loadout loadout) => host.Open(new WindowSpec(loadout.Name, new List<ListRow>
    {
        new(null, "換上", "", () => { Game.EquipLoadout(loadout); Done(CharacterSheet.EquipmentPage); }),
        new(null, "覆蓋成現在身上的裝備", "", () => { Game.OverwriteLoadout(loadout); Done(CharacterSheet.EquipmentPage); }),
        new(null, "刪除", "", () => { Game.DeleteLoadout(loadout); OpenLoadouts(); }),
    }) { Text = LoadoutSummary(loadout), Back = OpenLoadouts });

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
        var rows = Game.Bag.Objects.Where(o => o != old && !o.IsBroken && Body.EquipSlotsFor(o).Contains(s))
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
        var rows = Game.Bag.Objects.Where(o => !o.IsBroken && Body.EquipSlotsFor(o).Contains(s)).Select(o => host.Row(o, () =>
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
