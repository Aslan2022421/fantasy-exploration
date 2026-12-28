using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 對同伴下指令（Ctrl＋C，照 Qud 的 CmdCompanions）：要選格子、選距離、打字、開交易畫面的在這裡接
internal sealed partial class PlaceMenus
{
    // 從指定的格子開始選一格探索過的
    public required Action<string, int, int, Action<int, int>> PickFrom { get; init; }

    // 只有一個就直接開他的選單，好幾個就選
    public void CompanionsNearby()
    {
        var near = Game.CompanionsNearby;
        if (near.Count == 0)
        {
            Game.Log.Add(Game.Companions.Count == 0 ? "你沒有同伴。" : "同伴都不在附近。");
            host.Refresh();
        }
        else if (near.Count == 1) openActions(ActionsOf(near[0]));
        else host.Open(new WindowSpec("跟哪個同伴互動？", near.Select(o => new ListRow(o.GetPart<Render>(), o.Name, StateOf(o), () => openActions(ActionsOf(o)))).ToList()));
    }

    // 傷勢、離多遠、是不是留著（GetCompanionStatusEvent）
    private string StateOf(GameObject o) => $"{o.WoundLevel}　隔 {Game.DistanceTo(o)} 格{(o.GetPart<Companion>()!.Staying ? "　留在原地" : "")}";

    private static bool IsCompanionMenu(string command) =>
        command is Companion.AttackTarget or Companion.MoveTo or Companion.ChangeFollowDistance or Companion.GiveItems or Companion.Rename;

    private void CompanionMenu(GameObject o, string command)
    {
        host.Close();
        if (command == Companion.GiveItems)
        {
            if (Game.CanTrade(o, out var why)) { host.OpenTrade(o); return; }
            Game.Log.Add(why.Length > 0 ? why : "你從這裡做不到。");
        }
        else if (command == Companion.Rename)
        {
            if (Game.CanRename(o))
            {
                host.AskText(new TextSpec($"改名：{o.Name}", o.Name, 20, text => { host.Close(); Game.Rename(o, text); host.Refresh(); }, host.Close));
                return;
            }
            Game.Log.Add($"{o.Name}不想換名字。");
        }
        else if (Game.CanTell(o))
        {
            if (command == Companion.AttackTarget) pickCell($"{o.Name}去攻擊誰？", (x, y) => { Game.OrderAttack(o, x, y); host.Refresh(); });
            else if (command == Companion.MoveTo) PickFrom($"{o.Name}走到哪裡？", o.X, o.Y, (x, y) => { Game.OrderMove(o, x, y); host.Refresh(); });
            else
            {
                var now = o.GetPart<Companion>()!.FollowDistance;
                openActions(new ActionSpec($"{o.Name}跟多近？", o.GetPart<Render>(), Companion.Distances.Select((d, i) =>
                    new ActionItem("CMF"[i], $"{d.Name}（{d.Distance} 格）", () => { host.Close(); Game.SetFollowDistance(o, d.Distance); host.Refresh(); })).ToList(), (o.X, o.Y))
                    { Selected = Math.Max(0, Array.FindIndex(Companion.Distances, d => d.Distance == now)) });
                return;
            }
        }
        host.Refresh();
    }
}
