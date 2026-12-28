namespace FantasyExploration.Engine;

// 自動撿東西（S4、S5）：走到那一格就撿，不另外花時間。
// 錢幣、沒有重量的東西各有一個選項，另外照分類開關（GameOptions.AutoPickCategories，預設只有任務物品），
// 有主人、自己丟下、附近有敵人、看不到的都不撿
public sealed partial class GameState
{
    // 這一局用動作選單蓋過的開關（哪一種東西的藍圖 → 撿不撿），跟著存檔走
    public Dictionary<string, bool> AutoPickOverrides { get; } = new();
    internal void RestoreAutoPicks(IEnumerable<KeyValuePair<string, bool>> overrides)
    {
        foreach (var kv in overrides) AutoPickOverrides[kv.Key] = kv.Value;
    }

    // 這一種東西現在會不會自動撿：先看這一局蓋過的，沒有才照 GameOptions。
    // 錢幣只看錢幣的選項，其他的整疊不到 1 重就算沒有重量（照 Qud 的 GameObject.ShouldAutoget）
    public bool AutoPicks(GameObject o)
    {
        if (AutoPickOverrides.TryGetValue(o.Blueprint, out var on)) return on;
        if (o.HasTag("Currency")) return Options.AutoPickCoins;
        return Options.AutoPickCategories.Contains(o.Category) || (Options.AutoPickWeightless && Math.Floor((double)o.Weight) <= 0);
    }

    // 動作選單切換這一種要不要自動撿（不花時間）
    public void SetAutoPick(GameObject o, bool on)
    {
        AutoPickOverrides[o.Blueprint] = on;
        var name = o.PlainName;
        Log.Add(on ? $"以後會自動撿{name}。" : $"以後不會自動撿{name}。");
    }

    // 這一樣東西本身符不符合自動撿的條件（不管在哪裡、看不看得到）；家具（T5）與標記重要的（T6）一律略過
    internal bool AutoPickKind(GameObject o) => o.GetPart<Physics>()?.Takeable == true && !o.IsFurniture && !o.IsImportant
        && o.Owner.Length == 0 && !o.HasTag("DroppedByPlayer") && AutoPicks(o);

    // 地上的東西會不會自動撿（附近有敵人時不撿）
    public bool WouldAutoPick(GameObject o) => o.Zone == Zone && o != Player && AutoPickKind(o) && !ThreatNear;

    // 撿起腳下會自動撿的東西（不花時間）
    public int AutoPickHere()
    {
        var count = 0;
        foreach (var o in Zone.ObjectsAt(Player.X, Player.Y).ToList())
        {
            if (!WouldAutoPick(o)) continue;
            Zone.Remove(o);
            Log.Add($"你撿起了{o.Name}。");
            Stow(o);
            CheckQuestItems();
            count++;
        }
        return count;
    }

    // 自動開箱（自動探索用）：標成開過，裡面的東西會自動撿的就拿進背包，其餘留在箱子裡
    private void AutoOpenChest(GameObject chest)
    {
        chest.Tags["Opened"] = "1";
        OpenedContainer(chest);
        if (chest.GetPart<Inventory>() is not { } box) return;
        foreach (var item in box.Objects.ToList())
        {
            if (!AutoPickKind(item)) continue;
            box.Objects.Remove(item);
            Log.Add($"你從{chest.Name}拿出{item.Name}。");
            Stow(item);
        }
        CheckQuestItems();
    }
}
