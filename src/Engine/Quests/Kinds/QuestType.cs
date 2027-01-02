namespace FantasyExploration.Engine;

// 一種任務。一種一個檔：誰託、什麼時候託、接下做什麼、怎樣算進度、交出什麼、報酬、說哪幾句，都在它自己那裡。
// 共用的流程（GameState.Quests、GameState.Givers、Conversation.Quests）只叫它做事，不看是哪一種。
// 加一種：QuestKind 加一個、寫一個檔、放進 All，台詞寫在 data/dialogue
public sealed partial class GameState
{
    internal abstract class QuestType
    {
        // 問有沒有事時照這個順序輪；跑腿的（IsErrand）排在後面，順序打散。要改順序，同一個種子託的事就會變
        public static readonly QuestType[] All =
            { new SiteQuest(), new GreatBeastQuest(), new IntruderQuest(), new LetterQuest(), new GoodsQuest(), new ParcelQuest(), new GatherQuest(), new SalveQuest() };

        public static QuestType Of(Quest q) => All.First(t => t.Is(q));

        public abstract QuestKind Kind { get; }
        public virtual bool Is(Quest q) => q.Kind == Kind;

        // 台詞編號後面的字
        public virtual string Word(Quest q) => Kind.ToString().ToLowerInvariant();

        // 一個聚落裡同一組只託一件
        public virtual string Group => Kind.ToString().ToLowerInvariant();

        // 沒有別的事時才託的；結束後隔一陣子才再託同一種
        public virtual bool IsErrand => false;

        // 要送到別人手上的；交給收件人，不是回去找託的人
        public virtual bool IsDelivery => false;

        // 任務頁寫「1/2」，不是「還沒找到」
        public virtual bool CountsUp(Quest q) => false;

        // ---- 託 ----

        // 第 turn 件輪到這一種時是什麼事（跑腿的用 Make）；沒有是 null
        public virtual Quest? Offer(GameState g, int turn) => null;
        public virtual Quest? Make(GameState g, Random r) => null;

        // 接在 before 後面的下一件（GameState.Followups）；沒有、或還不到時候是 null
        public virtual Quest? Follow(GameState g, Quest before, Random r) => null;

        // 回報完了；count 是交了幾份
        public virtual void Finished(GameState g, Quest q, int count) { }

        // q 是不是這樣接在 before 後面的（Follow 做出來的那一種）
        public virtual bool Follows(Quest before, Quest q) => false;

        // 測試模式直接要這一種（word 是 Quest.Word）：不管輪到誰、隔了幾天；做不出來是 null
        public virtual Quest? ForTest(GameState g, string word, Random r) => Kind.ToString().ToLowerInvariant() != word ? null : IsErrand ? Make(g, r) : Offer(g, r.Next(10_000));

        // 測試模式直接做到可以回報
        public virtual void MakeReady(GameState g, Quest q) => q.Progress = q.Need;

        // 還沒接的那件事還在不在
        public virtual bool StillNeeded(GameState g, Quest q) => true;

        // folk 裡誰會開口託這件事；一般是村民
        public virtual List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => Villagers(folk);

        // 任務內容最後一句：做完找誰
        public virtual string Closing(Quest q, string giver, string home) => $"做完回去告訴{giver}。";

        protected static List<GameObject> Villagers(List<GameObject> folk) => folk.Where(IsVillager).ToList();
        protected static bool IsVillager(GameObject o) => o.Blueprint == "Villager";
        protected static bool IsElder(GameObject o) => o.GetPart<Talker>()!.QuestGiver;

        // 有專門的人就找他，沒有就由村民頂替
        protected static List<GameObject> Keeper(List<GameObject> folk, string blueprint) =>
            folk.Where(o => o.Blueprint == blueprint).ToList() is { Count: > 0 } keepers ? keepers : Villagers(folk);

        // ---- 做 ----

        public virtual void Accepted(GameState g, Quest q) { }

        // 身上的東西變了
        public virtual void Recount(GameState g, Quest q) { }

        // 過了一回合；到了另一區
        public virtual void EachTurn(GameState g, Quest q) { }
        public virtual void Arrived(GameState g, Quest q) { }

        // 冒險者與同伴打倒的算不算；別人打倒、或自己死掉的算不算
        public virtual bool CountsKill(Quest q, GameObject dead) => false;
        public virtual bool CountsDeath(Quest q, GameObject dead) => false;

        // 沒做完時世界地圖標不標目的地
        public virtual bool ShowsTarget(Quest q) => false;

        // 這樣東西是不是這件任務的；裝備著的算不算帶在身上
        public virtual bool Owns(Quest q, GameObject o) => IsQuestItem(o, q);
        public virtual bool CountsWorn => false;

        public virtual string StatusOf(GameState g, Quest q) => q.Status;

        // ---- 結束 ----

        public virtual bool CanGiveUp(GameState g, Quest q) => false;
        public virtual void GivenUp(GameState g, Quest q) { }

        public virtual bool CanTurnIn(GameState g, Quest q) => q.Ready;

        // 要交幾份；把東西交出去，另外給的錢（沒有是 null）
        public virtual int Amount(GameState g, Quest q, int count) => count;
        public virtual GameObject? HandIn(GameState g, Quest q, int count) => null;

        // 只有錢、沒有東西可以挑的；其他是 null
        public virtual GameObject? OnlyPay(GameState g, Quest q) => null;
        public virtual int Xp(int count) => QuestXp;

        // 村民傳的那件事寫什麼
        public virtual (string Foe, string Place, string Thing) Deed(Quest q) => ("", "", q.TargetName);

        // 村民傳的時候有自己的句子（news. 後面的字）；沒有是空的
        public virtual string Tale(GameState g, Quest q) => q.Before == 0 ? "" : "fame";

        // 別人提起這一件時怎麼說：「幫某某送信」的後半
        public virtual string Favor(Quest q) => $"送{q.TargetName}";

        // ---- 說話 ----

        // 冒險者怎麼問起這件事；收件人收下時怎麼說（台詞編號）
        public virtual string Opening => "you.help";
        public virtual string Receive(Conversation c, Quest q) => $"receive.{q.Word}";

        // 託的時候怎麼講
        public abstract string Ask(Conversation c, Quest q);

        // 接下以前可以多問的一句：冒險者說什麼、他怎麼答
        public virtual (string You, string Answer) Why(Conversation c, Quest q) => ($"you.{q.Word}.why", c.Line($"{q.Word}.why"));

        // 答應以後：要對付誰（藍圖名），難度高的他會擔心；不用對付誰是空的
        public virtual string Foe(GameState g, Quest q) => "";
        public virtual string Thanks(Conversation c, Quest q) =>
            c.Line(Foe(c.Game, q) is var foe && (foe == "" || Difficulty.Value(c.Game.Player, GameObjectFactory.Template(foe)!) < Difficulty.Hard) ? "accept.able" : "accept.weak");

        // 做到一半回去問
        public abstract string Progress(Conversation c, Quest q);

        // 做完了他怎麼說（台詞編號）
        public virtual string Done(Conversation c, Quest q) => $"done.{q.Word}";

        // 做完了回去說的那一句
        public virtual TalkOption Report(Conversation c, Quest q) => c.Report(q);
    }
}
