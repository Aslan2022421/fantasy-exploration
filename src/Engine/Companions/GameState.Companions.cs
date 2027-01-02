namespace FantasyExploration.Engine;

// 請人入隊的回答：好、聲望不夠、隊伍滿了
public enum JoinAnswer { Yes, Unknown, Full }

// 同伴（規格與出處見 design/companions.md）：誰是同伴、入隊、離隊、下指令。跟著走與打誰在 GameState.Following.cs
public sealed partial class GameState
{
    // 含冒險者最多 6 人（第三之書的 h0601.html）
    public const int MaxCompanions = 5;

    // 請人入隊花的聲望：200＋（對方的等級−冒險者的等級）× 12，至少 50（Qud 的 WaterRitualJoinParty）
    public const int JoinReputation = 200, JoinReputationPerLevel = 12, JoinReputationLeast = 50;

    // 下一個指令花多少；給東西、改名是一個動作（GameObject.CompanionDirectionEnergyCost）
    public const int OrderCost = 100;

    // 說話的聲音傳幾格，隔一格牆少多少（GameObject.IsAudible、Zone.FastFloodAudibilityAnyProcess）
    private const int VoiceRange = 20, VoiceLostInWall = 10;

    // 最近幾格的同伴：分到經驗、會對事情說話（Experience.HandleEvent(AwardXPEvent)）
    public const int CompanyRange = 10;

    // 讀檔後第一次問的時候，從各區找出掛著 Companion 的
    private List<GameObject>? party;

    public List<GameObject> Companions
    {
        get
        {
            party ??= World.Zones.Values.SelectMany(z => z.Creatures).Where(o => o.IsCompanion).ToList();
            party.RemoveAll(o => o.IsDead || o.Zone == null || !o.IsCompanion);
            return party;
        }
    }

    // 兩個區寬以內的同伴，近的在前（XRLCore 的 CmdCompanions）
    public List<GameObject> CompanionsNearby => OnWorldMap ? new() : Companions.Where(o => DistanceBetween(o, Player) <= Zone.Width * 2).OrderBy(o => DistanceBetween(o, Player)).ToList();

    public int DistanceTo(GameObject o) => DistanceBetween(o, Player);

    // 冒險者與同伴是同一隊
    internal bool SameParty(GameObject a, GameObject b) => (a == Player || a.IsCompanion) && (b == Player || b.IsCompanion);

    // ---- 入隊與離隊 ----

    // 請得動的人：有名字、會說話、有派系的一般村民；首領與做生意的不走，有事要託、託了你還沒結束、或等著收你手上東西的也不走
    public bool CanAskToJoin(GameObject o) => !o.IsCompanion && !o.IsDead && o.GetPart<Talker>() is { QuestGiver: false } && !o.HasPart<Restocker>() && !o.IsTrader
        && o.GetPart<Brain>() is { } brain && Factions.Get(brain.Faction) != null && MatterText(o) == "" && !IsSought(o);

    public int JoinCost(GameObject o) => Math.Max(JoinReputationLeast, JoinReputation + (o.Stat(Stats.Level, 1) - Level) * JoinReputationPerLevel);

    public JoinAnswer AskToJoin(GameObject o)
    {
        if (Companions.Count >= MaxCompanions) return JoinAnswer.Full;
        var faction = o.GetPart<Brain>()!.Faction;
        var cost = JoinCost(o);
        if (ReputationWith(faction) < cost) return JoinAnswer.Unknown;
        ChangeReputation(faction, -cost);
        Join(o);
        return JoinAnswer.Yes;
    }

    // 成為同伴：對冒險者的恩怨清掉（Brain.SetPartyLeader 的 Forgive），改用自己的名字稱呼；
    // 人形的有背包與身體部位，給的裝備才用得上
    public void Join(GameObject o)
    {
        var here = Companions;
        var brain = o.GetPart<Brain>()!;
        var mate = o.AddPart(new Companion());
        Settle(brain);
        brain.Forgive(Player);
        if (o.HasPart<Talker>() && o.GetPart<Render>() is { } look)
        {
            mate.OldName = look.DisplayName;
            look.DisplayName = Person.Of(o).Name;
        }
        if (o.HasTag("Humanoid"))
        {
            if (!o.HasPart<Inventory>()) o.AddPart(new Inventory());
            if (!o.HasPart<Body>()) o.AddPart(new Body());
        }
        if (o.GetStat(Stats.XP) == null) o.Statistics[Stats.XP] = new Statistic { Name = Stats.XP, BaseValue = 0, Min = 0, Max = int.MaxValue };
        here.Add(o);
        Log.Add($"{o.Name}加入了你的隊伍。");
    }

