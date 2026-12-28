namespace FantasyExploration.Engine;

public sealed partial class GameObject
{
    // 是冒險者的同伴
    public bool IsCompanion => HasPart<Companion>();
}

// 冒險者的同伴（照 Qud 的 Brain.PartyLeader）：掛著就是同伴，離隊就拿掉。指令記在這裡，跟著存檔走。規格見 design/companions.md
public sealed class Companion : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string AttackTarget = "CompanionAttackTarget", ToggleEngagement = "CompanionToggleEngagement", Come = "CompanionCome",
        GiveItems = "CompanionGiveItems", MoveTo = "CompanionMoveTo", ChangeFollowDistance = "CompanionChangeFollowDistance",
        Stay = "CompanionStay", Rename = "CompanionRename", Dismiss = "CompanionDismiss";

    // 跟隨距離：近、中、遠（GameObject.HandleInventoryActionEvent）；玩家的手下預設近
    public static readonly (string Name, int Distance)[] Distances = { ("近", 1), ("中", 5), ("遠", 9) };

    public int FollowDistance { get; set; } = 1;

    // 留在原地；只防守（不自己找目標，被打才還手）
    public bool Staying { get; set; }
    public bool Defensive { get; set; }

    // 奉命去打的那一個（編號），不敵對也照打；0 是沒有
    public int Ordered { get; set; }

    // 奉命走到哪一格、還能走幾步；-1 是沒有
    public int MoveX { get; set; } = -1;
    public int MoveY { get; set; } = -1;
    public int MoveSteps { get; set; }

    // 走不到冒險者身邊時，第幾回合之後再找路、再試附近的格子
    public int NextPath { get; set; }
    public int NextAltPath { get; set; }

    // 入隊以前叫什麼（「矮人村民」），離隊時換回來
    public string OldName { get; set; } = "";
    public bool Renamed { get; set; }

    // 選單的字母照 Qud 的 InventoryActions.xml
    public bool HandleEvent(GetActionsEvent e)
    {
        void Add(string command, char key, string text, int reach = ObjectAction.Anywhere) => e.Add(new ObjectAction(command, key, text) { Reach = reach });
        Add(AttackTarget, 'A', "叫去攻擊目標");
        Add(ToggleEngagement, 'E', Defensive ? "主動攻擊" : "只防守");
        if (Staying) Add(Come, 'C', "跟上");
        else Add(Stay, 'S', "留下");
        Add(MoveTo, 'M', "走到指定的格子");
        Add(ChangeFollowDistance, 'F', "跟隨距離");
        if (Parent.HasPart<Inventory>()) Add(GiveItems, 'G', "給東西", 1);
        // 本來就有名字的人不肯改，不列出來
        if (e.Game.CanRename(Parent)) Add(Rename, 'R', "改名");
        Add(Dismiss, 'D', "解散");
        return true;
    }

    // 要選格子、開視窗的由畫面接手（PlaceMenus.Companions）
    public bool HandleEvent(PerformActionEvent e)
    {
        switch (e.Command)
        {
            case ToggleEngagement: e.Game.ToggleEngagement(Parent); break;
            case Come: e.Game.TellToCome(Parent); break;
            case Stay: e.Game.TellToStay(Parent); break;
            case Dismiss: e.Game.Dismiss(Parent); break;
        }
        return true;
    }
}
