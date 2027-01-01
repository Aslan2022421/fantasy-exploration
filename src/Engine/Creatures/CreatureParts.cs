using System.Globalization;

namespace FantasyExploration.Engine;

// 大腦（照 Qud 的 Brain）：屬於哪一派、記著誰的恩怨、會不會閒晃。敵不敵對問 GameState 的 IsHostile、FeelingOf。
// 藍圖標籤 Restless 是每次無聊都去閒晃，Wanderer 是隨便亂走幾步（StrollSteps 是還要走幾步）的那一型，不管 Wanders。
// Faction 是派系的編號（Factions），空字串是沒有派系，對誰都是 0；Calm 是溫和（好感 −50～−1 當 0），Aggressive 是好戰（好感不到 50 一律最多 −50）。
// TargetId 是正在追殺誰（編號，看不到也照樣追；0 是沒有），Waiting 是打完之後接著打的；Locked 是目標就是冒險者；LostCount 是距離超過 80 累計幾次；
// ChaseTurns 是鎖定後沒打到目標、一直在追的行動次數；PathFails 是連續幾次找不到路；WaitTurns 是還要原地等幾次行動；
// Errand 是正要去做的閒事（GameState.VillageLife），ErrandX／ErrandY 是在哪一格；WanderX／WanderY 是正在閒晃的目標格，HomeX／HomeY 是出生的那一格（不閒晃的會走回去），-1 表示沒有
public sealed class Brain : Part, IHandle<TookDamageEvent>
{
    public string Faction { get; set; } = "";
    public bool Calm { get; set; }
    public bool Aggressive { get; set; }
    public int SightRadius { get; set; } = 8;
    public bool Wanders { get; set; } = true;

    // 冒險者當目標時記這個數，不用編號
    public const int PlayerTarget = -1;
    public int TargetId { get; set; }

    // 是不是在追冒險者
    public bool Locked
    {
        get => TargetId == PlayerTarget;
        set
        {
            if (value) TargetId = PlayerTarget;
            else if (Locked) TargetId = 0;
        }
    }

    // 等候名單，存檔用：編號用 ; 分開
    private readonly List<int> waiting = new();
    public string Waiting
    {
        get => string.Join(';', waiting);
        set
        {
            waiting.Clear();
            waiting.AddRange(value.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse));
        }
    }

    public void Queue(int id)
    {
        if (id != TargetId && !waiting.Contains(id)) waiting.Add(id);
    }

    // 等候名單的第一個；沒有是 0
    public int Dequeue()
    {
        if (waiting.Count == 0) return 0;
        var id = waiting[0];
        waiting.RemoveAt(0);
        return id;
    }

    // 忘了在追誰
    public void ForgetTargets()
    {
        waiting.Clear();
        TargetId = LostCount = ChaseTurns = PathFails = WaitTurns = 0;
    }

    // 村民上次去店裡買東西是哪一天（Calendar.Ticks 算的天數）
    public int ShopDay { get; set; } = -1;
    internal void Shopped(int day) => ShopDay = day;

    public int LostCount { get; set; }
    public int ChaseTurns { get; set; }
    public int PathFails { get; set; }
    public int WaitTurns { get; set; }
    public int WanderX { get; set; } = -1;
    public int WanderY { get; set; } = -1;
    public int HomeX { get; set; } = -1;
    public int HomeY { get; set; } = -1;
    public int StrollSteps { get; set; }

    // 自己的床在哪一格，-1 是沒有；BedUp 是在旅店二樓。NightWatch 是守夜的衛兵（GameState.Nights）
    public int BedX { get; set; } = -1;
    public int BedY { get; set; } = -1;
    public bool BedUp { get; set; }
    public bool NightWatch { get; set; }
    internal void SleepsAt(int x, int y, bool up) => (BedX, BedY, BedUp) = (x, y, up);
    internal void WatchesNights() => NightWatch = true;

    // 睡到一半醒來，到第幾回合以前不回去睡（GameState.Nights）
    public int AwakeUntil { get; set; }
    internal void StayUp(int until) => AwakeUntil = until;

    // 正在工作、喝酒、聊天，做到第幾回合；0 是沒有（GameState.Leisure）
    public int BusyUntil { get; set; }
    internal void KeepBusy(int until) => BusyUntil = until;

    public string Errand { get; set; } = "";
    public int ErrandX { get; set; } = -1;
    public int ErrandY { get; set; } = -1;

    // 屬於哪一派
    internal void JoinFaction(string faction) => Faction = faction;

    // 出生、或要守著的那一格
    internal void SetHome(int x, int y) => (HomeX, HomeY) = (x, y);

    // 不閒晃，離開了就走回出生的那一格
    internal void StayHome() => Wanders = false;

    // 換了地方，原本要走去、要走回去的格子不算數
    internal void ForgetSpots() => WanderX = WanderY = HomeX = HomeY = -1;

    // 去做一件閒事；做完或不做了
    internal void SetErrand(string errand, int x, int y) => (Errand, ErrandX, ErrandY) = (errand, x, y);
    internal void EndErrand() => Errand = "";

    // 原地等幾次行動
    internal void Pause(int turns) => WaitTurns = turns;

    // 隨便亂走幾步
    internal void SetStroll(int steps) => StrollSteps = steps;

    private readonly List<Opinion> opinions = new();

    // 恩怨，存檔用：「對誰:種類:幾倍:第幾回合」用 ; 分開
    public string Opinions
    {
        get => string.Join(';', opinions.Select(o => FormattableString.Invariant($"{o.Target}:{o.Kind}:{o.Magnitude}:{o.Turn}")));
        set
        {
            opinions.Clear();
            foreach (var p in value.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')))
                opinions.Add(new Opinion(int.Parse(p[0]), Enum.Parse<OpinionKind>(p[1]), double.Parse(p[2], CultureInfo.InvariantCulture), long.Parse(p[3])));
        }
    }

    // 對 other 的恩怨合計；過期的不算
    public int OpinionOf(GameObject other, long now) =>
        other.Id == 0 ? 0 : opinions.Where(o => o.Target == other.Id && !o.Expired(now)).Sum(o => o.Points);

    public bool HasOpinion(GameObject other, OpinionKind kind) => other.Id != 0 && opinions.Any(o => o.Target == other.Id && o.Kind == kind);

    // 被誰意外傷過幾次，存檔用：「誰:幾次」用 ; 分開
    private readonly Dictionary<int, int> mishaps = new();
    public string Mishaps
    {
        get => string.Join(';', mishaps.Select(m => $"{m.Key}:{m.Value}"));
        set
        {
            mishaps.Clear();
            foreach (var p in value.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':'))) mishaps[int.Parse(p[0])] = int.Parse(p[1]);
        }
    }

    // 被 attacker 意外傷過幾次；hurt 是這次也算
    public int CountMishap(GameObject attacker, bool hurt)
    {
        var id = attacker.EnsureId();
        var times = mishaps.GetValueOrDefault(id) + (hurt ? 1 : 0);
        if (hurt) mishaps[id] = times;
        return times;
    }

    // 記一筆恩怨：同一種再發生就累加到上限，時間重新算；還在間隔內的不算（Brain.AddOpinion）
    public void AddOpinion(GameObject other, OpinionKind kind, long now, double magnitude = 1)
    {
        opinions.RemoveAll(o => o.Expired(now));
        var id = other.EnsureId();
        var (_, limit, cooldown) = Opinion.Rule(kind);
        if (opinions.FirstOrDefault(o => o.Target == id && o.Kind == kind) is not { } old)
        {
            opinions.Add(new Opinion(id, kind, Math.Min(limit, magnitude), now));
            return;
        }
        if (now - old.Turn < cooldown) return;
        opinions.Remove(old);
        opinions.Add(old with { Magnitude = Math.Min(limit, old.Magnitude + magnitude), Turn = now });
    }

    // 對 other 的壞印象全部忘掉（Brain.Forgive）
    public void Forgive(GameObject other)
    {
        if (other.Id != 0) opinions.RemoveAll(o => o.Target == other.Id && o.Points < 0);
    }

    // 被打立刻回神，不再等
    public bool HandleEvent(TookDamageEvent e)
    {
        WaitTurns = 0;
        return true;
    }
}

