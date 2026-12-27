namespace FantasyExploration.Engine;

public static partial class SaveGame
{
    private static string AttributeKey(string key) => key switch
    {
        "Toughness" => Stats.Constitution,
        "Willpower" => Stats.Perception,
        "Ego" => Stats.Charisma,
        "ToughnessApplied" => nameof(Body.ConstitutionApplied),
        _ => key
    };
}
