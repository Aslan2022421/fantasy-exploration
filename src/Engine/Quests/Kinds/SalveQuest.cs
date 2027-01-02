namespace FantasyExploration.Engine;

// 藥師託你送備存藥（使用者定）：採藥交給藥師，隔天他用那批藥草做好草藥膏，託你送到附近長不出那種藥草的聚落。
// 裝成一箱，路上打不開；期限、逾期、放棄跟送一件物品同一套（ParcelQuest），送到或逾期才拆開。
// QuestKind 是送產物，Item 是草藥膏；Most 記箱子裡有幾份
public sealed partial class GameState
{
    private sealed class SalveQuest : ParcelQuest
    {
        private const string Salve = "HerbSalve", Apothecary = "Apothecary";

        public override QuestKind Kind => QuestKind.Goods;
        public static bool IsSalve(Quest q) => q.Kind == QuestKind.Goods && q.Item == Salve;
        public override bool Is(Quest q) => IsSalve(q);
        public override bool IsErrand => false;
        public override string Group => "salve";
        public override bool Follows(Quest before, Quest q) => Is(q);
        public override string Tale(GameState g, Quest q) => "salve";
        public override string Cargo(Quest q) => $"一箱{q.TargetName}";

        // 交了 count 份給藥師之後的下一件；做不成藥、附近都長得出來、或已經三段了是 null
        public static Quest? Brew(GameState g, Quest gather, int count)
        {
            if (g.PersonWith(gather.GiverId) is not { Blueprint: Apothecary } maker || g.Town.Id != gather.GiverZone || g.StepOf(gather) >= MostInChain) return null;
            var need = Recipes.Find(Salve)!.Needs.Single();
            if (!need.Of.Contains(gather.Item)) return null;
            var q = new Quest
            {
                Kind = QuestKind.Goods, Item = Salve, TargetName = GameObjectFactory.NameOf(Salve), Most = count / need.Count, Before = gather.Id,
                From = (int)g.Actions.Turns + Calendar.TurnsPerDay - g.Now.TurnOfDay,
            };
            var short_ = g.NearVillages.Where(v => !GatherQuest.GrowsAt(g.World, v.x, v.y, gather.Item)).ToList();
            var type = (SalveQuest)Of(q);
            // 交給當地的藥師，沒有就由首領收著
            if (type.SendTo(g, short_, g.FollowRng(gather), q, there => there.Creatures.FirstOrDefault(o => o is { Blueprint: Apothecary, IsDead: false }) ?? g.LeaderOf(there.WX, there.WY)) == null) return null;
            q.GiverZone = gather.GiverZone;
            SetGiver(q, maker);
            q.Text += type.Closing(q, q.Giver, "");
            NoteBefore(q, gather);
            return q;
        }

        private static GameObject Jars(GameState g, Quest q)
        {
            var jars = GameObjectFactory.Create(Salve, g.rng);
            jars.GetPart<Stacker>()!.Count = q.Most;
            return jars;
        }

        protected override GameObject Item(GameState g, Quest q)
        {
            SetDue(g, q);
            return GoodsQuest.Box(g, q, Cargo(q), q.Most);
        }

        public override bool Owns(Quest q, GameObject o) => IsQuestItem(o, q);

        // 送到了拆開：藥師的進他的貨，首領的收著
        public override GameObject? HandIn(GameState g, Quest q, int count)
        {
            base.HandIn(g, q, count);
            if ((g.PersonWith(q.ReceiverId) ?? g.LeaderAt(q.Target)) is not { } who) return null;
            if (who.IsTrader) Restocker.TakeLocal(who, Jars(g, q));
            else who.GetPart<Inventory>()!.Add(Jars(g, q));
            return null;
        }

        // 逾期歸你：箱子在哪裡就在哪裡拆開
        protected override string Keep(GameState g, Quest q, GameObject? held)
        {
            static IEnumerable<GameObject> Inside(GameObject o) => (o.GetPart<Inventory>()?.Objects ?? new()).SelectMany(i => Inside(i).Prepend(i));
            var (jars, box) = (Jars(g, q), g.World.Zones.Values.SelectMany(z => z.AllObjects()).SelectMany(o => Inside(o).Prepend(o)).FirstOrDefault(o => Owns(q, o)));
            var name = jars.Name;
            if (box?.Zone is { } zone)
            {
                zone.Add(jars, box.X, box.Y);
                zone.Remove(box);
            }
            else if (box?.Holder?.GetPart<Inventory>() is { } bag)
            {
                bag.Objects.Remove(box);
                bag.Add(jars);
            }
            return name;
        }

        // ---- 說話 ----

        private static (string, string) Herb(Conversation c, Quest q) => ("herb", c.Game.QuestBefore(q)!.TargetName);
        public override string Opening => "you.salve";
        public override string Ask(Conversation c, Quest q) => c.Line("quest.salve", Herb(c, q), ("way", c.WayOf(q)), ("there", c.ThereOf(q)), ("name", q.Receiver));
        public override (string You, string Answer) Why(Conversation c, Quest q) => ("you.salve.why", c.Line("salve.why", Herb(c, q)));
        public override string Thanks(Conversation c, Quest q) => c.Line("accept.salve");
        public override string Receive(Conversation c, Quest q) => c.IsElder ? "receive.salve.elder" : "receive.salve";
    }
}
