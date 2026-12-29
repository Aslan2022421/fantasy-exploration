namespace FantasyExploration.Engine;

// 替遺跡取名、定年份、分給古國，寫出每一段史事。句子是自己寫的；人名取自 Dungeon World（CREDITS.md）。
// 年份的順序：古國建立 → 遺跡建立 → 出名 → 毀滅；首都跟古國同一年建立、同一年滅亡，其他遺跡的毀滅會提到首都
internal sealed class RuinHistory(ZoneManager zm, Random rng)
{
    private static readonly string[] People =
    {
        "鮑德里克", "鄧維克", "威廉", "艾德溫", "弗洛里安", "衛斯理", "布林頓", "克拉克", "皮奧特", "尼爾斯", "赫倫", "霍克", "魯迪格", "葛雷戈", "華頓", "卡斯托",
        "阿賈克斯", "霍布", "哈列克", "布蘭登", "艾默里", "馬洛", "法利", "維圖斯", "尤里", "莉娜", "瑟拉芬", "夏洛特", "卡珊卓", "伊莉絲", "蕾諾兒", "黛莉亞",
        "艾拉娜", "席拉", "西比爾", "布萊安妮", "香娜", "諾拉", "伊索德", "艾達拉",
    };

    private static readonly string[] Realms = { "奧德蘭", "維斯特恩", "卡洛敏", "布雷維亞", "索爾納", "艾斯特里", "哈爾登", "莫瑞恩" };

    // 遺跡名＝地形的字＋種類的字＋種類
    private static string LandWords(string land) => land switch
    {
        "WorldGrassland" or "WorldHills" => "青風牧長",
        "WorldCanyon" or "WorldDesert" or "WorldCraters" => "赤沙焦金",
        "WorldMountains" => "霜岩鐵鷹",
        "WorldMarsh" or "WorldReedMarsh" => "霧蘆黑鷺",
        "WorldJungle" or "WorldDeepJungle" or "WorldBananaGrove" => "藤翠深蔭",
        TerrainFeatures.River or TerrainFeatures.Lake or TerrainFeatures.SmallLake or TerrainFeatures.Reef => "銀潮藍鹽",
        _ => "灰晶月舊",
    };

    private static (string Words, string Suffix) KindWords(RuinKind kind) => kind switch
    {
        RuinKind.Castle => ("門盾崖旗", "堡"),
        RuinKind.Tower => ("星燭鐘窗", "塔"),
        RuinKind.Temple => ("光泉鈴誓", "神殿"),
        RuinKind.Tomb => ("眠碑息暮", "陵"),
        RuinKind.Town => ("橋溪磨市", "鎮"),
        _ => ("脈鎚爐燈", "礦坑"),
    };

    // 住在、守在那裡的人叫什麼
    private static string Folk(RuinKind kind) => kind switch
    {
        RuinKind.Castle => "守軍", RuinKind.Tower => "塔裡的人", RuinKind.Temple => "祭司", RuinKind.Tomb => "守墓的人", RuinKind.Town => "鎮上的人", _ => "礦工",
    };

    // 礦坑挖的是什麼：越後面的階級越值錢
    public static string OreOf(int tier) => tier switch { <= 2 => "CopperOre", 3 => "IronOre", <= 6 => "SilverOre", _ => "FrostCrystal" };

    private readonly Queue<string> people = new(Ruins.Shuffled(People, rng));
    private string Pick(params string[] choices) => choices[rng.Next(choices.Length)];

