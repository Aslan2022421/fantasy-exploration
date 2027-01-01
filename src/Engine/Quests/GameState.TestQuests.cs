namespace FantasyExploration.Engine;

// 測試模式的委託（規格見 design/plan/test-mode.md）：直接接某一種、去找要找的人、做到可以回報、直接完成
public sealed partial class GameState
{
    // 台詞編號後面的字（Quest.Word）與清單上寫什麼
    public static readonly IReadOnlyList<(string Word, string Name)> TestQuestKinds = new[]
    {
        ("letter", "送信"), ("goods", "送產物"), ("parcel", "送一件物品"), ("gather", "採藥或採礦"), ("slay", "打倒跑進來的狼"),
        ("fetch", "找回被偷的東西"), ("scout", "處理來打探的哥布林"), ("site", "找地點"), ("great", "打倒有名字的巨獸"),
    };

    // 手上還沒結束的
    public List<Quest> TestQuests => ActiveQuests.ToList();

    // 照平常的內容與開口的人接一件，只是不管輪到誰、隔了幾天；這個聚落真的託不出來的（例如不產東西）是 false
    public bool TestTakeQuest(string word)
    {
        var name = TestQuestKinds.First(k => k.Word == word).Name;
        if (!InSettlement) { Log.Add("測試：要在聚落裡才接得到委託。"); return false; }
        for (var tries = 0; tries < 300; tries++)
        {
            var r = new Random(rng.Next());
            var made = QuestType.All.Select(t => t.ForTest(this, word, r)).FirstOrDefault(q => q != null);
            if (made?.Word != word || !Entrust(made, new(), r)) continue;
            AcceptQuest(made);
            return true;
        }
        Log.Add($"測試：這個{TownWord}託不出「{name}」。");
        return false;
    }

    // 到要找的人旁邊：送東西的是收件人，其他是託的人
    public void TestGoToPerson(Quest q)
    {
        var (id, zone) = q.IsDelivery ? (q.ReceiverId, q.Target) : (q.GiverId, q.GiverZone);
        var (wx, wy) = ZoneOf(zone);
        TestGoTo(wx, wy);
        if (PersonWith(id) is not { Zone: { } there } who) { Log.Add("測試：那個人已經不在了。"); return; }
        var (x, y) = Around(who.X, who.Y).First(p => there.CanEnter(Player, p.x, p.y));
        if (there == Zone) Zone.TryMove(Player, x, y);
        else MoveTo(there, x, y);
        UpdateFov();
    }

    // 做到可以回報（要送的是東西在身上）。回傳做到了沒有
    public bool TestMakeReady(Quest q)
    {
        if (q.TurnedIn) return false;
        q.Type.MakeReady(this, q);
        var ready = q.Type.CanTurnIn(this, q);
        Log.Add(ready ? $"測試：任務「{q.Title}」{(q.IsDelivery ? "的東西在身上，可以交了" : "可以回報了")}。" : $"測試：任務「{q.Title}」做不到可以回報。");
        return ready;
    }

    // 當場結清：拿第一樣報酬，經驗、聲望、年表跟平常一樣
    public bool TestFinishQuest(Quest q)
    {
        if (!TestMakeReady(q)) return false;
        TurnInQuest(q, 0, q.Need);
        return true;
    }

    // 這件委託的東西不在身上就拿回來：地上、箱子裡、別人身上都找
    private void FetchQuestItem(Quest q)
    {
        if (HeldFor(q) != null) return;
        foreach (var o in World.Zones.Values.Where(z => !z.IsWorldMap).SelectMany(z => z.AllObjects()).ToList())
        {
            if (o == Player) continue;
            if (q.Type.Owns(q, o)) { o.Zone!.Remove(o); Stow(o); break; }
            if (TakenFrom(o) is { } item) { Stow(item); break; }
        }
        CheckQuestItems();

        GameObject? TakenFrom(GameObject holder)
        {
            if (holder.GetPart<Inventory>() is not { } bag) return null;
            if (bag.Objects.FirstOrDefault(o => q.Type.Owns(q, o)) is not { } here) return bag.Objects.Select(TakenFrom).FirstOrDefault(o => o != null);
            bag.Objects.Remove(here);
            return here;
        }
    }
}
