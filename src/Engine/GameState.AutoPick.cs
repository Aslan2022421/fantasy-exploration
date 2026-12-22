namespace FantasyExploration.Engine;

// 自動撿東西（S4、S5）：走到那一格就撿，不另外花時間。
// 每一類一個開關（GameOptions.AutoPickCategories，預設只有任務物品），
// 有主人、自己丟下、附近有敵人、看不到的都不撿
public sealed partial class GameState
{
    // 這一局用動作選單蓋過的開關（分類 → 撿不撿），跟著存檔走
    public Dictionary<string, bool> AutoPickOverrides { get; } = new();

    // 這一類東西現在會不會自動撿：先看這一局蓋過的，沒有才照 GameOptions 的預設
    public bool AutoPickCategory(string category) =>
        AutoPickOverrides.TryGetValue(category, out var on) ? on : Options.AutoPickCategories.Contains(category);

    // 動作選單切換某一類要不要自動撿（不花時間）
    public void SetAutoPickCategory(string category, bool on)
    {
        if (category.Length == 0) return;
        AutoPickOverrides[category] = on;
        Log.Add(on ? $"以後會自動撿{category}。" : $"以後不會自動撿{category}。");
    }

    // 這一樣東西本身自動步驜的條件（不管在哪裡、看不看得到）
    private bool AutoPickKind(GameObject o) => o.GetPart<Physics>()?.Takeable == true
        && o.Owner.Length == 0 && !o.HasTag("DroppedByPlayer") && AutoPickCategory(o.Category);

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
