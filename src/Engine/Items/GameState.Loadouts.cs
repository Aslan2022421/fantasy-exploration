namespace FantasyExploration.Engine;

// 裝備組（D7-9、T2，照 Qud 的 EquipmentSets）：記下每個部位穿的是哪一種藍圖、有哪些附加特性，跟著存檔走。
// 換上時從背包找同一種東西，附加特性一樣的優先，找不到的部位維持原樣並寫出缺什麼；不花時間
public sealed class Loadout
{
    public string Name { get; set; } = "";
    public Dictionary<string, string> Slots { get; set; } = new();
    // 部位 → 附加特性（ItemMods.List），遺物記它的名字（RelicMark 開頭）；都沒有的不記
    public Dictionary<string, string> Mods { get; set; } = new();

    public const string RelicMark = "relic:";

    // 那個部位記的是什麼，寫給人看的名字
    public string NameAt(string slot, GameState game) => Mods.GetValueOrDefault(slot, "") is var mods && mods.StartsWith(RelicMark)
        ? mods[RelicMark.Length..] : ItemMods.PrefixOf(mods) + game.NameOf(Slots[slot]);
}

public sealed partial class GameState
{
    public List<Loadout> Loadouts { get; } = new();
    internal void RestoreLoadouts(IEnumerable<Loadout> loadouts) => Loadouts.AddRange(loadouts);

    private Dictionary<string, string> CurrentOutfit() =>
        Body.Equipped.ToDictionary(kv => kv.Key, kv => kv.Value.Blueprint);

    private Dictionary<string, string> CurrentMods() =>
        Body.Equipped.Where(kv => ModsOn(kv.Value) != "").ToDictionary(kv => kv.Key, kv => ModsOn(kv.Value));

    private static string ModsOn(GameObject o) => o.HasPart<Relic>() ? Loadout.RelicMark + o.PlainName : o.GetPart<ItemMods>()?.List ?? "";

    private string NextLoadoutName()
    {
        for (var n = 1; ; n++)
            if (Loadouts.All(l => l.Name != $"第 {n} 組")) return $"第 {n} 組";
    }

    // 把身上的裝備存成一組，名字照序號「第 1 組」
    public Loadout SaveLoadout()
    {
        var loadout = new Loadout { Name = NextLoadoutName(), Slots = CurrentOutfit(), Mods = CurrentMods() };
        Loadouts.Add(loadout);
        Log.Add($"你把現在的裝備存成「{loadout.Name}」。");
        return loadout;
    }

    // 用身上的裝備蓋掉這一組
    public void OverwriteLoadout(Loadout loadout)
    {
        (loadout.Slots, loadout.Mods) = (CurrentOutfit(), CurrentMods());
        Log.Add($"你把「{loadout.Name}」換成現在身上的裝備。");
    }

    public void DeleteLoadout(Loadout loadout)
    {
        if (!Loadouts.Remove(loadout)) return;
        Log.Add($"你刪除了裝備組「{loadout.Name}」。");
    }

    // 換上這一組：每個部位從背包找同一種藍圖（壞的、生鏽的不能裝），找不到就維持原樣並寫出缺什麼；不花時間
    public void EquipLoadout(Loadout loadout)
    {
        if (PlayerDead) return;
        var missing = new List<string>();
        foreach (var (slotId, blueprint) in loadout.Slots)
        {
            if (Body.Slots.FirstOrDefault(s => s.Id == slotId) is not { } slot) continue;
            var mods = loadout.Mods.GetValueOrDefault(slotId, "");
            // 身上已經是同一種：附加特性也一樣、或背包裡沒有更合的，就不用換
            if (Body.In(slot.Id) is { } worn && worn.Blueprint == blueprint && !worn.IsBusted
                && (ModsOn(worn) == mods || FromBag() is not { } better || ModsOn(better) != mods)) continue;
            var item = FromBag();
            // 背包裡沒有，但裝在別的部位、而那個部位這一組要換成別的（左右手對調）：先拿下來再裝
            if (item == null && Body.Equipped.FirstOrDefault(kv => kv.Key != slot.Id && kv.Value.Blueprint == blueprint && !kv.Value.IsBusted
                    && loadout.Slots.TryGetValue(kv.Key, out var wanted) && wanted != blueprint) is { Key: not null } other)
            {
                Body.Equipped.Remove(other.Key);
                Bag.Add(other.Value);
                item = FromBag();
            }
            if (item == null || !EquipFromBag(item, slot))
            {
                missing.Add($"{slot.Name}（{loadout.NameAt(slotId, this)}）");
            }

            GameObject? FromBag() => Bag.Objects.Where(o => o.Blueprint == blueprint && !o.IsBusted && Body.EquipSlotsFor(o).Contains(slot))
                .OrderByDescending(o => ModsOn(o) == mods).FirstOrDefault();
        }
        Log.Add($"你換上了「{loadout.Name}」。");
        if (missing.Count > 0) Log.Add($"背包裡沒有{string.Join("、", missing)}，那些部位維持原樣。");
    }
}
