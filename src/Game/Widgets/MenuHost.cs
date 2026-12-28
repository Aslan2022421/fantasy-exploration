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

    public ListRow Row(GameObject o, Action choose) { var name = Game.ShownName(o); return new(o.GetPart<Render>(), name, Describe(o), choose, Tint: TintOf(o), Colors: UiText.BadSuffix(name)); }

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
