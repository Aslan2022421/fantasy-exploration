namespace FantasyExploration.Engine;

// 送產物（使用者定）：這裡產的，送到當地不產的聚落
public sealed partial class GameState
{
    // 送產物一次送幾份：草藥與吃的 5、礦石 3（舊版 v37 採藥、採礦委託最少的份數）；採藥、採礦最少也是這麼多
    public const int HerbsLeast = 5, OreLeast = 3;

    private sealed class GoodsQuest : DeliveryQuest
    {
        public override QuestKind Kind => QuestKind.Goods;

        public override Quest? Make(GameState g, Random r)
        {
            var goods = VillageTrades.ProductsOf(g.World, g.Town.WX, g.Town.WY)
                .Select(p => (Product: p, To: g.NearVillages.Where(v => !VillageTrades.ProductsOf(g.World, v.x, v.y).Contains(p)).ToList()))
                .Where(x => x.To.Count > 0).ToList();
            if (goods.Count == 0) return null;
            var (product, to) = goods[r.Next(goods.Count)];
            return SendTo(g, to, r, new Quest { Kind = Kind, Item = product, TargetName = GameObjectFactory.NameOf(product) });
        }

        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => Keeper(folk, VillageTrades.SellerOf(g.World, g.Town.WX, g.Town.WY, q.Item));

        protected override (string Title, string Text) Describe(Quest q, string way, string who) =>
            ($"把{q.TargetName}送給{q.Receiver}", $"那邊不產{q.TargetName}。把貨箱送到{way}，交給{who}。");

        // 貨箱是任務物品，不是裡面那種東西，所以吃不了、賣不掉，也不會拿去煮、醃、當材料；重量照裡面的
        protected override GameObject Item(GameState g, Quest q)
        {
            var inside = GameObjectFactory.Template(q.Item)!;
            var cargo = GameObjectFactory.Create("Cargo", g.rng);
            cargo.GetPart<Render>()!.DisplayName = $"一箱{q.TargetName}";
            cargo.GetPart<Physics>()!.Weight = Math.Max(1, inside.GetPart<Physics>()!.Weight * (inside.Category == "礦石" ? OreLeast : HerbsLeast));
            cargo.Tags["Quest"] = q.Id.ToString();
            return cargo;
        }
    }
}
