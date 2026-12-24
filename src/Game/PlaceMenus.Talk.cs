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
        Talk(who, who.GetPart<Talker>()!.NextLine() + Game.LairGossip());
    }

    private void Talk(GameObject who, string says)
    {
        var rows = new List<ListRow>();
        void Say(string line, Action then) => rows.Add(new ListRow(null, line, "", then));
        if (who.GetPart<Talker>()!.QuestGiver)
        {
            if (Game.CurrentQuest is not { } q)
            {
                var offer = Game.OfferQuest();
                Say("有什麼要幫忙的嗎？", () => Offer(who, offer));
            }
            else if (q.Ready) Say($"「{q.Title}」辦好了。", () => ChooseReward(who, q));
            else Say($"「{q.Title}」是怎麼回事？", () => Talk(who, q.Text));
        }
        if (Game.IsLost) Say("我迷路了，這裡是哪裡？", () =>
        {
            var answer = Game.AskWhereIAm();
            host.Refresh();
            Talk(who, answer);
        });
        // 交易（V4）：對方不能交易就不列（CanTrade 看說話、在旁邊、有 Inventory、NoTrade 與打鬥）
        if (Game.CanTrade(who, out _)) Say("交易。", () => { host.Close(); host.OpenTrade(who); });
        Say("這附近還有別的村子嗎？", () => Talk(who, Game.AskAround()));
        Say("這附近有什麼古老的地方嗎？", () =>
        {
            var answer = Game.RuinGossip();
            host.Refresh();
            Talk(who, answer);
        });
        Say("最近怎麼樣？", () => Talk(who));
        Say("再見。", host.Close);
        host.Open(new WindowSpec(who.Name, rows) { Text = says });
    }

    // 三樣報酬挑一樣；按 Esc 先不拿，之後再來還是同樣三樣
    private void ChooseReward(GameObject who, Quest q) => host.Open(new WindowSpec(who.Name,
        Game.RewardsOf(q).Select((r, i) => new ListRow(r[0].GetPart<Render>(), string.Join("、", r.Select(o => o.Name)), MenuHost.Describe(r[0]), () =>
        {
            var reward = Game.TurnInQuest(q, i);
            host.Refresh();
            Talk(who, $"{reward}，拿好。");
        })).ToList()) { Text = "太好了。這幾樣你挑一樣帶走。", Back = () => Talk(who) });

    private void Offer(GameObject who, Quest q) => host.Open(new WindowSpec(who.Name, new List<ListRow>
    {
        new(null, "我去。", "", () => { Game.AcceptQuest(q); host.Refresh(); Talk(who, "麻煩你了，小心一點。"); }),
        new(null, "現在不行。", "", () => Talk(who, "沒關係，想到再來找我。")),
    }) { Text = q.Text, Back = () => Talk(who) });
}
