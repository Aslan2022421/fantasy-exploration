namespace FantasyExploration.Engine;

// 託送的一件物品（使用者定）：是真的東西，能裝備、能用、能賣。逾期就歸冒險者，託的人與收件人兩邊的聲望都扣。
// 用掉、賣掉、弄丟了，也等到逾期一起算
public sealed partial class GameState
{
    // 物品上的標籤，值是任務的編號
    public const string ParcelTag = "Parcel";

    // 走到那裡的時間之外再給幾天（v0.1.7 送口信的期限）
    public const int ParcelDays = 2;

    private class ParcelQuest : DeliveryQuest
    {
        public override QuestKind Kind => QuestKind.Parcel;

        public override Quest? Make(GameState g, Random r)
        {
            var q = new Quest { Kind = Kind, GiverZone = g.Town.Id, Seed = r.Next() };
            if (Pick(g, q) is not { } item) return null;
            (q.Item, q.TargetName) = (item.Blueprint, item.BaseName);
            return SendTo(g, g.NearVillages, r, q);
        }

        // 從託的那個村子那一階的 Loot 表抽一件；錢幣、成疊的、吃的不算。同一個任務抽出來的都一樣
        private static GameObject? Pick(GameState g, Quest q)
        {
            var r = new Random(q.Seed);
            var (wx, wy) = ZoneOf(q.GiverZone);
            var tier = g.World.GetZone(wx, wy, Zone.SurfaceZ).Tier;
            for (var tries = 0; tries < 200; tries++)
                if (Populations.Create("Loot", tier, r) is [{ Count: 1 } item] && !item.HasTag("Currency") && !item.HasPart<Food>())
                {
                    g.Introduce(item);
                    return item;
                }
            return null;
        }

        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => folk.Where(o => IsVillager(o) || IsMaker(o)).ToList();

        // 接下時才開始算期限，寫進任務內容
        protected static void SetDue(GameState g, Quest q)
        {
            q.Due = (int)g.Actions.Turns + ParcelDays * Calendar.TurnsPerDay + g.TravelTurns(ZoneOf(q.GiverZone), ZoneOf(q.Target));
            var due = Calendar.At(g.World.WorldSeed, q.Due);
            q.Text += $"{due.DateText} {due.TimeText} 以前要送到；過了就歸你，兩邊的聲望都會扣。";
        }

        protected override GameObject Item(GameState g, Quest q)
        {
            SetDue(g, q);
            var item = Pick(g, q)!;
            item.Tags[ParcelTag] = q.Id.ToString();
            return item;
        }

        public override bool Owns(Quest q, GameObject o) => o.Tags.GetValueOrDefault(ParcelTag) == q.Id.ToString();
        public override bool CountsWorn => true;

        // 逾期了歸冒險者，回傳叫什麼；held 不在身上是 null
        protected virtual string Keep(GameState g, Quest q, GameObject? held)
        {
            held?.Tags.Remove(ParcelTag);
            return held?.Name ?? "";
        }

        // 逾期了沒有
        public override void EachTurn(GameState g, Quest q)
        {
            if (g.Actions.Turns <= q.Due) return;
            var held = g.HeldFor(q);
            var cost = g.ReputationFor(q);
            g.Close(q, Quest.Overdue);
            var kept = Keep(g, q, held);
            var line = $"任務「{q.Title}」逾期了{(held == null ? "" : $"，{kept}歸你了")}。";
            g.Log.Add(line);
            g.ExplainReputation(line);
            foreach (var village in new[] { q.GiverZone, q.Target }.Select(ZoneOf).Distinct()) g.ChangeReputation(Factions.OfVillage(village.WX, village.WY), -cost);
            // 正在世界地圖上趕路，目的地的記號馬上拿掉
            if (g.OnWorldMap) g.RefreshWorldMap();
        }

        public override string StatusOf(GameState g, Quest q)
        {
            if (q.TurnedIn) return q.Status;
            var days = (q.Due - (int)g.Actions.Turns) / Calendar.TurnsPerDay;
            return base.StatusOf(g, q) + "，" + (days > 0 ? $"還剩 {days} 天" : "剩不到一天");
        }

        // 物品不在身上就不能說不做，等逾期一起算
        public override bool CanGiveUp(GameState g, Quest q) => g.HeldFor(q) != null;
        public override void GivenUp(GameState g, Quest q) => g.GiveAway(g.HeldFor(q)!);

        public override string Progress(Conversation c, Quest q) =>
            c.Line(c.Game.HeldFor(q) == null ? "progress.parcel.lost" : "progress.parcel", ("thing", q.TargetName), ("name", q.Receiver));
    }
}