    public (List<Kingdom> Kingdoms, List<Ruin> Ruins) Write(IReadOnlyList<Ruin> made)
    {
        // 古國的位置：第一個隨機挑一座遺跡，其他挑離前面最遠的；遺跡歸最近的那一國
        var seats = new List<Ruin> { made[rng.Next(made.Count)] };
        var count = rng.Next(2, 4);
        while (seats.Count < count) seats.Add(made.MaxBy(r => seats.Min(s => Away(r, s)))!);
        var realms = Ruins.Shuffled(Realms, rng);
        var kingdoms = Enumerable.Range(0, count).Select(i =>
        {
            var fallen = Calendar.FirstYear - rng.Next(180, 500);
            var peak = fallen - rng.Next(60, 200);
            return new Kingdom(realms[i], peak - rng.Next(80, 250), peak, fallen);
        }).ToList();

        var names = new HashSet<string>();
        var ruins = made.Select(r => r with { Name = NameFor(r, names), Kingdom = kingdoms[seats.IndexOf(seats.MinBy(s => Away(r, s))!)] }).ToList();
        for (var k = 0; k < count; k++)
        {
            // 首都是堡壘或城鎮，而且是毀掉的，不是慢慢荒廢的；有合適的也只有一半會是
            var fit = ruins.Where(r => r.Kingdom == kingdoms[k] && r.Kind is (RuinKind.Castle or RuinKind.Town) && r.Fate != RuinFate.Abandoned).ToList();
            if (fit.Count == 0 || rng.Next(2) == 0) continue;
            var chosen = fit[rng.Next(fit.Count)];
            ruins[ruins.IndexOf(chosen)] = chosen with { Capital = true };
        }
        var ruled = ruins.Where(r => r.Capital).Select(r => r.Kingdom).ToHashSet();
        ruins = ruins.Select(r => Date(r, ruled.Contains(r.Kingdom))).ToList();
        for (var k = 0; k < count; k++)
        {
            var old = kingdoms[k];
            var capital = ruins.Find(r => r.Capital && r.Kingdom == old);
            kingdoms[k] = Tell(old, capital);
            ruins = ruins.Select(r => r.Kingdom == old ? r with { Kingdom = kingdoms[k] } : r).ToList();
        }
        return (kingdoms, ruins.Select(r => r with { Facts = Tell(r, ruins.Find(c => c.Capital && c != r && c.Kingdom == r.Kingdom)) }).ToList());
    }

    // 首都陷落前幾年內，兵都調去那邊
    private const int CapitalYears = 4;

    private static int Away(Ruin a, Ruin b) => Math.Abs(a.WX - b.WX) + 3 * Math.Abs(a.WY - b.WY);

    private string NameFor(Ruin r, HashSet<string> used)
    {
        while (true)
        {
            var ((words, suffix), land) = (KindWords(r.Kind), LandWords(zm.TerrainAt(r.WX, r.WY)));
            var name = $"{land[rng.Next(land.Length)]}{words[rng.Next(words.Length)]}{suffix}";
            if (used.Add(name)) return name;
        }
    }

    // 年份：首都跟著古國；其他的在古國還在的時候建立，毀滅在最強的時候之後，首都陷落那幾年出事的多。荒廢的都在古國滅亡之後
    private Ruin Date(Ruin r, bool hasCapital)
    {
        var k = r.Kingdom;
        var founded = r.Capital ? k.Founded : rng.Next(k.Founded + 5, k.Peak + 1);
        var destroyed = r.Capital ? k.Fallen
            : r.Fate == RuinFate.Abandoned ? k.Fallen + rng.Next(5, 80)
            : hasCapital && rng.Next(5) < 2 ? k.Fallen - rng.Next(CapitalYears)
            : rng.Next(3) == 0 ? k.Fallen + rng.Next(5, 60) : rng.Next(k.Peak + 30, k.Fallen + 1);
        return r with { Founded = founded, Destroyed = destroyed, Famed = rng.Next(founded + 5, destroyed - 9) };
    }

