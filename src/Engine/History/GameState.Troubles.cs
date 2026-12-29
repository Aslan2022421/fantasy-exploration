namespace FantasyExploration.Engine;

// 各國眼前的麻煩（WorldCards）解決了沒有。照 Qud 的範圍，村子本身不變：
//   村民改口：Conversations.xml 的 HindrenVillager，照 HindrenVillageDoomed、HindrenVillageProspers 換開頭的話；
//   歷史多一段：VillageCoda 的 EVENT_END_*，照結局替村子多寫一件事。
// 原因跟怪物無關的麻煩（vault、canal、keeper）還沒有辦法解決
public sealed partial class GameState
{
    // 這一區的聚落碰上的麻煩；不是落在這裡是 null
    public NationCard? TroubleHere => World.Cards.Village(HomeHere.x, HomeHere.y) is { } v && v.Nation.Village == v.At ? v.Nation : null;

    // 佔著那裡的怪物清光了
    public bool IsSolved(NationCard c) => SiteOf(c) is { } lair && IsCleared(lair);
    public bool SolvedByMe(NationCard c) => SolvingDeed(c) != null;

    // 那群怪物的據點；兩國的剛好在同一區時只有先放的那一種（Lairs），另一國的就沒有
    private Lair? SiteOf(NationCard c) => c.Site is { } s && World.Lairs.At(s.x, s.y) is { } lair && lair.Owner == c.Foe ? lair : null;

    private Deed? SolvingDeed(NationCard c) => SiteOf(c) is { } lair ? Deeds.FirstOrDefault(d => d.Kind == DeedKind.Lair && (d.WX, d.WY) == (lair.WX, lair.WY)) : null;

    // 冒險者解決的那幾國，歷史各多一段；從做過的事（Deeds）算出來，不另外存
    public IEnumerable<Fact> SolvedFacts =>
        from c in World.Cards.Nations let d = SolvingDeed(c) where d != null select NationHistory.Solved(c, Calendar.At(World.WorldSeed, d.Turn).Year, TownOf(c));

    private string TownOf(NationCard c) => c.Village is { } v ? World.SpokenKind(v.x, v.y) : ZoneManager.AnyName;

    // 這一局全部的史事：開局就有的，加上冒險者留下的
    internal IEnumerable<Fact> AllFacts => World.Facts.Concat(SolvedFacts);

    // 清掉據點時：解決了哪一國的麻煩就記進日誌
    internal void LearnSolved(Lair lair)
    {
        foreach (var c in World.Cards.Nations.Where(c => SiteOf(c) == lair))
            Learn(NationHistory.Solved(c, Now.Year, TownOf(c)));
    }
}
