namespace FantasyExploration.Engine;

// 遺跡裡的墓碑、壁畫、雕像（照 Qud 的 SultanMural、SultanShrine）：記著哪一段史事，看了就記進日誌（GameState.Read）
public sealed class Monument : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Read = "ReadMonument";

    public string FactId { get; set; } = "";
    // 那一段前面寫的，例如「碑上刻著」
    public string Intro { get; set; } = "";

    public string? Text => Parent.Zone?.World?.Ruins.Facts.FirstOrDefault(f => f.Id == FactId) is { } fact ? $"{Intro}：「{fact.Text}」" : null;

    public bool HandleEvent(GetActionsEvent e)
    {
        if (!e.Held) e.Add(new ObjectAction(Read, 'R', "看上面寫什麼") { Default = 10, Use = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Read) e.Game.Read(Parent);
        return true;
    }
}

// 牆上的機關（照 Qud 的 Walltrap 與 WalltrapClockworkBeetles）：冒險者看到它之後才開始，每 Interval 回合發動一次，
// 發動前一回合變色；往四邊三格以內的空地放出一隻，總共 Left 隻。Flame 是噴火的一種：沒有次數上限，
// 往四邊各噴 6 格，碰到牆停，噴到的生物受 3d5＋12 點火焰傷害、體溫加 2d50＋200。
// 自訂：Qud 四邊各放一隻，我們一次一隻（使用者定）
public sealed class WallTrap : Part, IHandle<EndTurnEvent>
{
    private const int Interval = 3, Distance = 3, FlameDistance = 6;
    private const int FlameDamageBonus = 12, FlameHeatBonus = 200;
    private const string FlameDamage = "3d5", FlameHeat = "2d50";
    private const DfColor Quiet = DfColor.DarkGray, Warm = DfColor.Red, Ready = DfColor.Yellow;

    public string Spawn { get; set; } = "";
    public int Left { get; set; } = 30;
    public int Turn { get; set; }
    public bool Seen { get; set; }
    public bool Flame { get; set; }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.Zone is not { World.Game: { } game } zone || (!Flame && Left <= 0)) return true;
        if (!Seen && (game.Zone != zone || !game.Visible[Parent.X, Parent.Y])) return true;
        Seen = true;
        Turn++;
        if (Turn >= Interval)
        {
            Turn = 0;
            if (Flame) Spray(zone, e.Rng);
            else if (Release(zone, e.Rng)) Left--;
        }
        Parent.GetPart<Render>()!.Color = !Flame && Left <= 0 ? Quiet : Turn == Interval - 1 ? Ready : Warm;
        return true;
    }

    // 噴火：往四邊各噴 6 格，碰到牆停；噴到的生物受 3d5＋12 點火焰傷害，體溫加 2d50＋200
    private void Spray(Zone zone, Random rng)
    {
        var cells = new List<(int x, int y)>();
        foreach (var (dx, dy) in RuinPlan.Sides)
            for (var i = 1; i <= FlameDistance; i++)
            {
                int x = Parent.X + dx * i, y = Parent.Y + dy * i;
                if (!Zone.Inside(x, y) || zone.ObjectsAt(x, y).Any(o => o.HasTag("Wall"))) break;
                cells.Add((x, y));
            }
        foreach (var c in zone.Creatures.Where(c => cells.Contains((c.X, c.Y))).ToList())
        {
            var damage = Dice.Roll(FlameDamage, rng) + FlameDamageBonus;
            Damage.Deal(c, damage, null, new[] { DamageTags.Fire },
                report: dealt => { if (dealt > 0) c.Say($"{c.Name}被火噴到，受到 {dealt} 點傷害。", badFor: c.HasTag("Player")); });
            Thermal.Heat(c, Dice.Roll(FlameHeat, rng) + FlameHeatBonus);
        }
    }

    // 每一邊由近到遠找第一格空地，挑一邊放出來
    private bool Release(Zone zone, Random rng)
    {
        var creature = GameObjectFactory.Create(Spawn, rng, zone.Tier);
        var spots = new List<(int x, int y)>();
        foreach (var (dx, dy) in RuinPlan.Sides)
            for (var i = 1; i <= Distance; i++)
            {
                int x = Parent.X + dx * i, y = Parent.Y + dy * i;
                if (!Zone.Inside(x, y) || zone.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true)) break;
                if (!zone.CanEnter(creature, x, y) || zone.PitAt(x, y) != null) continue;
                spots.Add((x, y));
                break;
            }
        if (spots.Count == 0) return false;
        var spot = spots[rng.Next(spots.Count)];
        zone.Add(creature, spot.x, spot.y);
        return true;
    }
}
