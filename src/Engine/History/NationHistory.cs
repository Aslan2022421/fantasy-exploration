namespace FantasyExploration.Engine;

// 現在各國的歷史：一國三段（建國、以前的一件大事、最近的麻煩），照 WorldCards 抽到的往回推，由世界種子決定，不用存檔。
// 提到的鄰國、古國、地形都是這個世界真的有的。最近那一段只寫看得到的事，原因要玩家自己查
public sealed partial class NationHistory
{
    // 用自己的亂數
    private const int Salt = 43;

    // 建國在幾年前：古國都在 180 年以前滅亡（RuinHistory），現在的國家接在後面；新來的人開墾的國家晚一點
    private const int Oldest = 170, Youngest = 90, NewOldest = 60, NewYoungest = 35;

    // 照國家的編號，再照先後
    public IReadOnlyList<IReadOnlyList<Fact>> Of { get; }
    public IEnumerable<Fact> Facts => Of.SelectMany(f => f);

    public const int FoundedFact = 0, PastFact = 1, NowFact = 2;

    public NationHistory(ZoneManager zm) =>
        Of = zm.Cards.Nations.Select(c => Write(zm, c, new Random(zm.ZoneSeed(c.Nation.Id, 0, 0, Salt)))).ToList();

    private static IReadOnlyList<Fact> Write(ZoneManager zm, NationCard c, Random rng)
    {
        string Pick(params string[] choices) => choices[rng.Next(choices.Length)];
        var used = new HashSet<string>();
        string Who()
        {
            var name = Names.Pick(Names.People(zm.Nations.RaceAt(c.Nation.Capital.x, c.Nation.Capital.y).Id), used, rng);
            used.Add(name);
            return name;
        }
        var (me, other, founder, hero) = (c.Nation.Name, c.Neighbor?.Name, Who(), Who());
        var land = GameObjectFactory.NameOf(zm.TerrainAt(c.Nation.Capital.x * ZoneManager.ZonesPerCell, c.Nation.Capital.y * ZoneManager.ZonesPerCell));
        var founded = Calendar.FirstYear - (c.Found.Id == "settlers" ? rng.Next(NewYoungest, NewOldest) : rng.Next(Youngest, Oldest));
        var now = Calendar.FirstYear - rng.Next(1, 3);
        var past = rng.Next(founded + 10, now - 10);

        // 離首都最近的遺跡屬於哪個古國
        var old = zm.Ruins.All.OrderBy(r => Math.Max(Math.Abs(r.WX / ZoneManager.ZonesPerCell - c.Nation.Capital.x), Math.Abs(r.WY / ZoneManager.ZonesPerCell - c.Nation.Capital.y))).ThenBy(r => (r.WX, r.WY)).First().Kingdom.Name;
        var start = c.Found.Id switch
        {
            "survivors" => $"{founder}的祖先是{old}滅亡的時候逃出來的人。{founder}把散在各地的後代找回來，建立{me}。",
            "settlers" => $"{founder}帶著幾十戶人家搬到{land}開墾，後來搬來的人越來越多，就有了{me}。",
            "clans" => $"幾個大家族吵了很多年，最後說好由{founder}作主，合成一國，叫{me}。",
            _ => Pick($"{founder}在{land}蓋了第一座議事廳，建立{me}。", $"附近的村子一起推舉{founder}帶頭，建立{me}。", $"{founder}帶人趕走佔著{land}的怪物，在那裡建立{me}。"),
        };
        var middle = c.Found.Id switch
        {
            "merchants" => Pick($"{hero}花了六年修好大路，做買賣的人開始往{me}來。", $"{hero}在首都開了第一個市集。頭一天只來了四個人，過了十年，要天亮以前到才佔得到位子。"),
            "riches" => Pick($"{hero}追一隻走丟的羊，跌進一個坑，發現坑裡有銀礦。消息傳開，附近的人都來挖。",
                $"{hero}的井越挖越深，水沒挖到，挖到了銀礦。那口井到現在還是乾的，{hero}家的房子倒是{me}最大的一間。"),
            "hordes" => Pick($"怪物一個晚上攻進三個村子，{hero}帶著活下來的人逃到首都。那三個村子到現在都沒有人搬回去。",
                $"怪物多到沒有人敢出門種田。{hero}要大家輪流守夜，一個月之後，才有人敢再下田。"),
            "peace" => other == null ? $"{hero}把全國的兵器收起來，打成犁頭分給大家。" : $"{hero}跟{other}談了一整個冬天，把邊界講清楚。從那之後，兩國沒有再打過仗。",
            "liars" => Pick($"有個人自稱是{hero}派來的，到各村收了一年的糧食。等大家發現的時候，那個人早就走了。",
                $"{hero}賣給大家一種據說能趕走怪物的石頭，家家戶戶都買了。後來才知道，那是河邊撿來的。",
                $"{hero}和{Who()}都說首都那塊地是自己的，兩個人都拿得出地契。官司打了八年，最後發現兩張都是假的。"),
            "clans" when other != null => $"{me}和{other}為了邊界上的一塊地打起來，打了兩年。最後兩邊都沒有糧食了，才各自回家，地是誰的還是沒有說清楚。",
            _ when other != null && c.But.Id == "war" => $"{other}的人越過邊界來放羊，{hero}把羊扣了下來。兩國從此就不太來往。",
            _ => Pick($"首都燒了一場大火，{hero}帶著大家重蓋，花了五年。", $"連著三年收成不好，{hero}打開自己家的糧倉，讓大家撐過冬天。", $"{hero}走遍全國，把每個聚落在哪裡都畫下來，{me}才有了第一張地圖。"),
        };
        var latest = c.But.Id switch
        {
            "road" => "入秋以後，走大路的商人開始有人沒有到。",
            "missing" => "有人出門以後沒有回來。大家找了十幾天，什麼也沒找到。過了一個月，又少了一個人。",
            "odd" => "開始有人說，半夜聽到屋子外面有腳步聲。起先大家還笑他，後來聽到的人越來越多。",
            "war" => $"{me}和{other}的人在邊界上吵了起來，差一點動手。之後每個月都要吵上一回。",
            "bold" => $"有人大白天在{(c.Village is { } v ? zm.SpokenKind(v.x, v.y) : ZoneManager.AnyName)}外面看到{GameObjectFactory.NameOf(c.Foe)}，這是以前沒有過的事。",
            "empty" => "秋天才剛收成，冬天還沒過完，糧倉就快空了。",
            "dry" => "夏天還沒到，溪水就只剩下平常的一半。",
            "nodig" => "下坑的人丟下工具跑了出來，之後就沒有人肯再下去。",
            _ => throw new InvalidOperationException($"不認得的麻煩 {c.But.Id}"),
        };
        Fact Make(int i, int year, string text) => new($"n:{c.Nation.Id}:{i}", me, year, $"{year} 年，{text}");
        return new[] { Make(FoundedFact, founded, start), Make(PastFact, past, middle), Make(NowFact, now, latest) };
    }
}
