using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 製作頁（照 Qud 的 TinkeringStatusScreen）：左邊是分好類的配方，每列右邊寫要什麼材料；右邊是亮著那一張的說明、材料有幾個要幾個、做不了的原因。
// Qud 只列學會的；還沒學會的也列出來、排在同一類最後，才看得到要找哪些材料與圖紙
internal sealed partial class CharacterSheet
{
    private const int CraftCols = 72;
    private static readonly string[] CraftGroups = { "熔煉", "補給", "武器", "護甲", "工具" };

    private void OpenCrafting(string result)
    {
        var game = host.Game;
        var (anvil, threat) = (game.AnvilNear, game.ThreatNear);
        host.Open(new WindowSpec(result, CraftRows(anvil, threat))
        {
            Tabs = Pages, Tab = CraftPage, OnTab = Open, Size = host.SheetSize, HelpAt = Math.Min(CraftCols, host.SheetSize.X * 3 / 5), Place = places[CraftPage],
            Text = (anvil ? "{{G|站在鐵砧旁邊。}}" : "{{r|附近沒有鐵砧，金屬的東西做不了。}}") + (threat ? "　{{R|附近有敵人，現在不能做東西。}}" : ""),
        });
    }

    private List<ListRow> CraftRows(bool anvil, bool threat)
    {
        var game = host.Game;
        var rows = new List<ListRow>();
        foreach (var group in CraftGroups)
        {
            var all = Recipes.All.Where(r => r.Group == group).OrderBy(r => game.Knows(r) ? 0 : 1).ToList();
            rows.Add(new ListRow(null, group, $"學會 {all.Count(game.Knows)}/{all.Count}", null, Tint: Palette.Of(DfColor.Yellow)));
            foreach (var r in all)
            {
                var why = game.WhyNot(r, anvil, threat);
                var detail = game.Knows(r) ? string.Join("　", r.Needs.Select(n => $"{ShortName(n)} {game.Have(n)}/{n.Count}")) : "還沒學會";
                rows.Add(new ListRow(Sample(r).GetPart<Render>(), r.Name + (r.Count > 1 ? $" x{r.Count}" : ""), detail,
                    () => Make(r), Dim: why.Count > 0) { Help = CraftHelp(r, why) });
            }
        }
        return rows;
    }

    private static string ShortName(RecipeNeed n) => n.Name.Replace("（同一種）", "");

    // 做一次，留在這一頁繼續做；做了什麼寫在分頁右邊
    private void Make(Recipe r)
    {
        host.Game.Craft(r);
        var said = host.Game.Log[^1];
        host.Refresh();
        if (host.Game.PlayerDead) host.Close();
        else OpenCrafting(said);
    }

    private string CraftHelp(Recipe r, List<string> why)
    {
        var game = host.Game;
        var sample = Sample(r);
        var lines = new List<string> { $"{{{{W|{r.Name}}}}}{(r.Count > 1 ? $"　一次做 {r.Count} 個" : "")}", sample.Description, MenuHost.Describe(sample, game.Player), "", "{{W|材料}}" };
        foreach (var n in r.Needs)
        {
            var have = game.Have(n);
            lines.Add($"{{{{{(have >= n.Count ? 'G' : 'R')}|{n.Name}　有 {have}，要 {n.Count}}}}}");
        }
        // R15：一直列出背包裡所有能用來製作的材料與數量；這一張要用的標出來，夠的綠、不夠的紅
        var held = game.HeldMaterials();
        lines.Add("");
        lines.Add("{{W|手上的材料}}");
        if (held.Count == 0) lines.Add("{{K|（背包裡沒有材料）}}");
        foreach (var (blueprint, name, count) in held)
        {
            var need = r.Needs.FirstOrDefault(n => n.Of.Contains(blueprint));
            if (need == null) lines.Add($"{name}　{count}");
            else
            {
                var enough = need.Mix ? game.Have(need) >= need.Count : count >= need.Count;
                lines.Add($"{{{{{(enough ? 'G' : 'R')}|{name}　{count}（要 {need.Count}）}}}}");
            }
        }
        lines.Add("");
        lines.Add(r.Anvil ? "要貼著鐵砧，花一個動作。" : "到哪裡都能做，花一個動作。");
        if (why.Count > 0) lines.Add($"\n{{{{R|現在做不了：{string.Join("、", why)}。}}}}");
        if (!game.Knows(r)) lines.Add($"讀到這一張圖紙就學會{(r.Gear ? $"；拆一件{r.Name}也有 {GameState.LearnPercent}% 會看懂" : "")}。鐵匠有賣圖紙。");
        return string.Join("\n", lines);
    }

    // 說明用的樣品：照藍圖生一件，不擲附加特性
    private static readonly Dictionary<string, GameObject> samples = new();
    private static GameObject Sample(Recipe r) => samples.TryGetValue(r.Makes, out var o) ? o : samples[r.Makes] = GameObjectFactory.Create(r.Makes, new Random(0), mods: false);
}
