namespace FantasyExploration.Engine;

// 現在各國的歷史：一國三段（建國、以前的一件大事、最近的麻煩），照 WorldCards 抽到的往回推，由世界種子決定，不用存檔
public sealed class NationHistory
{
    // 照國家的編號，再照先後
    public IReadOnlyList<IReadOnlyList<Fact>> Of { get; }
    public IEnumerable<Fact> Facts => Of.SelectMany(f => f);

    public NationHistory(ZoneManager zm)
    {
        Of = zm.Nations.All.Select(_ => (IReadOnlyList<Fact>)Array.Empty<Fact>()).ToList();
    }
}