    private Kingdom Tell(Kingdom k, Ruin? capital)
    {
        var (first, great, last) = (people.Dequeue(), people.Dequeue(), people.Dequeue());
        var founded = capital != null ? $"{first}在{capital.Name}稱王，建立{k.Name}。"
            : Pick($"{first}說服七個部落合成一國，取名{k.Name}。", $"{first}帶著逃離戰亂的人住下來，建立{k.Name}。", $"{first}趕走佔著這一帶的盜匪，建立{k.Name}。");
        var peak = Pick($"{great}在位，{k.Name}的路一直修到海邊，商隊走一個月都不會離開國境。", $"{great}在位，{k.Name}打贏三場大仗，鄰近的城都來進貢。",
            $"{great}在位，{k.Name}糧倉全滿，十年沒有收稅。");
        var fallen = capital != null ? $"首都{capital.Name}{FallOf(capital)}，{k.Name}就此滅亡。"
            : Pick($"{last}死後沒有留下繼承人，三家貴族各自稱王，打到最後{k.Name}什麼也沒剩。", $"瘟疫從港口一路傳到王城，{last}也病死了，{k.Name}散成一個一個村子。",
                $"連著六年歉收，{last}壓不住四處的叛亂，{k.Name}就此滅亡。");
        Fact Make(int i, int year, string text) => new($"k:{k.Name}:{i}", k.Name, year, $"{year} 年，{text}");
        return k with { Facts = new[] { Make(0, k.Founded, founded), Make(1, k.Peak, peak), Make(2, k.Fallen, fallen) } };
    }

    private static string FallOf(Ruin r) => r.Fate switch
    {
        RuinFate.Taken => $"讓{r.EnemyName}攻下",
        RuinFate.Beast => $"讓一隻{r.EnemyName}踏平",
        _ => $"到處是爬起來的{r.EnemyName}",
    };

    private List<Fact> Tell(Ruin r, Ruin? capital)
    {
        var (builder, maker) = (people.Dequeue(), people.Dequeue());
        Fact Make(int i, int year, string text) => new($"r:{r.Id}:{i}", r.Name, year, text);
        return new List<Fact>
        {
            Make(Ruin.FoundedFact, r.Founded, $"{r.Founded} 年，{Built(r, builder)}"),
            Make(Ruin.FamedFact, r.Famed, $"{r.Famed} 年，{Famous(r, maker)}"),
            Make(Ruin.DestroyedFact, r.Destroyed, $"{r.Destroyed} 年，{Ended(r, capital)}"),
            Make(Ruin.NowFact, Calendar.FirstYear, Today(r)),
        };
    }

    // ---- 建立 ----

    private string Built(Ruin r, string who)
    {
        var (name, realm, land) = (r.Name, r.Kingdom.Name, GameObjectFactory.NameOf(zm.TerrainAt(r.WX, r.WY)));
        if (r.Capital) return $"{who}替剛建立的{realm}蓋了{name}，定為首都。";
        return r.Kind switch
        {
            RuinKind.Castle => Pick($"{who}替{realm}蓋了{name}，三百名守軍住進裡面，看守{land}的邊界。", $"{land}連年有盜匪，{who}帶人蓋了{name}，商隊才敢再走這條路。"),
            RuinKind.Tower => Pick($"{who}蓋了{name}，塔頂整夜點著火，替走過{land}的人指方向。", $"{who}蓋了{name}，請{realm}各地的學者來抄書、看星象。"),
            RuinKind.Temple => Pick($"{who}蓋了{name}，{realm}的人每年春天來這裡祈求豐收。", $"{who}蓋了{name}，{realm}的人有了爭執，都到這裡起誓。"),
            RuinKind.Tomb => Pick($"{who}蓋了{name}，安葬替{realm}戰死的人。", $"{who}蓋了{name}，把{realm}歷代王族的棺木遷進來。"),
            RuinKind.Town => Pick($"{who}帶著四十戶人家在{land}落腳，取名{name}。", $"{who}在{land}開了市集，留下來的商人越來越多，成了{name}。"),
            _ => Pick($"{who}在{land}找到{GameObjectFactory.NameOf(OreOf(r.Tier))}，開了{name}。", $"{who}開了{name}，挖出來的{GameObjectFactory.NameOf(OreOf(r.Tier))}一車一車運往{realm}各地。"),
        };
    }

    // ---- 出名：做出或收藏了遺物 ----

