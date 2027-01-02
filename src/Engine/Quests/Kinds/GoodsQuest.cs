namespace FantasyExploration.Engine;

// 送產物（使用者定）：這裡產的，送到當地不產的聚落
public sealed partial class GameState
{
    // 送產物一次送幾份：草藥與吃的 5、礦石 3（舊版 v37 採藥、採礦委託最少的份數）；採藥、採礦最少也是這麼多
    public const int HerbsLeast = 5, OreLeast = 3;

    private sealed class GoodsQuest : DeliveryQuest
    {
        public override QuestKind Kind => QuestKind.Goods;
        public override bool Is(Quest q) => q.Kind == Kind && !SalveQuest.IsSalve(q);

        // 郊外的主礦挖光了就不再託人送；已經接的不受影響
        private static bool RunsOut(GameState g) => g.World.SettlementAt(g.Town.WX, g.Town.WY) is { } s && g.World.MinedOut(s);

        public override bool StillNeeded(GameState g, Quest q) => !RunsOut(g);

        public override Quest? Make(GameState g, Random r)
        {
            if (VillageTrades.ProductHere(g.World, g.Town.WX, g.Town.WY) is not { } product || RunsOut(g)) return null;
            var to = g.NearVillages.Where(v => VillageTrades.ProductHere(g.World, v.x, v.y) != product).ToList();
            if (to.Count == 0) return null;
            return SendTo(g, to, r, new Quest { Kind = Kind, Item = product, TargetName = GameObjectFactory.NameOf(product) });
        }

        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => Keeper(folk, VillageTrades.SellerOf(g.World, g.Town.WX, g.Town.WY, q.Item));

        public override string Cargo(Quest q) => $"一箱{q.TargetName}";

        // 貨箱是任務物品，不是裡面那種東西，所以吃不了、賣不掉，也不會拿去煮、醃、當材料；重量照裡面的
        protected override GameObject Item(GameState g, Quest q) => Box(g, q, Cargo(q), GameObjectFactory.Template(q.Item)!.Category == "礦石" ? OreLeast : HerbsLeast);

        public static GameObject Box(GameState g, Quest q, string name, int count)
        {
            var inside = GameObjectFactory.Template(q.Item)!;
            var cargo = GameObjectFactory.Create("Cargo", g.rng);
            cargo.GetPart<Render>()!.DisplayName = name;
            cargo.GetPart<Physics>()!.Weight = inside.Category == "草藥" || q.Item == "ReedRoot"
                ? 20 : Math.Max(1, (int)inside.GetPart<Physics>()!.Pounds(count));
            cargo.Tags["Quest"] = q.Id.ToString();
            return cargo;
        }
    }
}
