namespace FantasyExploration.Engine;

// 誰對誰是什麼態度（照 Qud 的 Brain.FeelingLevel）
public enum Attitude { Hostile, Neutral, Friendly }

// 好感（照 Qud 的 Brain.GetFeeling）：一個生物對另一個的好感＝個人恩怨合計＋牠那一派對對方的好感；
// 對冒險者的派系好感看冒險者在那一派的聲望。敵不敵對、友不友好全部問這裡
public sealed partial class GameState
{
    // 低於 −10 敵對，50 以上友好，中間中立（Brain.GetFeelingLevel）
    public const int HostileBelow = -10, FriendlyFrom = 50;

    public static Attitude AttitudeOf(int feeling) =>
        feeling < HostileBelow ? Attitude.Hostile : feeling >= FriendlyFrom ? Attitude.Friendly : Attitude.Neutral;

    // who 對 other 的好感；自己是 100，沒有腦的東西（樹、桌子）不會有好感，對沒有腦的東西也沒有
    public int FeelingOf(GameObject who, GameObject other)
    {
        if (who == other) return 100;
        // 同伴照冒險者的看法；別人看同伴跟看冒險者一樣（Brain.GetFeeling 的 GetFinalLeader）
        if (who.IsCompanion) return SameParty(who, other) ? 100 : FeelingOfPlayer(other);
        if (other.IsCompanion) other = Player;
        if (who.GetPart<Brain>() is not { } brain) return 0;
        var theirs = other.GetPart<Brain>()?.Faction;
        if (theirs == null && other != Player) return 0;
        var faction = Factions.Get(brain.Faction);
        var towards = faction == null ? 0 : other == Player ? FeelingAtReputation(ReputationWith(faction.Id)) : faction.FeelingTowards(theirs!);
        var feeling = brain.OpinionOf(other, TurnNow) + towards;
        return Tempered(brain, feeling, other == Player ? CalmToPlayer(brain) : brain.Calm);
    }

    // 好戰的：不到 50 一律最多 −50；溫和的：−50～−1 當 0
    private static int Tempered(Brain brain, int feeling, bool calm)
    {
        if (brain.Aggressive && feeling < FriendlyFrom) feeling = Math.Min(feeling, -50);
        return calm && feeling is >= -50 and < 0 ? 0 : feeling;
    }

    // 這種生物照開局的聲望會不會攻擊冒險者；生成一區時還沒有冒險者，問這個
    public static bool StartsHostile(string blueprint) => GameObjectFactory.Template(blueprint)?.GetPart<Brain>() is { } brain
        && AttitudeOf(Tempered(brain, FeelingAtReputation(Factions.Get(brain.Faction)?.StartReputation ?? 0), CalmToPlayer(brain))) == Attitude.Hostile;

    // 對冒險者溫不溫和。村莊的人都是（Qud 的 VillageBase.setVillagerProperties）：開箱子、偷便宜的東西不計較。
    // 他們對野獸與獸人的 −50 要算數才會去打，所以不直接設 Calm
    internal static bool CalmToPlayer(Brain brain) => brain.Calm || Factions.VillageOf(brain.Faction) != null;

    // 冒險者怎麼看牠（只有同伴拿來用）：正在打冒險者或同伴的算敵人，其他看那一派的聲望
    private int FeelingOfPlayer(GameObject other)
    {
        if (other.GetPart<Brain>() is not { } brain) return 0;
        if (brain.TargetId == Brain.PlayerTarget || brain.TargetId != 0 && Companions.Any(o => o.Id == brain.TargetId)) return -25;
        return Factions.Get(brain.Faction) is { } faction ? FeelingAtReputation(ReputationWith(faction.Id)) : 0;
    }

    public Attitude AttitudeOf(GameObject who, GameObject other) => AttitudeOf(FeelingOf(who, other));

    // 對冒險者敵對、友好
    public bool IsHostile(GameObject? o) => o != null && o != Player && AttitudeOf(o, Player) == Attitude.Hostile;
    public bool IsFriendly(GameObject? o) => o != null && o != Player && AttitudeOf(o, Player) == Attitude.Friendly;

    // 活著、對冒險者敵對的生物
    public bool IsFoe(GameObject? o) => o is { IsCreature: true, IsDead: false } && IsHostile(o);

    internal long TurnNow => TurnsSurvived;

    // ---- 聲望 ----

    // 冒險者在每一派的聲望；沒動過的不記，用那一派的開局聲望
    public Dictionary<string, int> Reputations { get; } = new();

    public int ReputationWith(string faction) => Reputations.TryGetValue(faction, out var r) ? r : Factions.Get(faction)?.StartReputation ?? 0;

    // 聲望分五級：−2 痛恨、−1 不喜歡、0 無所謂、1 喜歡、2 愛戴（RuleSettings、Reputation.GetAttitude）
    public static int ReputationLevel(int reputation) => reputation switch { <= -600 => -2, <= -250 => -1, < 250 => 0, < 600 => 1, _ => 2 };

    // 那一派對冒險者的好感：每一級 50（Reputation.GetFeeling）
    public static int FeelingAtReputation(int reputation) => ReputationLevel(reputation) * 50;

    // 派系的名稱。村莊還沒有名字，寫跟開局村的相對位置（世界地圖的格數）
    public string FactionName(string id) => Factions.VillageOf(id) is { } v ? VillageName(v.x, v.y) : Factions.Get(id)?.Name ?? "";

    public string VillageName(int wx, int wy)
    {
        var (hx, hy) = World.Villages[0];
        int dx = wx / ZoneManager.ZonesPerCell - hx / ZoneManager.ZonesPerCell, dy = wy / ZoneManager.ZonesPerCell - hy / ZoneManager.ZonesPerCell;
        if (dx == 0 && dy == 0) return "開局村";
        var way = new List<string>();
        if (dx != 0) way.Add($"往{(dx > 0 ? "東" : "西")} {Math.Abs(dx)} 格");
        if (dy != 0) way.Add($"往{(dy > 0 ? "南" : "北")} {Math.Abs(dy)} 格");
        return $"村莊（開局村{string.Join("、", way)}）";
    }

    // 第 22 版以前的存檔：已經翻臉的生物（村民、被打過的山羊）換成一筆「打牠」的恩怨，從讀檔當下算（自訂）
    internal void RestoreGrudges(IEnumerable<GameObject> angry)
    {
        foreach (var o in angry)
            if (!IsHostile(o)) o.GetPart<Brain>()?.AddOpinion(Player, OpinionKind.Attack, TurnNow);
    }
}
