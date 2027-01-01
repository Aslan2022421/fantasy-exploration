namespace FantasyExploration.Engine;

// 敲出東西的那一格、那樣東西的字與顏色；畫面拿去閃一下
public readonly record struct OreFind(int X, int Y, string Glyph, DfColor Color);

// 敲岩石：冒險者拿鎬敲才有礦，敲掉的那一段生命裡該掉幾塊就掉幾塊；用別的東西打掉的那一段就沒了。
// 看不出哪一塊有礦，掉出來的那一下才知道：閃那種礦石的字，那一塊也改叫礦岩。
// 沒有礦的敲穿時也有東西（使用者定）：偶爾一顆寶石，不然是一塊石塊，再不然留下一堆碎石
public sealed partial class GameState
{
    // 沒有礦的岩石，幾塊有一顆寶石、幾塊有一塊石塊。
    // 石塊照 DF：普通石頭一格 25% 留下一塊；寶石是估的：DF 的寶石是零星的小叢（4～5 格），一區岩石約 1000 格
    public const int GemOneIn = 200, StoneOneIn = 4;

    private readonly List<OreFind> finds = new();

    // 剛敲出來的東西，拿走就清掉
    public List<OreFind> TakeFinds()
    {
        var taken = finds.ToList();
        finds.Clear();
        return taken;
    }

    // 敲了一下之後呼叫；before、where 是敲之前的生命、在哪一區
    internal void LoosenOre(GameObject attacker, GameObject target, GameObject tool, int before, Zone? where)
    {
        if (attacker != Player || !tool.HasPart<DiggingTool>()) return;
        if (target.GetPart<OreRock>() is { } rock)
        {
            if (rock.Loosened(before, target.Stat(Stats.Hitpoints)) is not (> 0 and var count)) return;
            var got = GameObjectFactory.Create(rock.Ore, rng);
            got.GetPart<Stacker>()!.Count = count;
            target.GetPart<Render>()!.DisplayName = GameObjectFactory.NameOf(OreBuilder.BlueprintOf(rock.Ore));
            Unearthed(got, count, target.X, target.Y);
        }
        else if (target.IsDead && target.HasTag(Render.RockTag) && where != null) BreakRock(where, target.X, target.Y);
    }

    // 收進背包，寫一句、閃一下
    private void Unearthed(GameObject got, int count, int x, int y)
    {
        var look = got.GetPart<Render>()!;
        finds.Add(new OreFind(x, y, look.RenderString, look.Color));
        Log.Add($"你挖到了{got.PlainName}（{count}）。");
        Stow(got);
        CheckQuestItems();
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
    }

    // 敲穿沒有礦的岩石。石塊留在地上：重又不值錢，要的自己撿
    private void BreakRock(Zone zone, int x, int y)
    {
        if (rng.Next(GemOneIn) == 0) Unearthed(GameObjectFactory.Create(Populations.Roll("Gems", rng).Single().Blueprint, rng), 1, x, y);
        else if (rng.Next(StoneOneIn) == 0)
        {
            zone.Add(GameObjectFactory.Create("Stone", rng), x, y);
            Log.Add("一塊石塊掉在地上。");
        }
        else
        {
            foreach (var floor in zone.ObjectsAt(x, y).Where(o => o.HasTag("Floor")).ToList()) zone.Remove(floor);
            zone.Add(GameObjectFactory.Create("Rubble", rng), x, y);
        }
    }
}