    // 解散：回到原本的派系，在原地照自己的習性過（Proselytized.Remove）
    public void Dismiss(GameObject o)
    {
        if (!CanTell(o)) return;
        var mate = o.GetPart<Companion>()!;
        Log.Add($"{o.Name}離開了你的隊伍。");
        Speak(o, "mate.leave");
        if (mate is { OldName.Length: > 0, Renamed: false }) o.GetPart<Render>()!.DisplayName = mate.OldName;
        o.RemovePart(mate);
        Settle(o.GetPart<Brain>()!);
        Spend(OrderCost);
    }

    // 放下手上所有的事
    private static void Settle(Brain brain)
    {
        brain.ForgetTargets();
        brain.ForgetSpots();
        brain.SetStroll(0);
    }

    // ---- 指令 ----

    // 聽不聽得到（GameObject.CheckCompanionDirection）；聽不到寫一句，不花時間
    public bool CanTell(GameObject o)
    {
        if (PlayerDead || !o.IsCompanion) return false;
        if (Hears(o)) return true;
        Log.Add($"{o.Name}聽不到你說話！");
        return false;
    }

    // 從冒險者那一格往外傳：20 格以內，穿過一格擋路的東西少 10
    private bool Hears(GameObject o)
    {
        if (o.Zone != Zone) return false;
        var seen = new HashSet<(int x, int y)> { (Player.X, Player.Y) };
        var queue = new Queue<(int x, int y, int Range)>();
        queue.Enqueue((Player.X, Player.Y, VoiceRange));
        while (queue.Count > 0)
        {
            var (x, y, range) = queue.Dequeue();
            if ((x, y) == (o.X, o.Y)) return true;
            if (Zone.ObjectsAt(x, y).Any(t => t.GetPart<Physics>()?.Solid == true && !t.IsWater) && (range -= VoiceLostInWall) <= 0) continue;
            foreach (var (nx, ny) in Neighbors(x, y))
                if (Math.Max(Math.Abs(nx - Player.X), Math.Abs(ny - Player.Y)) <= range && seen.Add((nx, ny))) queue.Enqueue((nx, ny, range));
        }
        return false;
    }

    // 去打那一格的生物；不敵對的也打。自己人不行（Kill 的 SameParty）
    public bool OrderAttack(GameObject o, int x, int y)
    {
        if (!CanTell(o)) return false;
        if (!Visible[x, y]) { Log.Add("只能選看得到的格子。"); return false; }
        if (Zone.CreatureAt(x, y) is not { } target || SameParty(target, Player)) { Log.Add("那裡沒有可以攻擊的對象。"); return false; }
        var (brain, mate) = (o.GetPart<Brain>()!, o.GetPart<Companion>()!);
        Settle(brain);
        StopMoving(mate);
        SetTarget(brain, TargetIdOf(target));
        mate.Ordered = brain.TargetId;
        Log.Add($"你叫{o.Name}去攻擊{target.Name}。");
        Spend(OrderCost);
        return true;
    }

    // 走到那一格，途中不打；留下的改成在新的地方留下
    public bool OrderMove(GameObject o, int x, int y)
    {
        if (!CanTell(o)) return false;
        if (!Seen[x, y]) { Log.Add("只能選探索過的格子。"); return false; }
        if ((x, y) == (o.X, o.Y)) return false;
        var (brain, mate) = (o.GetPart<Brain>()!, o.GetPart<Companion>()!);
        Settle(brain);
        if (mate.Staying) StayAt(brain, x, y);
        (mate.MoveX, mate.MoveY, mate.MoveSteps, mate.Ordered) = (x, y, OrderedSteps, 0);
        Log.Add($"你叫{o.Name}走過去。");
        Spend(OrderCost);
        return true;
    }

    public void TellToStay(GameObject o)
    {
        if (o.GetPart<Companion>() is not { Staying: false } mate || !CanTell(o)) return;
        var brain = o.GetPart<Brain>()!;
        Settle(brain);
        StopMoving(mate);
        StayAt(brain, o.X, o.Y);
        (mate.Staying, mate.Ordered) = (true, 0);
        Log.Add($"你叫{o.Name}留在這裡。");
        Spend(OrderCost);
    }

