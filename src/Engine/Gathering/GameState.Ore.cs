namespace FantasyExploration.Engine;

// 敲礦岩：冒險者拿鎬敲才有礦，敲掉的那一段生命裡該掉幾塊就掉幾塊；用別的東西打掉的那一段就沒了
public sealed partial class GameState
{
    // 敲了一下之後呼叫；before 是敲之前的生命
    internal void LoosenOre(GameObject attacker, GameObject target, GameObject tool, int before)
    {
        if (attacker != Player || !tool.HasPart<DiggingTool>() || target.GetPart<OreRock>() is not { } rock) return;
        var count = rock.Loosened(before, target.Stat(Stats.Hitpoints));
        if (count == 0) return;
        var got = GameObjectFactory.Create(rock.Ore, rng);
        got.GetPart<Stacker>()!.Count = count;
        Log.Add($"你挖到了{got.PlainName}（{count}）。");
        Stow(got);
        CheckQuestItems();
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
    }
}
