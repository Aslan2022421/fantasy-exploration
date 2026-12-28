namespace FantasyExploration.Engine;

// 坑洞（照 Qud 的 StairsDown 的 PullDown）：走進去、丟進去就掉到下面第 Levels 層的同一格；落點又是坑洞就接著掉。
// 只有遺跡裡有（RuinFurnisher；Qud 的一般洞穴沒有）
public sealed class Pit : Part
{
    public int Levels { get; set; } = 1;

    // 冒險者掉一層時寫的一句
    public string Message { get; set; } = "你掉進很深的坑裡！";

    public override void Attach() => Parent.Zone?.PitsChanged(Parent);
}

public sealed partial class GameState
{
    // 掉超過 1 層的坑洞：走進去前先問，畫面問完呼叫 AnswerJump
    public (int dx, int dy)? AskJump { get; private set; }
    internal void ForgetJumpQuestion() => AskJump = null;

    // 會掉下去的：生物與可以拿的東西；地面、牆、家具不會
    private static bool CanFall(GameObject o) => !o.HasPart<Pit>() && (o.IsCreature || o.GetPart<Physics>()?.Takeable == true);

    // 從那一格掉下去會到哪一區、掉幾層；沒有坑洞、下面沒有世界了是 null
    public (Zone Zone, int Levels)? FallFrom(Zone zone, int x, int y)
    {
        var levels = 0;
        var at = zone;
        while (at.PitAt(x, y) is { } pit)
        {
            var before = levels;
            for (var i = 0; i < pit.Levels && ZoneManager.Exists(at.WX, at.WY, at.Z + 1); i++)
            {
                at = World.GetZone(at.WX, at.WY, at.Z + 1);
                levels++;
            }
            if (levels == before) break;
        }
        return levels == 0 ? null : (at, levels);
    }

    // 走進會掉超過 1 層的坑洞：記下來等畫面問。回傳要不要先停在這裡
    internal bool AsksBeforeJump(int dx, int dy)
    {
        if (jumping || Zone.PitAt(Player.X + dx, Player.Y + dy) == null || FallFrom(Zone, Player.X + dx, Player.Y + dy) is not { Levels: > 1 }) return false;
        AskJump = (dx, dy);
        return true;
    }

    private bool jumping;

    public void AnswerJump(bool jump)
    {
        var way = AskJump;
        AskJump = null;
        if (!jump || way is not { } d) return;
        jumping = true;
        PlayerStep(d.dx, d.dy);
        jumping = false;
    }

    // 剛走進、剛落在坑洞那一格的東西都往下掉，踩滑的滑一格。冒險者與生物做完動作之後呼叫；沒有坑洞的區不花時間
    internal void SettleFalls()
    {
        while (slipping.TryDequeue(out var slipped)) Slide(slipped);
        while (World.Falling.TryDequeue(out var o))
            if (o.Zone is { } zone && CanFall(o) && FallFrom(zone, o.X, o.Y) is { } bottom) Fall(o, bottom.Zone, bottom.Levels);
    }

    private void Fall(GameObject o, Zone to, int levels)
    {
        var pit = o.Zone!.PitAt(o.X, o.Y)!;
        var (x, y) = Landing(o, to);
        if (Witnessed(o)) Log.Add($"{o.Name}掉進{pit.Parent.BaseName}。");
        if (o == Player)
        {
            InterruptAuto("你掉下去了");
            KeepRunning(Zone);
            Zone.Remove(o);
            Arrive(to, x, y);
            Log.Add(levels > 1 ? "你一直往下掉！" : pit.Message);
        }
        else
        {
            o.Zone.Remove(o);
            if (o.IsCreature)
            {
                ForgetPlaces(o);
                to.Add(o, x, y);
            }
            else o = to.Drop(o, x, y);
            if (Witnessed(o)) Log.Add($"{o.Name}從上面掉下來。");
        }
        // 掉 1 層不受傷；2 層以上受「層數 d20＋100＋25×層數」（InflictFallDamage）
        if (levels > 1) Damage.Deal(o, FallDamage(levels, rng), null, new[] { DamageTags.Falling });
    }

    public static int FallDamage(int levels, Random rng) =>
        levels <= 1 ? 0 : Enumerable.Range(0, levels).Sum(_ => rng.Next(1, 21)) + 100 + 25 * levels;

    // 落在同一格；進不去就放 2 格內最近的，都沒有還是放同一格
    private static (int x, int y) Landing(GameObject o, Zone to)
    {
        bool Fits(int x, int y) => o.IsCreature ? to.CanEnter(o, x, y) : to.ObjectsAt(x, y).All(t => t.GetPart<Physics>()?.Solid != true);
        var spots = from dx in Enumerable.Range(-2, 5) from dy in Enumerable.Range(-2, 5)
            where dx * dx + dy * dy <= 4 && Zone.Inside(o.X + dx, o.Y + dy) && Fits(o.X + dx, o.Y + dy)
            orderby dx * dx + dy * dy
            select (o.X + dx, o.Y + dy);
        return spots.FirstOrDefault((o.X, o.Y));
    }
}
