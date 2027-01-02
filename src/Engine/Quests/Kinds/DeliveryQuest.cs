namespace FantasyExploration.Engine;

// 送東西的共用部分（使用者定）：送信、送產物、送一件物品。
// 送到收件人手上就當場結清、由對方拿報酬出來（v0.1.7 的 villager-quest），不用再回來
public sealed partial class GameState
{
    // 目的地從最近的幾個聚落裡挑（v0.1.7 的 QUEST.picks）
    public const int DeliveryPicks = 4;

    private abstract class DeliveryQuest : QuestType
    {
        public override bool IsErrand => true;
        public override bool IsDelivery => true;
        public override bool ShowsTarget(Quest q) => true;

        // 接下時交到冒險者手上的那一件
        protected abstract GameObject Item(GameState g, Quest q);

        // 送的是什麼，寫在任務與重要地點清單上
        public virtual string Cargo(Quest q) => q.TargetName;
        protected virtual string TitleOf(Quest q) => $"把{q.TargetName}送給{q.Receiver}";

        // 挑一個聚落與那裡的一個人（pick 是指定找誰，不然用抽的）。那裡的人先生成好，名字才對得上；先生成的不算去過
        protected Quest? SendTo(GameState g, List<(int x, int y)> villages, Random r, Quest q, Func<Zone, GameObject?>? pick = null)
        {
            if (villages.Count == 0) return null;
            var to = villages[r.Next(villages.Count)];
            var there = g.World.GetZone(to.x, to.y, Zone.SurfaceZ);
            var folk = pick != null ? new[] { pick(there) }.OfType<GameObject>().ToList() : there.Creatures.Where(o => o.HasPart<Talker>() && !o.IsDead && !o.IsCompanion).ToList();
            if (folk.Count == 0) return null;
            var who = folk[r.Next(folk.Count)];
            (q.Target, q.ReceiverId, q.Receiver, q.Place) = (ZoneManager.MakeId(to.x, to.y, Zone.SurfaceZ), who.EnsureId(), Person.Of(who).Name, g.VillageName(to.x, to.y));
            (q.Title, q.Text) = (TitleOf(q), $"把{Cargo(q)}送給{q.Receiver}，人在{g.VillageName(g.Town.WX, g.Town.WY)}{Compass(to.x - g.Town.WX, to.y - g.Town.WY)}邊的{q.Place}。");
            return q;
        }

        public override string Closing(Quest q, string giver, string home) => $"是{giver}託的。";

        // 接下：東西交到手上，目的地標上世界地圖
        public override void Accepted(GameState g, Quest q)
        {
            var at = ZoneOf(q.Target);
            g.Reveal(new Site(Site.Village, at.WX, at.WY));
            var item = g.Stow(Item(g, q));
            g.Log.Add($"你收下了{item.Name}。");
            g.CheckQuestItems();
            if (g.Player.IsOverburdened) g.Log.Add("你帶的東西太重，走不動了。");
        }

        public override void Recount(GameState g, Quest q) => q.Progress = g.HeldFor(q) != null ? 1 : 0;

        public override string StatusOf(GameState g, Quest q) => q.TurnedIn ? q.Status : g.HeldFor(q) == null ? "東西不在身上" : g.InSettlement && g.Town.Id == q.Target ? $"收件人在這個{g.TownWord}" : "還沒送到";

        // 弄丟了就找回來，找不到再給一份
        public override void MakeReady(GameState g, Quest q)
        {
            g.FetchQuestItem(q);
            if (g.HeldFor(q) == null) g.Stow(Item(g, q));
            g.CheckQuestItems();
        }

        public override bool CanGiveUp(GameState g, Quest q) => true;
        public override bool CanTurnIn(GameState g, Quest q) => !q.TurnedIn && g.HeldFor(q) != null;

        public override GameObject? HandIn(GameState g, Quest q, int count)
        {
            g.GiveAway(g.HeldFor(q)!);
            return null;
        }

        public override (string Foe, string Place, string Thing) Deed(Quest q) => ("", q.Place, q.TargetName);

        public override string Ask(Conversation c, Quest q) => c.Line(c.Suited($"quest.{q.Word}"), ("thing", q.TargetName), ("way", c.WayOf(q)), ("there", c.ThereOf(q)), ("name", q.Receiver));
        public override string Thanks(Conversation c, Quest q) => c.Line("accept.carry");
        public override string Progress(Conversation c, Quest q) => c.Game.HeldFor(q) == null ? c.Line("progress.lost") : c.Line("progress.delivery", ("name", q.Receiver), ("way", c.WayOf(q)), ("there", c.ThereOf(q)));
    }

    private List<(int x, int y)> NearVillages => World.Villages.Where(v => v != (Town.WX, Town.WY))
        .OrderBy(v => Math.Max(Math.Abs(v.x - Town.WX), Math.Abs(v.y - Town.WY))).ThenBy(v => v).Take(DeliveryPicks).ToList();

    // 帶在身上、要送的那一件；不在身上是 null
    public GameObject? HeldFor(Quest q) => Bag.Objects.FirstOrDefault(o => q.Type.Owns(q, o)) ?? (q.Type.CountsWorn ? Body.Equipped.Values.FirstOrDefault(o => q.Type.Owns(q, o)) : null);

    // 從身上交出去；裝備著的直接拿下來
    private void GiveAway(GameObject item)
    {
        if (Bag.Objects.Remove(item)) return;
        Body.Equipped.Remove(Body.Equipped.First(kv => kv.Value == item).Key);
    }

    // 這個人收得下的、東西也在身上的委託
    public Quest? DeliveryFor(GameObject who) => Quests.FirstOrDefault(q => q is { IsDelivery: true, TurnedIn: false } && HeldFor(q) != null && Receives(who, q));

    // 這個人要收你手上的哪一件委託，寫在重要地點清單的名字後面；沒有是空的
    public string ReceiveText(GameObject who) => Quests.FirstOrDefault(q => q is { IsDelivery: true, TurnedIn: false } && Receives(who, q)) is { Type: DeliveryQuest kind } q ? $"{kind.Cargo(q)}的收件人" : "";

    // 收件人本人；人不在了就由那個聚落的首領代收，首領也不在就誰都行
    private bool Receives(GameObject who, Quest q) => StandsFor(who, q.ReceiverId, q.Target);

    // 查看時寫這是要送給誰的；不是要送的是空的
    public string DeliveryTextOf(GameObject o) => Quests.FirstOrDefault(q => q is { IsDelivery: true, TurnedIn: false } && q.Type.Owns(q, o)) is { } q
        ? $"要送到{q.Place}，交給{q.Receiver}。" : "";
}
