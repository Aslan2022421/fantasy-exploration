namespace FantasyExploration.Engine;

// 沒有狼與哥布林要處理時，村長改託的事（使用者定）：送信、送產物、送一件物品（GameState.Parcels）、採藥採礦（GameState.GatherQuests）。
// 送的到收件人手上就當場結清、由對方拿報酬出來（v0.1.7 的 villager-quest），不用再回來。
// 託過的同一種，結束後隔 30 天才會再有，跟狼與哥布林一樣
public sealed partial class GameState
{
    // 目的地從最近的幾個聚落裡挑（v0.1.7 的 QUEST.picks）
    public const int DeliveryPicks = 4;

    // 送產物一次送幾份：草藥與吃的 5、礦石 3（舊版 v37 採藥、採礦委託最少的份數）
    public const int HerbsLeast = 5, OreLeast = 3;

    // 送信只給路費（使用者定要少一點）：15 枚照 v0.1.7 的 quest.js（送口信 15 ＋ 距離 ÷ 20）；
    // 隔世界地圖一格多 1 枚是 Claude 把舊版的距離換成世界地圖格的提議
    public const int LetterPay = 15, LetterPayPerCell = 1;

    private static int PayForLetter(Quest q)
    {
        var (from, to) = (ZoneOf(q.GiverZone), ZoneOf(q.Target));
        return LetterPay + LetterPayPerCell * Math.Max(Math.Abs(to.WX - from.WX), Math.Abs(to.WY - from.WY)) / ZoneManager.ZonesPerCell;
    }

    private const int ErrandSalt = 124;

    private static readonly QuestKind[] Errands = { QuestKind.Letter, QuestKind.Goods, QuestKind.Parcel, QuestKind.Gather };

    // 各村開過口、還沒接的。跟找地點的一樣存著，之後再問還是同一件
    public List<Quest> ErrandOffers { get; } = new();

    private Quest? OfferErrand(int done)
    {
        if (ErrandOffers.FirstOrDefault(o => o.GiverZone == Zone.Id) is not { } q)
        {
            var r = new Random(unchecked(World.ZoneSeed(Zone.WX, Zone.WY, Zone.Z, ErrandSalt) * 31 + done * 7919));
            var kinds = Errands.Where(k => !JustDone(k)).ToArray();
            r.Shuffle(kinds);
            if (kinds.Select(k => MakeErrand(k, r)).FirstOrDefault(made => made != null) is not { } made) return null;
            made.GiverZone = Zone.Id;
            ErrandOffers.Add(q = made);
        }
        q.Id = Quests.Count + 1;
        return q;
    }

    // 這個村子最近才託過這一種：做完、放棄、逾期的都算
    private bool JustDone(QuestKind kind) => Quests.Any(q => q.Kind == kind && q.TurnedIn && q.GiverZone == Zone.Id
        && Actions.Turns < q.EndTurn + (long)IntruderDays * Calendar.TurnsPerDay);

    // 現在託不出這一種是 null
    private Quest? MakeErrand(QuestKind kind, Random r) => kind switch
    {
        QuestKind.Letter => SendTo(NearVillages, r, new Quest { Kind = kind, TargetName = "送信" }),
        QuestKind.Parcel => ParcelQuest(r),
        QuestKind.Gather => GatherQuest(r),
        _ => GoodsQuest(r),
    };

    private List<(int x, int y)> NearVillages => World.Villages.Where(v => v != (Zone.WX, Zone.WY))
        .OrderBy(v => Math.Max(Math.Abs(v.x - Zone.WX), Math.Abs(v.y - Zone.WY))).ThenBy(v => v).Take(DeliveryPicks).ToList();

    // 這裡產的，送到當地不產的聚落
    private Quest? GoodsQuest(Random r)
    {
        var goods = VillageTrades.ProductsOf(World, Zone.WX, Zone.WY).Select(p => (Product: p, To: NearVillages.Where(v => !VillageTrades.ProductsOf(World, v.x, v.y).Contains(p)).ToList()))
            .Where(g => g.To.Count > 0).ToList();
        if (goods.Count == 0) return null;
        var (product, to) = goods[r.Next(goods.Count)];
        return SendTo(to, r, new Quest { Kind = QuestKind.Goods, Item = product, TargetName = GameObjectFactory.NameOf(product) });
    }

    // 挑一個聚落與那裡的一個人。那裡的人先生成好，名字才對得上；先生成的不算去過
    private Quest? SendTo(List<(int x, int y)> villages, Random r, Quest q)
    {
        if (villages.Count == 0) return null;
        var to = villages[r.Next(villages.Count)];
        var folk = World.GetZone(to.x, to.y, Zone.SurfaceZ).Creatures.Where(o => o.HasPart<Talker>() && !o.IsDead && !o.IsCompanion).ToList();
        if (folk.Count == 0) return null;
        var who = folk[r.Next(folk.Count)];
        (q.Target, q.ReceiverId, q.Receiver, q.Place) = (ZoneManager.MakeId(to.x, to.y, Zone.SurfaceZ), who.EnsureId(), Person.Of(who).Name, VillageName(to.x, to.y));
        var where = $"{q.Place}的{q.Receiver}（{who.Name}）";
        (q.Title, q.Text) = q.Kind switch
        {
            QuestKind.Letter => ($"送信給{q.Receiver}", $"把信送到村子{Compass(to.x - Zone.WX, to.y - Zone.WY)}邊，交給{where}。"),
            QuestKind.Parcel => ($"把{q.TargetName}送給{q.Receiver}", $"把{q.TargetName}送到村子{Compass(to.x - Zone.WX, to.y - Zone.WY)}邊，交給{where}。"),
            _ => ($"把{q.TargetName}送給{q.Receiver}", $"那邊不產{q.TargetName}。把貨箱送到村子{Compass(to.x - Zone.WX, to.y - Zone.WY)}邊，交給{where}。"),
        };
        return q;
    }

