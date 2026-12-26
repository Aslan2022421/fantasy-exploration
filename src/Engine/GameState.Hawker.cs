namespace FantasyExploration.Engine;

// 市集攤商叫賣（G9）：時間到了、冒險者在附近、攤上真的有東西，就喊一聲其中一樣
public sealed partial class GameState
{
    private bool TryHawker(GameObject c)
    {
        if (c.GetPart<Hawker>() is not { } hawker || c.Zone != Zone) return false;
        var now = (int)Actions.Turns;
        if (hawker.NextTurn < 0)
        {
            hawker.NextTurn = now + rng.Next(Hawker.MinGap, Hawker.MaxGap + 1);
            return false;
        }
        if (now < hawker.NextTurn) return false;
        if (Math.Max(Math.Abs(c.X - Player.X), Math.Abs(c.Y - Player.Y)) > Hawker.HearRadius) return false;
        var things = c.GetPart<Inventory>()?.Objects.Where(o => !o.HasTag("Currency")).ToList();
        if (things == null || things.Count == 0) return false;
        var thing = things[rng.Next(things.Count)];
        Log.Add($"{c.Name}：「{Speech.Say("cry", c.GetPart<Person>(), ("thing", thing.Name))}」");
        hawker.NextTurn = now + rng.Next(Hawker.MinGap, Hawker.MaxGap + 1);
        return true;
    }
}
