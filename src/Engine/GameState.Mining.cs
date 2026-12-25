namespace FantasyExploration.Engine;

// 挖礦（照 v0.1 的 gather.js；一次一個動作照 Qud 的 Harvestable，要拿鎬照 DF 與 Qud）
public sealed partial class GameState
{
    // 組成最多幾種；一次挖到最多幾塊
    private const int MaxSeamKinds = 2, MaxOrePerDig = 2;

    // 挖一次：回傳有沒有花掉一個動作
    internal bool WorkMine(Mine mine)
    {
        if (ThreatNear) { Log.Add("附近有敵人，不能挖礦。"); return false; }
        if (DigTool == null) { Log.Add("你手上沒有挖掘工具。"); return false; }
        var cells = mine.Cells;
        var seam = mine.Untouched ? ReadSeam(mine.Yields) : mine.Seam;
        var (before, left) = (mine.LayersLeft, mine.Left - 1);
        foreach (var c in cells) (c.Seam, c.Left) = (seam, left);

        if (DrawResource(Mine.ParseWeights(seam), rng) is { } ore)
        {
            var got = GameObjectFactory.Create(ore, rng);
            var count = rng.Next(1, MaxOrePerDig + 1);
            got.GetPart<Stacker>()!.Count = count;
            Log.Add($"你挖到了{got.PlainName}（{count}）。");
            Stow(got);
            CheckQuestItems();
        }
        else Log.Add("什麼都沒挖到。");

        if (left <= 0) EmptyMine(mine, cells);
        else if (mine.LayersLeft < before) Log.Add($"{mine.Parent.PlainName}變淺了，{mine.Look}");
        return true;
    }

    // 讀出組成：抽 1～2 種不重複的，記下原本的權重；全部到上限就是空的，之後也挖不到
    private string ReadSeam(string yields)
    {
        var pool = Mine.ParseWeights(yields);
        var seam = new List<string>();
        for (var n = rng.Next(1, MaxSeamKinds + 1); n > 0 && DrawResource(pool, rng) is { } ore; n--)
        {
            seam.Add($"{ore}:{pool[ore]}");
            pool.Remove(ore);
        }
        return string.Join(",", seam);
    }

    // 挖空：九格拿掉，地面換成碎石（空白與有點的比例跟 ZoneBuilder 鋪地面一樣）
    private void EmptyMine(Mine mine, List<Mine> cells)
    {
        Log.Add($"{mine.Parent.PlainName}挖空了。");
        var zone = Zone;
        foreach (var o in cells.Select(c => c.Parent))
        {
            var (x, y) = (o.X, o.Y);
            foreach (var old in zone.ObjectsAt(x, y).Where(f => f == o || f.HasTag("Floor")).ToList()) zone.Remove(old);
            zone.Add(GameObjectFactory.Create(rng.Next(8) < 5 ? "Gravel" : "GravelMarks", rng), x, y);
        }
    }
}
