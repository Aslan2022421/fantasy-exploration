namespace FantasyExploration.Engine;

// 送信（使用者定）：只給路費，沒有東西可以挑
public sealed partial class GameState
{
    // 送信只給路費（使用者定要少一點）：15 枚照 v0.1.7 的 quest.js（送口信 15 ＋ 距離 ÷ 20）；
    // 隔世界地圖一格多 1 枚是 Claude 把舊版的距離換成世界地圖格的提議
    public const int LetterPay = 15, LetterPayPerCell = 1;

    private sealed class LetterQuest : DeliveryQuest
    {
        public override QuestKind Kind => QuestKind.Letter;

        public override Quest? Make(GameState g, Random r) => SendTo(g, g.NearVillages, r, new Quest { Kind = Kind, TargetName = "送信" });

        public override string Favor(Quest q) => "送信";
        public override string Cargo(Quest q) => "信";
        protected override string TitleOf(Quest q) => $"送信給{q.Receiver}";

        protected override GameObject Item(GameState g, Quest q)
        {
            var letter = GameObjectFactory.Create("Letter", g.rng);
            letter.Tags["Quest"] = q.Id.ToString();
            return letter;
        }

        public override GameObject OnlyPay(GameState g, Quest q)
        {
            var (from, to) = (ZoneOf(q.GiverZone), ZoneOf(q.Target));
            var pay = GameObjectFactory.Create("Coin");
            pay.GetPart<Stacker>()!.Count = LetterPay + LetterPayPerCell * Math.Max(Math.Abs(to.WX - from.WX), Math.Abs(to.WY - from.WY)) / ZoneManager.ZonesPerCell;
            return pay;
        }
    }
}