    public void TellToCome(GameObject o)
    {
        if (o.GetPart<Companion>() is not { Staying: true } mate || !CanTell(o)) return;
        mate.Staying = false;
        Log.Add($"你叫{o.Name}跟上來。");
        Spend(OrderCost);
    }

    public void ToggleEngagement(GameObject o)
    {
        if (!CanTell(o)) return;
        var mate = o.GetPart<Companion>()!;
        mate.Defensive = !mate.Defensive;
        Log.Add(mate.Defensive ? $"你叫{o.Name}只防守。" : $"你叫{o.Name}主動攻擊。");
        Spend(OrderCost);
    }

    public void SetFollowDistance(GameObject o, int distance)
    {
        if (!CanTell(o)) return;
        o.GetPart<Companion>()!.FollowDistance = distance;
        Log.Add($"你叫{o.Name}{(distance <= 1 ? "跟近一點" : $"隔 {distance} 格跟著")}。");
        Spend(OrderCost);
    }

    // 本來就有名字的不肯改；改過的可以再改（GameObject.HandleRename）
    public bool CanRename(GameObject o) => o.GetPart<Companion>() is { } mate && (mate.Renamed || !o.HasPart<Person>());

    public void Rename(GameObject o, string name)
    {
        name = name.Trim();
        if (PlayerDead || name.Length == 0 || !CanRename(o) || o.GetPart<Render>() is not { } look) return;
        Log.Add($"你開始叫{look.DisplayName}「{name}」。");
        look.DisplayName = name;
        if (o.GetPart<Person>() is { } person) person.Rename(name);
        o.GetPart<Companion>()!.Renamed = true;
        Spend(ActionManager.ActionCost);
    }

    // 給東西的畫面關掉：花一個動作，同伴換上比較好的裝備（TradeUI、Brain.PerformReequip）
    public void FinishGiving(GameObject o)
    {
        if (PlayerDead || !o.IsCompanion) return;
        Reequip(o);
        Spend(ActionManager.ActionCost);
    }

    // 不打 target 了：冒險者從選單取消目標時，同伴也停手（GameObject.HandleInventoryActionEvent 的 Untarget）
    public void CallOff(GameObject target)
    {
        foreach (var o in Companions)
        {
            var brain = o.GetPart<Brain>()!;
            if (brain.TargetId != target.Id || target.Id == 0) continue;
            o.GetPart<Companion>()!.Ordered = 0;
            NextTarget(brain);
        }
    }

    // 留在這一格；會閒晃的不記，打完人就在新的地方留著（Brain.Stay）
    private static void StayAt(Brain brain, int x, int y)
    {
        if (!brain.Wanders) brain.SetHome(x, y);
    }

    private static void StopMoving(Companion mate) => (mate.MoveX, mate.MoveY, mate.MoveSteps) = (-1, -1, 0);

    // ---- 死亡 ----

    // 還沒給玩家看的同伴死訊；畫面顯示完就清掉
    public List<string> CompanionDeaths { get; } = new();

    // 畫面拿去顯示，拿走就清掉
    public List<string> TakeCompanionDeaths()
    {
        var lines = CompanionDeaths.ToList();
        CompanionDeaths.Clear();
        return lines;
    }

    internal void CompanionDied(GameObject o, GameObject? killer)
    {
        var cause = Damage.DeathCause(o.LastDamageTags, killer);
        var line = $"你的同伴{o.Name}死了{(cause == "你死了" ? "" : $"：{cause}")}。";
        AddLine(LogColor.Mark('r', line));
        CompanionDeaths.Add(line);
        Remark("mate.death", ("name", o.Name));
    }

    // ---- 說話 ----

    // 同伴照自己的脾氣說一句，寫進訊息
    private void Speak(GameObject o, string id, params (string Key, string Value)[] with)
    {
        if (o.HasPart<Talker>()) Log.Add($"{o.Name}：「{Speech.Say(id, Person.Of(o), with)}」");
    }

    // 出了事，離冒險者最近、10 格以內能說話的同伴說一句
    internal void Remark(string id, params (string Key, string Value)[] with)
    {
        if (Companions.Where(o => o.Zone == Zone && o.HasPart<Talker>() && DistanceBetween(o, Player) <= CompanyRange && CanActNow(o))
                .MinBy(o => DistanceBetween(o, Player)) is { } near) Speak(near, id, with);
    }
}
