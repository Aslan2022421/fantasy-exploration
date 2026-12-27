using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 說話、任務與報酬
internal sealed partial class PlaceMenus
{
    // C 鍵：跟身邊會說話的人說話（用空白鍵也一樣）；只有一個就直接說，好幾個就選
    public void TalkNearby()
    {
        var near = (from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            from o in Game.Zone.ObjectsAt(Game.Player.X + dx, Game.Player.Y + dy)
            where o != Game.Player && Game.Visible[o.X, o.Y] && Game.CanTalk(o)
            select o).ToList();
        if (near.Count == 0)
        {
            Game.Log.Add("身邊沒有可以說話的人。");
            host.Refresh();
        }
        else if (near.Count == 1) Talk(near[0]);
        else host.Open(new WindowSpec("跟誰說話？", near.Select(o => new ListRow(o.GetPart<Render>(), o.Name, Direction(o), () =>
        {
            host.Close();
            Talk(o);
        })).ToList()));
    }

    public void Talk(GameObject who)
    {
        if (!Game.CanTalk(who, out var reason))
        {
            Game.Log.Add(reason);
            host.Refresh();
            return;
        }
        Show(new Conversation(Game, who), who);
    }

    // 說什麼、能問什麼都在引擎的 Conversation；這裡只畫，並接交易、挑報酬與道別
    private void Show(Conversation talk, GameObject who) => host.Open(new WindowSpec(talk.Title,
        talk.Options.Select(o => new ListRow(null, o.Label, "", () => Choose(talk, who, o))).ToList()) { Text = talk.Text });

    private void Choose(Conversation talk, GameObject who, TalkOption option)
    {
        option.Do();
        host.Refresh();
        switch (option.Act)
        {
            case TalkAct.Trade:
                host.Close();
                host.OpenTrade(who);
                break;
            case TalkAct.Reward:
                ChooseReward(talk, who);
                break;
            case TalkAct.Leave:
                Game.Log.Add($"{Person.Of(who).Name}：「{talk.Text}」");
                host.Close();
                host.Refresh();
                break;
            default:
                Show(talk, who);
                break;
        }
    }

    // 三樣報酬挑一樣；按 Esc 先不拿，之後再來還是同樣三樣
    private void ChooseReward(Conversation talk, GameObject who)
    {
        var q = talk.Finishing!;
        host.Open(new WindowSpec(talk.Title, Game.RewardsOf(q).Select((r, i) => new ListRow(r[0].GetPart<Render>(), string.Join("、", r.Select(o => o.Name)), MenuHost.Describe(r[0]), () =>
        {
            Game.TurnInQuest(q, i, talk.Handing);
            talk.Rewarded();
            host.Refresh();
            Show(talk, who);
        })).ToList()) { Text = talk.Text, Back = () => Talk(who) });
    }
}
