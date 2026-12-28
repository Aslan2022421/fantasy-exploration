namespace FantasyExploration.Engine;

// 同伴自己換上比較好的裝備（照 Qud 的 Brain.PerformReequip）；算式照 PreciseWeaponScore、PreciseArmorScore、PreciseShieldScore、
// PreciseMissileWeaponScore，只留我們有的數值
public sealed partial class GameState
{
    private void Reequip(GameObject c)
    {
        if (c.GetPart<Body>() is not { } body || c.GetPart<Inventory>() is not { } bag) return;
        foreach (var slot in Body.Slots.Where(s => s.Id != Body.ThrownSlot))
        {
            // 主手挑武器，什麼都比空手好（Qud 的拳頭標了 UndesirableWeapon）；另一隻手沒有光源就拿火把，不然也挑武器
            var hand = slot.Type == "Hand";
            var now = body.In(slot.Id);
            // 主手拿著佔兩隻手的東西：另一隻手不換
            if (slot.Id == "LeftHand" && now != null && now == body.In("RightHand")) continue;
            var needsLight = slot.Id == "LeftHand" && now == null && !body.Equipped.Values.Any(o => o.HasPart<LightSource>());
            foreach (var item in bag.Objects.Where(o => !o.IsBroken && Body.SlotsFor(o).Contains(slot)).OrderByDescending(o => GearScore(o, c, slot)).ToList())
            {
                if (needsLight && item.HasPart<Torch>()) { Wear(c, body, bag, item, slot); break; }
                if (GearScore(item, c, slot) <= (now != null ? GearScore(now, c, slot) : hand ? double.MinValue : 0)) continue;
                // 另一隻手不為了佔兩隻手的武器換掉主手的
                if (slot.Id == "LeftHand" && Body.TakesBoth(item, slot.Id)) continue;
                Wear(c, body, bag, item, slot);
                break;
            }
        }
    }

    private void Wear(GameObject c, Body body, Inventory bag, GameObject item, BodySlot slot)
    {
        var one = item.Split(1);
        if (one == item) bag.Objects.Remove(item);
        foreach (var id in Body.TakesBoth(one, slot.Id) ? new[] { slot.Id, Body.OtherSlot(slot.Id)! } : new[] { slot.Id })
        {
            if (body.In(id) is not { } old) continue;
            body.Equipped.Remove(body.Equipped.First(kv => kv.Value == old).Key);
            bag.Add(old);
        }
        one.Holder = c;
        body.Equipped[slot.Id] = one;
        one.GetPart<Torch>()?.Moved();
        if (Witnessed(c)) Log.Add($"{c.Name}把{one.Name}裝備在{slot.Name}。");
    }

    private static double GearScore(GameObject o, GameObject who, BodySlot slot) =>
        o.HasPart<MissileWeapon>() ? BowScore(o, who) : o.HasPart<Shield>() ? ShieldScore(o) : slot.Type == "Hand" ? WeaponScore(o, who) : ArmorScore(o, who, slot);

    // 傷害（最小 × 2＋最大）× 穿透 × 命中率 ÷ 50
    private static double WeaponScore(GameObject o, GameObject who)
    {
        if (o.GetPart<MeleeWeapon>() is not { } w) return 0;
        double damage = w.MinDamage * 2 + w.MaxDamage;
        var penetration = w.PenBonus + Math.Min(who.StatMod(Stats.Strength), w.MaxStrengthBonus) - 1;
        var hit = Math.Clamp(50 + w.HitBonus * 5 + who.StatMod(Stats.Agility) * 5, 5, 100);
        var score = (penetration < 1 ? damage / 2 : damage * penetration) * hit / 50.0;
        if (w.UsesTwoSlots) score = score * 2 / 3;
        return score + 1 + (hit - 50) / 5.0;
    }

    // 箭的傷害算背包裡會射出去的那一種
    private static double BowScore(GameObject o, GameObject who)
    {
        var bow = o.GetPart<MissileWeapon>()!;
        var ammo = EnemyAmmo(who, bow)?.GetPart<Ammo>();
        double damage = ((ammo?.MinDamage ?? 0) + bow.MinDamageBonus) * 2 + (ammo?.MaxDamage ?? 0) + bow.MaxDamageBonus;
        var penetration = (ammo?.BasePenetration ?? 0) + bow.PenetrationBonus - 1;
        var hit = Math.Clamp(50 - bow.WeaponAccuracy + who.StatMod(bow.AimStat) * 3, 5, 100);
        var score = (penetration < 1 ? damage / 2 : damage * penetration) * hit / 50.0;
        if (bow.UsesTwoSlots) score = score * 4 / 5;
        return Math.Max(0.1, score + (hit - 50) / 5.0);
    }

    // 護甲值平方 × 20、閃避值平方 × 10，負的是 × 40、× 20；成對的部位除以 2；加屬性的一點 20，抗性一點 1
    private static double ArmorScore(GameObject o, GameObject who, BodySlot slot)
    {
        if (o.GetPart<Armor>() is not { } a) return 0;
        var pair = Body.Slots.Count(s => s.Type == slot.Type);
        double av = o.WornArmorValue / (double)pair, dv = a.DV / (double)pair + a.Agility * 0.5;
        double score = a.HeatResist + a.ColdResist + a.AcidResist + a.ElectricResist + a.Agility;
        score += av > 0 ? av * av * 20 : av * 40;
        score += dv > 0 ? dv * dv * 10 : dv * 20;
        if (o.GetPart<Relic>() is { } relic)
            foreach (var (stat, _, of) in Relic.StatBonuses) score += of(relic) * (stat.Contains("Resist") ? 1 : 10) * 2;
        return score;
    }

    private static double ShieldScore(GameObject o)
    {
        var s = o.GetPart<Shield>()!;
        double score = (s.AV > 0 ? s.AV * s.AV : 0) + (s.DV > 0 ? s.DV * s.DV : s.DV * 2);
        return s.WornOn == "Hand" ? score : score * 5 / 4;
    }
}