    // 接下：東西交到手上，目的地標上世界地圖
    private void StartErrand(Quest q)
    {
        ErrandOffers.Remove(q);
        // 本來就帶著的也算
        if (!q.IsDelivery) { CheckQuestItems(); return; }
        var at = ZoneOf(q.Target);
        Reveal(new Site(Site.Village, at.WX, at.WY));
        var item = Stow(q.Kind switch { QuestKind.Letter => MakeLetter(q), QuestKind.Parcel => StartParcel(q), _ => MakeCargo(q) });
        Log.Add($"你收下了{item.Name}。");
        CheckQuestItems();
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
    }

    private GameObject MakeLetter(Quest q)
    {
        var letter = GameObjectFactory.Create("Letter", rng);
        letter.Tags["Quest"] = q.Id.ToString();
        return letter;
    }

    // 貨箱是任務物品，不是裡面那種東西，所以吃不了、賣不掉，也不會拿去煮、醃、當材料；重量照裡面的
    private GameObject MakeCargo(Quest q)
    {
        var inside = GameObjectFactory.Template(q.Item)!;
        var cargo = GameObjectFactory.Create("Cargo", rng);
        cargo.GetPart<Render>()!.DisplayName = $"一箱{q.TargetName}";
        cargo.GetPart<Physics>()!.Weight = Math.Max(1, inside.GetPart<Physics>()!.Weight * (inside.Category == "礦石" ? OreLeast : HerbsLeast));
        cargo.Tags["Quest"] = q.Id.ToString();
        return cargo;
    }

    // 帶在身上、要送的那一件，裝備著的也算；不在身上是 null
    public GameObject? HeldFor(Quest q) => Bag.Objects.FirstOrDefault(o => IsQuestItem(o, q) || IsParcel(o, q)) ?? Body.Equipped.Values.FirstOrDefault(o => IsParcel(o, q));

    // 從身上交出去；裝備著的直接拿下來
    private void HandIn(GameObject item)
    {
        if (Bag.Objects.Remove(item)) return;
        Body.Equipped.Remove(Body.Equipped.First(kv => kv.Value == item).Key);
    }

    // ---- 交件 ----

    // 這個人收得下的、東西也在身上的委託
    public Quest? DeliveryFor(GameObject who) => Quests.FirstOrDefault(q => q is { IsDelivery: true, TurnedIn: false } && HeldFor(q) != null && Receives(who, q));

    // 收件人本人；人不在了（死了，或成了冒險者的同伴）就由那個村子的村長代收，村長也不在就誰都行
    private bool Receives(GameObject who, Quest q)
    {
        if (who.IsCompanion) return false;
        if (who.Id == q.ReceiverId) return true;
        if (who.Zone?.Id != q.Target || !ReceiverGone(q)) return false;
        return who.GetPart<Talker>() is { QuestGiver: true } || !who.Zone.Creatures.Any(o => !o.IsDead && o.GetPart<Talker>() is { QuestGiver: true });
    }

    public bool ReceiverGone(Quest q) => !World.Zones.Values.Any(z => z.CreatureWithId(q.ReceiverId) is { IsDead: false, IsCompanion: false });

    // ---- 放棄 ----

    // 託你的事可以說不做了的；物品不在身上就不能說，等逾期一起算
    public bool CanGiveUp(Quest q) => !q.TurnedIn && (q.Kind == QuestKind.Gather || q.IsDelivery && (q.Kind != QuestKind.Parcel || HeldFor(q) != null));

    // 跟託的村長說不做了：東西還回去，信與貨箱掉在別處的也不留
    public void GiveUp(Quest q)
    {
        if (!CanGiveUp(q)) return;
        if (q.Kind == QuestKind.Parcel) HandIn(HeldFor(q)!);
        TakeQuestItems(q);
        Close(q, Quest.Dropped);
        Log.Add($"你放棄了任務「{q.Title}」。");
    }

    private void Close(Quest q, string outcome) => (q.TurnedIn, q.Outcome, q.EndTurn) = (true, outcome, (int)Actions.Turns);

    private void TakeQuestItems(Quest q)
    {
        void Clear(GameObject holder)
        {
            if (holder.GetPart<Inventory>() is not { } bag) return;
            bag.Objects.RemoveAll(o => IsQuestItem(o, q));
            foreach (var o in bag.Objects) Clear(o);
        }
        Clear(Player);
        foreach (var o in World.Zones.Values.Where(z => !z.IsWorldMap).SelectMany(z => z.AllObjects()).ToList())
        {
            if (IsQuestItem(o, q)) o.Zone!.Remove(o);
            else Clear(o);
        }
    }

    // 任務頁右邊寫的：做到哪裡
    public string StatusOf(Quest q) => q is { Kind: QuestKind.Gather, Ready: true } ? $"可以回報，有 {GatheredFor(q, important: true)} {UnitOf(q)}"
        : !q.IsDelivery || q.TurnedIn ? q.Status
        : (HeldFor(q) == null ? "東西不在身上" : "還沒送到") + (q.Kind == QuestKind.Parcel ? "，" + TimeLeft(q) : "");

    private static (int WX, int WY) ZoneOf(string id)
    {
        var at = id.Split('.');
        return (int.Parse(at[0]), int.Parse(at[1]));
    }
}
