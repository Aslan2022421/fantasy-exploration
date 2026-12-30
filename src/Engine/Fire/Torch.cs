namespace FantasyExploration.Engine;

// 火把（照 Qud 的 TorchProperties）：拿在手上自動點著，放進背包、卸下就熄；點著時每回合燒掉 1 份燃料，拿著淋雨燒 2 份，燒完就沒了。
// 亮不亮是同一樣東西上的 LightSource。燃料不一樣的不會併疊（GameObject.SameAs 比每個屬性）
public sealed class Torch : Part, IHandle<EndTurnEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string LightIt = "TorchLight", PutOut = "TorchExtinguish";

    // 點著放在地上的火把加熱同一格的生物：每回合 25% 機率 +400，體溫 400 以上不加
    public const int HeatPercent = 25, HeatAmount = 400, HeatMaxTemp = 400;

    public int Fuel { get; set; } = 5000;

    // 冒險者自己點著的：白天也不自動熄（使用者定）。熄掉、或到了本來就會自動點的時候就重新算
    public bool ByHand { get; set; }

    public bool Lit => Parent.GetPart<LightSource>()?.Lit == true;

    // 拿著它的人；放在背包、投擲武器格、地上是 null
    private GameObject? HeldBy => Parent.Holder is { } o && o.GetPart<Body>() is { } body
        && (body.In("RightHand") == Parent || body.In("LeftHand") == Parent) ? o : null;

    // 在地上、那一格的水到了要涉水的深度（Qud 的 IsUnlightableBecauseOfSubmersion）；拿在手上走進水裡不算
    private bool Submerged => Parent.Zone?.WaterDepth(Parent.X, Parent.Y) >= LiquidVolume.WadingDepth;

    // 沾著不易燃的液體點不著（Qud 的 IsUnlightableBecauseOfLiquidCovering）：易燃不到 30
    private bool Drenched => Parent.GetEffect<LiquidCoveredEffect>() is { } wet && wet.Liquid.Mean(l => l.Combustibility) < 30;

    // 剛沾到液體：點著的會熄
    internal void GotWet()
    {
        if (!Lit || !Drenched) return;
        Set(false);
        if (Parent.FindGame() is { } game && HeldBy == game.Player) game.Log.Add($"{Parent.PlainName}溼了，熄掉了。");
    }

    public void Set(bool lit)
    {
        if (Parent.GetPart<LightSource>() is { } light) light.Lit = lit && Fuel > 0 && !Drenched;
        if (!Lit) ByHand = false;
    }

    // 裝上、放進背包、卸下之後：在手上就點著，不然就熄
    internal void Moved() => Set(HeldBy != null);

    // 名字後面寫剩多少，點著跟沒點的說法不同
    public string Suffix => $"（{(Lit, Fuel) switch
    {
        (true, > 3500) => "熾烈",
        (true, > 2000) => "明亮",
        (true, > 500) => "昏暗",
        (true, _) => "將熄",
        (false, > 3500) => "全新",
        (false, > 2000) => "燒過一半",
        (false, > 500) => "快燒完",
        _ => "只剩一點",
    }}）";

    public bool HandleEvent(EndTurnEvent e)
    {
        var game = Parent.FindGame();
        var holder = HeldBy;
        var mine = game != null && holder == game.Player;
        // 世界地圖上不燒，也不自動點熄
        if (mine && game!.OnWorldMap) return true;
        // 自動點熄：冒險者拿著的，地表白天熄掉（自己點著的不熄），晚上與地下點著，不花時間
        if (mine && game!.Options.AutoTorch)
        {
            if (game.Zone.Z != Zone.SurfaceZ || !game.Now.IsDay)
            {
                Set(true);
                ByHand = false;
            }
            else if (!ByHand) Set(false);
        }
        // 泡在水裡的熄掉
        if (Lit && Submerged) Set(false);
        // 點著放在地上的火把會加熱同一格的生物（拿在手上、放背包裡的不會）
        if (HeldBy == null && Lit && Parent.Zone is { } here)
            foreach (var c in here.ObjectsAt(Parent.X, Parent.Y).Where(o => o.IsCreature && !o.IsDead).ToList())
                if (Thermal.Of(c) < HeatMaxTemp && e.Rng.Next(100) < HeatPercent) Thermal.Heat(c, HeatAmount);
        if (!Lit) return true;
        var rained = holder is { Zone: { } at } && game?.SkyAt(at, holder.X, holder.Y) == Sky.Rain;
        Fuel = Math.Max(0, Fuel - (rained ? 2 : 1));
        if (Fuel > 0) return true;
        Set(false);
        game?.BurntOut(Parent, mine);
        return true;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (HeldBy != e.Game.Player) return true;
        e.Add(Lit ? new ObjectAction(PutOut, 'X', "熄滅") : new ObjectAction(LightIt, 'I', "點著"));
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command is not (LightIt or PutOut)) return true;
        if (e.Command == LightIt && Drenched)
        {
            e.Game.Log.Add($"{Parent.PlainName}溼了，點不著。");
            return true;
        }
        Set(e.Command == LightIt);
        ByHand = Lit;
        e.Game.Log.Add($"你{(Lit ? "點著" : "熄滅")}了{Parent.BaseName}。");
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
