namespace FantasyExploration.Engine;

// 採集植株（Harvestable）：採下來放進背包，以及採過的再長
public sealed partial class GameState
{
    private const long SegmentsPerDay = (long)Calendar.TurnsPerDay * ActionManager.SegmentsPerTurn;

    // 採一株；回傳有沒有花時間。到了上限採不到東西，照樣算採過
    internal bool HarvestFrom(Harvestable plant)
    {
        if (ThreatNear) { Log.Add("附近有敵人，不能採集。"); return false; }
        plant.Picked(TurnsSurvived);
        if (DrawResource(new Dictionary<string, int> { [plant.Product] = 1 }, rng) is not { } product)
        {
            Log.Add("什麼都沒採到。");
            return true;
        }
        var count = Dice.Roll(plant.Amount, rng);
        var got = GameObjectFactory.Create(product, rng);
        got.GetPart<Stacker>()!.Count = count;
        Log.Add($"你採下了{got.BaseName}（{count}）。");
        Stow(got);
        CheckQuestItems();
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
        return true;
    }

    // 走上去就採（R6）：熟的、沒主人的植株，踩進那一格就採，每株花一個動作。
    // 附近有敵人（HarvestFrom 自己會擋）、設定關掉、自動走路與探索經過時都不採
    internal void AutoHarvestHere()
    {
        if (!Options.AutoHarvest || AutoRunning || PlayerDead || ThreatNear) return;
        foreach (var o in Zone.ObjectsAt(Player.X, Player.Y).ToList())
        {
            if (PlayerDead) return;
            if (o.GetPart<Harvestable>() is not { Ripe: true } plant || o.Owner.Length > 0) continue;
            if (HarvestFrom(plant)) Spend(ActionManager.ActionCost);
        }
    }

    // 採過的植株時間到了就再熟。掃一整區，所以只在停過的區又開始跑時、以及在跑的區每過一天看一次；
    // last 是這一區上次跑到哪一段
    internal void RegrowPlants(Zone zone, long last, bool wasFrozen)
    {
        if (!wasFrozen && last / SegmentsPerDay == Actions.Segments / SegmentsPerDay) return;
        var now = Now;
        var workers = wasFrozen ? zone.Creatures.Where(o => o.BlueprintTag("Harvests") != null).ToList() : new();
        foreach (var o in zone.AllObjects())
            if (o.GetPart<Harvestable>() is { } plant && !TendedWhileAway(o, workers, last / ActionManager.SegmentsPerTurn)) plant.Regrow(TurnsSurvived, now);
    }
}
