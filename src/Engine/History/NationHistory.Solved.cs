namespace FantasyExploration.Engine;

// 冒險者解決了一國眼前的麻煩之後，那一國的歷史多一段：這時候才寫出原因（Card.xml 的 cause），再寫麻煩怎麼樣了（but）。
// 只寫清掉怪物與大家後來才知道的事；洞裡真的沒有的東西（信、糧袋、名單）不寫成冒險者找到的
public sealed partial class NationHistory
{
    public static string SolvedId(NationCard c) => $"n:{c.Nation.Id}:solved";

    // town 是落在哪一種聚落，說話時的叫法
    public static Fact Solved(NationCard c, int year, string town)
    {
        var (foe, me, other) = (GameObjectFactory.NameOf(c.Foe), c.Nation.Name, c.Neighbor?.Name);
        var why = c.Cause.Id switch
        {
            "fort" => $"清掉了佔住大路的{foe}。",
            "tomb" => $"清掉了從古墓裡爬起來的{foe}。大家這才知道，那座墓讓人撬開過。",
            "spring" => $"清掉了上游山洞裡的{foe}。大家過去一看，牠們挖出來的土石把水堵住了。",
            "framed" => $"清掉了{foe}。從那天起，{me}和{other}都沒有再掉東西，大家才知道兩邊都怪錯了人。",
            "deep" => $"清掉了從礦坑底下爬上來的{foe}。原來坑挖得太深，挖穿了牠們的窩。",
            "keepsake" => $"清掉了一路找過來的{foe}。{town}裡有個人這才承認，自己從遺跡帶了一件東西回來。",
            "granary" => $"清掉了{foe}，糧倉從此沒有再少過。原來牠們每天半夜都溜進來偷一點。",
            "guide" => $"清掉了{foe}。有個帶路的人當天就不見了，大家才想到，出事的客人都是那個人帶的路。",
            "driven" => $"清掉了{town}附近的{foe}。後來才聽說，牠們是讓一隻更大的傢伙從遠處趕過來的。",
            "fed" => $"清掉了{town}附近的{foe}。{town}裡有個人這才承認，自己一直偷偷拿東西餵牠們。",
            "chief" => $"清掉了{town}附近的{foe}，連牠們的頭目也沒有逃掉。原來牠們敢大白天出來，都是頭目逼的。",
            "crypt" => $"清掉了沿著坑道走出來的{foe}。下坑的人回去一看，坑道挖穿了一座古墓的牆。",
            "letter" => $"清掉了路上的{foe}。{other}派來的人這次總算走到了，大家才知道，上一封信在半路就沒了。",
            _ => $"清掉了{foe}。",
        };
        var now = c.But.Id switch
        {
            "road" => "大路又走得通了。",
            "missing" => "出門的人，又都回得了家。",
            "odd" => "夜裡安靜了下來。",
            "war" => "兩國的人坐下來，把話講開了。",
            "bold" => "牠們沒有再來過。",
            "empty" => "大家又吃得飽了。",
            "dry" => "土石搬開之後，溪水又流了回來。",
            "nodig" => "又有人肯下坑了。",
            _ => "",
        };
        return new Fact(SolvedId(c), me, year, $"{year} 年，有個冒險者{why}{now}");
    }
}
