namespace FantasyExploration.Engine;

// 做一座遺跡的遺物（照 Qud 的 RelicGenerator）：同階的裝備當底，加一項普通加成（ApplyBasicBestowal），
// 再照遺跡的種類加一項（ApplyElementBestowal 裡對應的屬性與抗寒），另外專門對付毀掉那裡的那一種（ModFactionSlayer）。不擲附加特性
public static class Relics
{
    // 普通加成成功時生命多 100，價值 500＋150×階級
    private const int ExtraHitpoints = 100, BaseValue = 500, ValuePerTier = 150;

    public static GameObject Create(Ruin ruin, Random rng)
    {
        var o = GameObjectFactory.Create(ruin.Relic, rng, ruin.Tier, mods: false);
        var relic = o.AddPart(new Relic { Ruin = ruin.Name, Story = $"出自{ruin.Name}。{ruin.Facts[Ruin.FamedFact].Text}" });
        relic.Extra = Bestow(o, relic, rng);
        var bonus = AttributeBonus(ruin.Tier, rng);
        switch (ruin.Kind)
        {
            case RuinKind.Castle: relic.Strength += bonus; break;
            case RuinKind.Tower: relic.Intelligence += bonus; break;
            case RuinKind.Temple: relic.Perception += bonus; break;
            case RuinKind.Tomb: relic.ColdResist += ResistanceBonus(ruin.Tier, rng); break;
            case RuinKind.Town: relic.Charisma += bonus; break;
            default: relic.Constitution += bonus; break;
        }
        if (ruin.Fate != RuinFate.Abandoned) (relic.Prey, relic.SlayPercent) = (ruin.Enemy, ruin.Tier);
        var look = o.GetPart<Render>()!;
        (look.DisplayName, look.Color) = (ruin.RelicName, DfColor.LightMagenta);
        if (o.GetStat(Stats.Hitpoints) is { } hp) hp.BaseValue += ExtraHitpoints;
        if (o.GetPart<Commerce>() is { } price) price.Value = BaseValue + ValuePerTier * ruin.Tier;
        o.Tags["Important"] = "1";
        return o;
    }

    // GetAttributeBonusFromRelicTier、GetResistanceBonusFromRelicTier
    public static int AttributeBonus(int tier, Random rng) => (tier <= 4 ? 1 : 3) + rng.Next(2);
    public static int ResistanceBonus(int tier, Random rng) => rng.Next(20, 31) + (tier >= 4 ? (tier - 4) * 20 : 0);

    // 普通加成：每一種擲一項，我們沒有的（心靈護甲、移動速度、射速、穿過生物、格擋率這些）不在裡面。回傳怎麼寫
    private static string Bestow(GameObject o, Relic relic, Random rng)
    {
        if (o.GetPart<MissileWeapon>() is { } bow)
            switch (rng.Next(4))
            {
                case 0: bow.PenetrationBonus++; return "穿透 +1";
                case 1: bow.MaxDamageBonus += 2; return "最大傷害 +2";
                case 2: bow.MinDamageBonus++; bow.MaxDamageBonus++; return "傷害 +1";
                default:
                    var less = Math.Min(bow.WeaponAccuracy, rng.Next(5, 11));
                    bow.WeaponAccuracy -= less;
                    return $"每發少偏 {less} 度";
            }
        if (o.GetPart<Shield>() is { } shield)
        {
            if (shield.DV >= 0 || rng.Next(2) == 0) { shield.AV++; return "格擋時護甲值 +1"; }
            var more = shield.DV < -1 && rng.Next(2) == 0 ? 2 : 1;
            shield.DV += more;
            return $"閃避值 +{more}";
        }
        if (o.GetPart<Armor>() is { } armor)
            switch (rng.Next(12))
            {
                case 0: armor.DV++; return "閃避值 +1";
                case 1: armor.AV++; return "護甲值 +1";
                case 2: relic.AcidResist += 10; return "";
                case 3: relic.ColdResist += 10; return "";
                case 4: relic.HeatResist += 10; return "";
                case 5: relic.ElectricResist += 10; return "";
                case 6: relic.Strength++; return "";
                case 7: relic.Agility++; return "";
                case 8: relic.Constitution++; return "";
                case 9: relic.Intelligence++; return "";
                case 10: relic.Perception++; return "";
                default: relic.Charisma++; return "";
            }
        var weapon = o.GetPart<MeleeWeapon>()!;
        switch (rng.Next(5))
        {
            // 骰子大兩面、傷害加一
            case 0:
                if (System.Text.RegularExpressions.Regex.Match(weapon.Damage, @"^(\d+d)(\d+)(.*)$") is { Success: true } dice) weapon.Damage = $"{dice.Groups[1]}{int.Parse(dice.Groups[2].Value) + 2}{dice.Groups[3]}";
                else weapon.MaxDamage += 2;
                return "最大傷害提高";
            case 1:
                if (System.Text.RegularExpressions.Regex.Match(weapon.Damage, @"^(\d+d\d+)\+?(\d*)$") is { Success: true } plus) weapon.Damage = $"{plus.Groups[1]}+{(plus.Groups[2].Value == "" ? 0 : int.Parse(plus.Groups[2].Value)) + 1}";
                else { weapon.MinDamage++; weapon.MaxDamage++; }
                return "傷害 +1";
            case 2: weapon.MaxStrengthBonus += 3; return "力量加成上限 +3";
            case 3: weapon.HitBonus += 2; return "命中率 +10%";
            default: weapon.PenBonus++; return "穿透 +1";
        }
    }
}
