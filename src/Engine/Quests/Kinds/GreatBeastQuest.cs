namespace FantasyExploration.Engine;

// 打倒有名字的巨獸：QuestKind 還是 Slay，SiteId 記著是哪一處據點的巨獸，TargetName 是牠的名字。
// 牠只在自己的巢穴裡，接下時不用另外放
public sealed partial class GameState
{
    private sealed class GreatBeastQuest : QuestType
    {
        private const int Salt = 108, OneIn = 3;

        public override QuestKind Kind => QuestKind.Slay;
        public override bool Is(Quest q) => q.Kind == Kind && q.SiteId.Length > 0;
        public override string Word(Quest q) => "great";
        public override string Group => "great";
        public override bool CountsUp(Quest q) => true;

        // 託過事以後偶爾才有
        public override Quest? Offer(GameState g, int turn)
        {
            var (world, town) = (g.World, g.Town);
            if (!g.Quests.Any(q => q.GiverZone == town.Id)) return null;
            var r = new Random(world.ZoneSeed(town.WX, town.WY, town.Z, Salt + turn));
            if (r.Next(OneIn) != 0) return null;
            // 首領的這件事已經拒絕過：改託別的
            if (g.LeaderOf(town.WX, town.WY)?.GetPart<Person>() is { Refused: > 0 }) return null;
            return Hunt(g, anyStrength: false);
        }

        // 打不打得過都託
        public override Quest? ForTest(GameState g, string word, Random r) => word == "great" ? Hunt(g, anyStrength: true) : null;

        // 最近的、還活著、沒託過的那一隻
        private static Quest? Hunt(GameState g, bool anyStrength)
        {
            var (world, town) = (g.World, g.Town);
            var prey = GreatBeasts.Of(world)
                .Where(b => !IsSlain(g, b.Lair.Id))
                .Where(b => !g.Quests.Any(q => q.SiteId == b.Lair.Id))
                .Where(b => anyStrength || Difficulty.Value(g.Player, GameObjectFactory.Template(b.Blueprint)!) < Difficulty.Hard)
                .OrderBy(b => Math.Max(Math.Abs(b.Lair.WX - town.WX), Math.Abs(b.Lair.WY - town.WY)))
                .ThenBy(b => (b.Lair.WX, b.Lair.WY)).FirstOrDefault();
            if (prey == null) return null;
            var place = $"{g.TownWord}{Compass(prey.Lair.WX - town.WX, prey.Lair.WY - town.WY)}邊的{prey.Name}的巢穴";
            return new Quest
            {
                Kind = QuestKind.Slay, Target = prey.Blueprint, TargetName = prey.Name, Need = 1,
                SiteId = prey.Lair.Id, Place = place, Title = $"打倒{prey.Name}",
                Text = $"{prey.Name}住在{place}，已經殺過 {prey.Kills} 個人。去把牠除掉。",
            };
        }

        // 打倒了沒有；lair 是牠的據點
        private static bool IsSlain(GameState g, string lair) => g.World.Lairs.All.FirstOrDefault(l => l.Id == lair) is not { } l
            || g.Deeds.Any(d => d.Kind == DeedKind.Big && (d.WX, d.WY) == (l.WX, l.WY));

        // 巨獸還活著，而且沒拒絕過
        public override bool StillNeeded(GameState g, Quest q) => !IsSlain(g, q.SiteId) && g.PersonWith(q.GiverId)?.GetPart<Person>() is not { Refused: > 0 };

        public override List<GameObject> Givers(GameState g, Quest q, List<GameObject> folk) => folk.Where(IsElder).ToList();

        // 要打到那一隻才算（據點標籤對得上）
        public override bool CountsKill(Quest q, GameObject dead) => dead.Tags.GetValueOrDefault(LairBuilder.Tag) == q.SiteId;

        public override (string Foe, string Place, string Thing) Deed(Quest q) => (q.TargetName, "", "");

        public override string Favor(Quest q) => $"打倒{q.TargetName}";

        private static (string, string) Kills(Conversation c, Quest q) => ("kills", (GreatBeasts.Find(c.Game.World, q.SiteId)?.Kills ?? 0).ToString());

        public override string Ask(Conversation c, Quest q) => c.Line("quest.great", ("place", q.Place), ("foe", q.TargetName), Kills(c, q));
        public override (string You, string Answer) Why(Conversation c, Quest q) => ("you.harm.great", c.Line("harm.great", Kills(c, q)));
        public override string Foe(GameState g, Quest q) => q.Target;
        public override string Progress(Conversation c, Quest q) => c.Line("progress.great", ("foe", q.TargetName));
    }
}
