namespace FantasyExploration.Engine;

// 田由村民採收（使用者定）：農作物農夫採、藥草藥師採，一般村民不採；DF 也有「Only farmers harvest」的設定。
// 哪一種植株歸誰看植株的藍圖標籤 Harvester。只採自己村子的田，野生的不動；冒險者照樣可以採
public sealed partial class GameState
{
    // 身上最多留幾個可以賣，其他的當成送回村裡。照藥師一次最多賣的草藥 2～5、蘆葦根 3～5（data/populations/Village.xml）
    public const int MostCarried = 5;

    private const string ToHarvest = "Harvest";

    private static bool Tends(GameObject who, GameObject plant) =>
        plant.Owner.Length > 0 && plant.HasPart<Harvestable>() && plant.BlueprintTag(Harvestable.HarvesterTag) == who.Blueprint
        && plant.Owner == who.GetPart<Brain>()?.Faction && !who.IsDead && !who.IsCompanion;

    // 白天沒事時走到最近一株熟的旁邊，一次採一株。晚上不採，跟別的村民一樣去睡
    private bool GoHarvest(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("Harvests") == null || !Now.IsDay) return false;
        var plant = c.Zone!.AllObjects().Where(o => o.GetPart<Harvestable>() is { Ripe: true } && Tends(c, o)).MinBy(o => Gap(c, o.X, o.Y));
        if (plant == null) return false;
        if (Gap(c, plant.X, plant.Y) <= 1) { Reap(c, plant); return true; }
        if (!WalkTo(c, plant.X, plant.Y)) return false;
        (brain.Errand, brain.ErrandX, brain.ErrandY) = (ToHarvest, plant.X, plant.Y);
        return true;
    }

    // 正要去採的那一株已經在旁邊了：採下來。走到之前讓別人採走了就重新想
    private void ReapAt(GameObject c, int x, int y)
    {
        if (c.Zone!.ObjectsAt(x, y).FirstOrDefault(o => o.GetPart<Harvestable>() is { Ripe: true } && Tends(c, o)) is { } plant) Reap(c, plant);
    }

    private static int Gap(GameObject c, int x, int y) => Math.Max(Math.Abs(x - c.X), Math.Abs(y - c.Y));

    private void Reap(GameObject c, GameObject plant)
    {
        var h = plant.GetPart<Harvestable>()!;
        h.Picked(TurnsSurvived);
        Carry(c, h.Product, Dice.Roll(h.Amount, rng), rng);
    }

    // 收下來的放在身上，可以跟他買；超過上限的不留
    internal static void Carry(GameObject who, string product, int count, Random rng)
    {
        var bag = who.GetPart<Inventory>()!;
        count = Math.Min(count, MostCarried - bag.Objects.Where(o => o.Blueprint == product).Sum(o => o.Count));
        if (count <= 0) return;
        var got = GameObjectFactory.Create(product, rng);
        got.GetPart<Stacker>()!.Count = count;
        bag.Add(got);
    }

    // 冒險者不在的那段時間，這一株也有人在採；沒有人照顧是 false，照平常的再長
    private bool TendedWhileAway(GameObject plant, List<GameObject> workers, long since)
    {
        if (workers.FirstOrDefault(w => Tends(w, plant)) is not { } who) return false;
        var h = plant.GetPart<Harvestable>()!;
        if (h.TendSince(since, TurnsSurvived, rng) > 0) Carry(who, h.Product, Dice.Roll(h.Amount, rng), rng);
        return true;
    }
}