    private string Famous(Ruin r, string who) => r.Kind switch
    {
        RuinKind.Castle => Pick($"{who}在{r.Name}做出{r.RelicName}，之後由每一任守將接著用。", $"{r.Name}守住一場圍城，{who}得到{r.RelicName}當獎賞，離開時把它留在{r.Name}。"),
        RuinKind.Tower => Pick($"{who}花了九年，在{r.Name}做出{r.RelicName}，遠近的人都來看。", $"{who}帶著{r.RelicName}住進{r.Name}，再也沒有離開。"),
        RuinKind.Temple => Pick($"{who}把{r.RelicName}獻給{r.Name}，來參拜的人一年比一年多。", $"{r.Name}的祭司{who}做出{r.RelicName}，只在每年的慶典拿出來。"),
        RuinKind.Tomb => Pick($"{who}下葬，{r.RelicName}跟著放進{r.Name}。", $"{who}把家傳的{r.RelicName}送進{r.Name}，陪著戰死的兄弟。"),
        RuinKind.Town => Pick($"{r.Name}的工匠{who}做出{r.RelicName}，鎮上的手藝從此有了名氣。", $"{who}在{r.Name}的市集買下{r.RelicName}，擺在議事廳給大家看。"),
        _ => Pick($"{who}用{r.Name}賺來的錢請人做了{r.RelicName}，掛在坑口。", $"礦工{who}在{r.Name}最深的坑道挖出一個舊箱子，裡面放著{r.RelicName}。"),
    };

    // ---- 毀滅 ----

    private string Ended(Ruin r, Ruin? capital)
    {
        var (name, enemy, realm, folk) = (r.Name, r.EnemyName, r.Kingdom.Name, Folk(r.Kind));
        var after = r.Destroyed > r.Kingdom.Fallen;
        var called = capital != null && !after && capital.Destroyed - r.Destroyed < CapitalYears ? $"首都{capital.Name}告急，{realm}把各地的守軍都調過去。" : "";
        switch (r.Fate)
        {
            case RuinFate.Taken:
                var why = called != "" ? called : after ? Pick($"{realm}已經滅亡，沒有人來換防。", $"{realm}滅亡以後，{folk}剩下不到一半。")
                    : Pick("碰上大旱，糧倉見了底。", $"{realm}忙著在別處打仗，抽不出援軍。", "守門的人收了錢，半夜打開側門。");
                return $"{why}{enemy}攻下{name}，{folk}沒有幾個逃出來。";
            case RuinFate.Beast:
                var stir = enemy == GameObjectFactory.NameOf("Hydra") ? Pick("大雨下了兩個月，水淹到牆邊。", "獵人偷走了窩裡的蛋。") : Pick("冬天特別長，山丘上找不到吃的。", "工人往下挖，吵醒了睡在底下的東西。");
                return $"{(called != "" ? called : stir)}一隻{enemy}撞進{name}，一路撞穿到最底層。";
            case RuinFate.Risen:
                var dead = called != "" ? called : after && r.Kind == RuinKind.Tomb ? $"{realm}滅亡以後，沒有人守墓。"
                    : Pick("瘟疫死的人太多，來不及好好安葬。", "有人為了找值錢的東西，撬開舊墓。", $"打仗死的人都草草埋在{name}底下。");
                return $"{dead}入冬以後，{enemy}從地下爬出來，{name}一夜之間沒有了活人。";
            default:
                var left = r.Kind switch
                {
                    RuinKind.Mine => Pick("礦脈挖完了，", "坑道接連淹水，"),
                    RuinKind.Tomb => $"{realm}滅亡以後，沒有人付錢守墓，",
                    RuinKind.Temple => $"{realm}滅亡以後，來參拜的人越來越少，",
                    RuinKind.Castle => $"{realm}已經滅亡，再也領不到軍餉，",
                    _ => Pick("商路改走別處，", "井水一年比一年少，"),
                };
                return $"{left}{folk}陸續離開{name}。";
        }
    }

    // ---- 現在 ----

    private static string Today(Ruin r)
    {
        var years = Calendar.FirstYear - r.Destroyed;
        return r.Fate switch
        {
            RuinFate.Beast => $"{r.Name}荒了 {years} 年。那隻{r.EnemyName}還待在最底層，上面幾層住進了別的怪物。",
            RuinFate.Abandoned => $"{r.Name}荒了 {years} 年，現在成了{r.EnemyName}的窩。",
            _ => $"{r.Name}荒了 {years} 年，佔著那裡的還是{r.EnemyName}。",
        };
    }
}
