using FantasyExploration.Engine;
using SadConsole;

namespace FantasyExploration.Game;

// 這一趟要怎麼玩。要看別的東西就改這裡，改完不用提交；現在這一份是基本巡一遍：
// 主選單、開局、跟村民講話、看交易、走到隔壁區、世界地圖
internal static class Scenario
{
    public static IEnumerable<int> Run(Driver d, int seed)
    {
        var title = new TitleScreen(d.App);
        GameHost.Instance.Screen = title;
        yield return 3;
        Driver.Say("主選單：" + string.Join("、", Driver.MenuOf(title)));
        d.Shot("1-title");

        foreach (var w in d.NewGame(seed)) yield return w;
        Driver.Say($"開局在 {d.Where}");
        d.Shot("2-home");

        var home = (x: d.Game.Zone.WX, y: d.Game.Zone.WY);
        var who = d.Game.Zone.Creatures.Where(o => o.HasPart<Talker>()).OrderBy(o => Math.Max(Math.Abs(o.X - d.Game.Player.X), Math.Abs(o.Y - d.Game.Player.Y))).First();
        foreach (var w in d.Talk(who)) yield return w;
        d.Shot("3-talk");
        if (d.ClickRow("你的東西"))
        {
            yield return 4;
            Driver.Say($"交易畫面開了：{d.Trading}");
            d.Shot("4-trade");
        }
        foreach (var w in d.CloseAll()) yield return w;

        foreach (var w in d.CrossTo(home.x, home.y + 1)) yield return w;
        Driver.Say($"走到 {d.Where}");
        yield return 3;
        d.Shot("5-next-zone");

        d.Call("TryGoUp");
        yield return 3;
        if (d.Window != null) { d.ClickRow(d.Rows[0]); yield return 3; }
        Driver.Say($"世界地圖：{d.Game.OnWorldMap}");
        d.Shot("6-world");
        Driver.Say("最後的訊息：" + string.Join(" / ", d.Game.Log.TakeLast(5)));
    }
}
