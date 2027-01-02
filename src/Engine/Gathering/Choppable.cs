namespace FantasyExploration.Engine;

// 砍得到木材的樹（照 v0.1.7 的 objects.json：chop 一次就倒，得到 2～4 段，留下樹樁）；要拿斧頭照 DF 冒險模式。
// 香蕉樹、巨菇、晶柱在舊版沒有對應的木材，芒果樹與木瓜樹照香蕉樹，都沒有這個零件
public sealed class Choppable : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Chop = "ChopTree";

    public const string Snap = "SnapBranch";
    public bool Snapped { get; set; }

    // 哪一種木材（藍圖名）
    public string Wood { get; set; } = "";

    // 手上有斧頭時空白鍵才會直接砍
    public bool HandleEvent(GetActionsEvent e)
    {
        if (!Snapped && e.Game.HandsFree)
            e.Add(new ObjectAction(Snap, 'B', "折樹枝") { Use = true, Default = 10 });
        e.Add(new ObjectAction(Chop, 'C', "砍樹") { Use = e.Game.ChopTool != null, Default = 5 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Snap && !Snapped && e.Game.HandsFree)
        {
            Snapped = true;
            e.Game.Stow(GameObjectFactory.Create("Branch", e.Game.Actions.Rng));
            e.Energy = ActionManager.ActionCost;
        }
        if (e.Command == Chop && e.Game.ChopDown(this)) e.Energy = ActionManager.ActionCost;
        return true;
    }
}

public sealed partial class GameState
{
    internal bool HandsFree => Body.In("RightHand") == null && Body.In("LeftHand") == null;

    // 一棵幾段（v0.1.7 的 amount）
    private const string WoodPerTree = "2-4";

    // 手上能用的斧頭；鎬在 Qud 也算斧類，但不能拿來砍樹。沒有是 null
    public GameObject? ChopTool => new[] { Body.In("RightHand"), Body.In("LeftHand") }
        .FirstOrDefault(o => o is { IsBusted: false } && o.GetPart<MeleeWeapon>() is { Kind: WeaponKind.Axe } && !o.HasPart<DiggingTool>());

    // 砍倒一棵；回傳有沒有花時間。木材到了上限就砍不到，樹照樣倒
    internal bool ChopDown(Choppable tree)
    {
        if (ThreatNear) { Log.Add("附近有敵人，不能砍樹。"); return false; }
        if (ChopTool == null) { Log.Add("你手上沒有斧頭。"); return false; }
        var trunk = tree.Parent;
        var (x, y, name) = (trunk.X, trunk.Y, trunk.PlainName);
        Zone.Remove(trunk);
        Zone.Add(GameObjectFactory.Create("Stump", rng), x, y);
        var wood = tree.Wood;
        var count = HarvestCount(wood, Dice.Roll(WoodPerTree, rng));
        if (count == 0)
        {
            Log.Add($"你砍倒了{name}，沒有一段能用。");
            return true;
        }
        var got = GameObjectFactory.Create(wood, rng);
        got.GetPart<Stacker>()!.Count = count;
        Log.Add($"你砍倒了{name}，得到{got.PlainName}（{got.Count}）。");
        Stow(got);
        CheckQuestItems();
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
        return true;
    }
}
