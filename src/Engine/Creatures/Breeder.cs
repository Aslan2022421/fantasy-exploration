namespace FantasyExploration.Engine;

// 自己繁殖（照本機 Qud 2.0.213 的 XRL.World.Parts.Breeder）：每回合結束有 Chance% 的機率在旁邊空的一格生一隻同種的。
// 每生一隻，自己的機率少 1；小的接下降過的機率，有 ReductionChance% 再少 1。降到 0 就不再生，所以整窩會自己停下來。
// 停住的區不會動，回來也不補（Qud 沒有處理 ZoneThawedEvent）
public sealed class Breeder : Part, IHandle<EndTurnEvent>
{
    public int Chance { get; set; }
    public int ReductionChance { get; set; }

    public bool HandleEvent(EndTurnEvent e)
    {
        Tick(e.Rng);
        return true;
    }

    // 過 turns 回合；一次過好幾回合時最多生一隻（CheckBreed 生了就停）
    internal void Tick(Random rng, int turns = 1)
    {
        if (Chance <= 0 || Parent.IsDead || Parent.Zone is not { } zone) return;
        for (; turns > 0; turns--)
        {
            if (rng.Next(100) >= Chance) continue;
            var open = GameState.Neighbors(Parent.X, Parent.Y).Where(p => IsEmpty(zone, p.x, p.y)).ToList();
            if (open.Count > 0) Bear(zone, open[rng.Next(open.Count)], rng);
            return;
        }
    }

    // 沒有擋路的東西、生物、家具、門（Cell.IsEmptyForPopulation）。深水在我們這裡標成擋路，游得過去所以算空的
    private static bool IsEmpty(Zone zone, int x, int y) => zone.CreatureAt(x, y) == null
        && !zone.ObjectsAt(x, y).Any(o => (o.GetPart<Physics>()?.Solid == true && !o.IsWater) || o.IsFurniture);

    private void Bear(Zone zone, (int x, int y) at, Random rng)
    {
        var child = GameObjectFactory.Create(Parent.Blueprint, rng, zone.Tier);
        Chance--;
        child.GetPart<Breeder>()!.Chance = rng.Next(100) < ReductionChance ? Chance - 1 : Chance;
        // 派系、脾氣、正在打誰、跟著誰都照父母的（TakeAllegiance、CopyTarget、CopyLeader）；父母的恩怨不傳
        if (Parent.GetPart<Brain>() is { } brain && child.GetPart<Brain>() is { } mind)
            (mind.Faction, mind.Calm, mind.Aggressive, mind.TargetId) = (brain.Faction, brain.Calm, brain.Aggressive, brain.TargetId);
        if (Parent.GetPart<Follower>()?.Leader is { } leader) Follower.Follow(child, leader);
        zone.Add(child, at.x, at.y);
    }
}
