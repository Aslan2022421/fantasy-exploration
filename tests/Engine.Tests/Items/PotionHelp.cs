using System.Reflection;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 藥水與鑑定的測試共用：空地、換掉亂數、放一瓶藥
internal static class PotionHelp
{
    // 整數一律擲最小或最大，機率判定固定用 NextDouble 0.5
    internal sealed class Rigged(bool high) : Random
    {
        public override int Next(int max) => high ? max - 1 : 0;
        public override int Next(int min, int max) => high ? max - 1 : min;
        public override double NextDouble() => 0.5;
    }

    internal static void Rig(GameState g, bool high)
    {
        var rng = new Rigged(high);
        typeof(GameState).GetField("rng", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(g, rng);
        g.Actions.Rng = rng;
    }

    // 空地上只有冒險者，生命很多，不會自然回血
    internal static GameState Field(int seed = 5, int hp = 1000)
    {
        var g = ConditionTests.Field(seed);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = hp;
        g.Player.RemovePart(g.Player.GetPart<NaturalHealing>()!);
        return g;
    }

    internal static GameObject Give(GameState g, string blueprint, int count = 1)
    {
        var o = GameObjectFactory.Create(blueprint);
        if (count > 1) o.GetPart<Stacker>()!.Count = count;
        return g.Bag.Add(o);
    }

    internal static GameObject Put(GameState g, string blueprint, int dx, int dy, bool hostile = false)
    {
        var o = ConditionTests.Put(g, blueprint, dx, dy, hostile);
        if (o.GetPart<NaturalHealing>() is { } heal) o.RemovePart(heal);
        return o;
    }

    internal static void Drink(GameState g, string blueprint) => g.Perform(Give(g, blueprint), Tonic.Apply);

    internal static int Hp(GameObject o) => o.Stat(Stats.Hitpoints);

    internal static readonly string[] All =
        { "SalvePotion", "UbernostrumPotion", "BlazePotion", "HulkHoneyPotion", "SkulkPotion", "RubbergumPotion", "NectarPotion" };
}