// 死了在原地留下屍體（照 Qud 的 Corpse）：屍體照 CorpseBlueprint 生，名稱是「某某的屍體」，顏色跟著死者
public sealed class Corpse : Part, IHandle<DeathEvent>
{
    public string CorpseBlueprint { get; set; } = "Corpse";

    // 屍體多重；照 Qud 的同類（狗 10、山羊 40、鬣狗人 40、人形 80）
    public int Weight { get; set; } = 5;

    // 留下屍體的機率（百分比，T4；照 Qud 的 Dog 100、Goat 10、Snapjaw 90、BaseHumanoid 90）
    public int Chance { get; set; } = 100;

    // 屍體切得到哪一種肉（藍圖名）；空的切不到
    public string Meat { get; set; } = "";

    public bool HandleEvent(DeathEvent e)
    {
        var zone = Parent.Zone;
        if (zone == null || !GameObjectFactory.Has(CorpseBlueprint)) return true;
        // 被燒死（Fire、Heat）的不留屍體
        if (Parent.LastDamageTags.Contains(DamageTags.Fire) || Parent.LastDamageTags.Contains(DamageTags.Heat)) return true;
        var rng = zone.World?.Game?.Actions.Rng ?? Random.Shared;
        if (Chance <= 0 || (Chance < 100 && rng.Next(100) >= Chance)) return true;
        var corpse = GameObjectFactory.Create(CorpseBlueprint);
        var r = corpse.GetPart<Render>();
        if (r != null)
        {
            r.DisplayName = Parent.Name + "的屍體";
            r.Color = Parent.GetPart<Render>()?.Color ?? r.Color;
        }
        var beast = Parent.GetPart<BeastLife>();
        if (corpse.GetPart<Physics>() is { } body) body.Weight = beast is { Young: true } ? Math.Max(1, Weight / 2) : Weight;
        if (Meat != "") corpse.AddPart(new Butcherable { Meat = Meat, Amount = 1 }); // R25：成年的野獸切肉也改回一份，幼崽一樣一份
        zone.Drop(corpse, Parent.X, Parent.Y);
        return true;
    }
}
