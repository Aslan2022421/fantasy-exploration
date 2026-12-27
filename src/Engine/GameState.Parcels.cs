namespace FantasyExploration.Engine;

// 託送的一件物品（使用者定）：是真的東西，能裝備、能用、能賣。逾期就歸冒險者，託的人與收件人兩邊的聲望都扣。
// 用掉、賣掉、弄丟了，也等到逾期一起算
public sealed partial class GameState
{
    // 物品上的標籤，值是任務的編號
    public const string ParcelTag = "Parcel";

    // 走到那裡的時間之外再給幾天（v0.1.7 送口信的期限）
    public const int ParcelDays = 2;

    private Quest? ParcelQuest(Random r)
    {
        var q = new Quest { Kind = QuestKind.Parcel, GiverZone = Zone.Id, Seed = r.Next() };
        if (MakeParcel(q) is not { } item) return null;
        (q.Item, q.TargetName) = (item.Blueprint, item.BaseName);
        return SendTo(NearVillages, r, q);
    }

    // 從託的那個村子那一階的 Loot 表抽一件；錢幣、成疊的、吃的不算。同一個任務抽出來的都一樣
    private GameObject? MakeParcel(Quest q)
    {
        var r = new Random(q.Seed);
        var (wx, wy) = ZoneOf(q.GiverZone);
        var tier = World.GetZone(wx, wy, Zone.SurfaceZ).Tier;
        for (var tries = 0; tries < 200; tries++)
            if (Populations.Create("Loot", tier, r) is [{ Count: 1 } item] && !item.HasTag("Currency") && !item.HasPart<Food>())
            {
                Introduce(item);
                return item;
            }
        return null;
    }

    // 接下時才開始算期限，寫進任務內容
    private GameObject StartParcel(Quest q)
    {
        var (wx, wy) = ZoneOf(q.Target);
        q.Due = (int)Actions.Turns + ParcelDays * Calendar.TurnsPerDay + TravelTurns(wx, wy);
        var due = Calendar.At(World.WorldSeed, q.Due);
        q.Text += $"{due.DateText} {due.TimeText} 以前要送到；過了就歸你，兩邊的聲望都會扣。";
        var item = MakeParcel(q)!;
        item.Tags[ParcelTag] = q.Id.ToString();
        return item;
    }

    // 每過一回合看一次（ActionManager.EachTurn），趕路、睡覺、等待都算
    private void CheckParcels()
    {
        if (PlayerDead) return;
        foreach (var q in Quests.Where(q => q is { Kind: QuestKind.Parcel, TurnedIn: false } && Actions.Turns > q.Due).ToList())
        {
            var held = HeldFor(q);
            var cost = ReputationFor(q);
            Close(q, Quest.Overdue);
            held?.Tags.Remove(ParcelTag);
            var line = $"任務「{q.Title}」逾期了{(held == null ? "" : $"，{held.Name}歸你了")}。";
            Log.Add(line);
            ReputationReasons.Add(line);
            foreach (var village in new[] { q.GiverZone, q.Target }.Select(ZoneOf).Distinct()) ChangeReputation(Factions.OfVillage(village.WX, village.WY), -cost);
            // 正在世界地圖上趕路，目的地的記號馬上拿掉
            if (OnWorldMap) RefreshWorldMap();
        }
    }

    private string TimeLeft(Quest q)
    {
        var days = (q.Due - (int)Actions.Turns) / Calendar.TurnsPerDay;
        return days > 0 ? $"還剩 {days} 天" : "剩不到一天";
    }

    // 查看時寫這是要送給誰的；不是要送的是空的
    public string DeliveryTextOf(GameObject o) => Quests.FirstOrDefault(q => q is { IsDelivery: true, TurnedIn: false } && (IsQuestItem(o, q) || IsParcel(o, q))) is { } q
        ? $"要送到{q.Place}，交給{q.Receiver}。" : "";

    private static bool IsParcel(GameObject o, Quest q) => q.Kind == QuestKind.Parcel && o.Tags.GetValueOrDefault(ParcelTag) == q.Id.ToString();
}
