using System.Globalization;
using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 一種液體的性質（照 Qud 的 Liquids.xml 與 LiquidBlueprint），放在 data/liquids/*.xml，屬性名稱就是下面的名字，沒寫的用預設值：
//   <liquid Name="Water" DisplayName="水" Adjective="摻水" Color="Blue" Weight="0.25" Evaporativity="2" Value="1" />
public sealed record Liquid
{
    public string Name { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string Adjective { get; init; } = "";
    // 沾在身上時怎麼說（「溼了」）；空的就寫「沾著」加名字
    public string Smeared { get; init; } = "";
    public DfColor Color { get; init; } = DfColor.Blue;

    // 一份多重、值多少；地上每一份每回合有百分之幾會乾掉
    public double Weight { get; init; } = 0.25;
    public double Value { get; init; }
    public int Evaporativity { get; init; }

    // 沾在身上的每一份：Fluidity% 滴到地上，Staining% 染在物品上，Cleansing% 洗掉一份染上的；Adsorbence 是沾得住的量（%）
    public int Fluidity { get; init; } = 50;
    public int Staining { get; init; }
    public int Cleansing { get; init; }
    public int Adsorbence { get; init; } = 100;
    // 可以拿來清潔
    public bool Cleans { get; init; }

    // 淋在著火的人身上：易燃 50 以上會燒得更旺，負的特別能滅火；導熱決定降溫多快
    public int Combustibility { get; init; }
    public int ThermalConductivity { get; init; } = 50;

    // 會滑：難度 SlipBase＋DiminishingReturns(份數, SlipScale)；會黏同樣算，卡住 StickTurns 回合
    public bool Slippery { get; init; }
    public int SlipBase { get; init; } = 5;
    public double SlipScale { get; init; } = 0.3;
    public bool Sticky { get; init; }
    public int StickBase { get; init; } = 1;
    public double StickScale { get; init; } = 0.1;
    public int StickTurns { get; init; } = 12;

    // 自動走路不走進去（InterruptAutowalk）；髒，尋路時繞開（FilthNavigation）
    public bool StopsAutoWalk { get; init; }
    public bool Filthy { get; init; }

    // 喝之前、走進去之前要先問
    public bool Dangerous { get; init; }
    public bool DangerousToTouch { get; init; }

    // 喝下去寫的一句，與發生什麼（GameState.DrankEffect）；倒在夠深的一灘裡會發生什麼（GameState.FellInLiquid）
    public string DrinkText { get; init; } = "";
    public string Drink { get; init; } = "";
    public string FallText { get; init; } = "";
    public string Fall { get; init; } = "";

    private static readonly Dictionary<string, Liquid> All = new();

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order()) LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (All)
            foreach (var e in XDocument.Parse(xml).Root!.Elements("liquid"))
            {
                var made = new Liquid();
                foreach (var a in e.Attributes())
                {
                    var p = typeof(Liquid).GetProperty(a.Name.LocalName) ?? throw new KeyNotFoundException($"液體沒有屬性 {a.Name}");
                    p.SetValue(made, p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, a.Value) : Convert.ChangeType(a.Value, p.PropertyType, CultureInfo.InvariantCulture));
                }
                if (made.DisplayName == "") made = made with { DisplayName = made.Name };
                All[made.Name] = made;
            }
    }

    public static Liquid Get(string name)
    {
        lock (All) return All.GetValueOrDefault(name) ?? throw new KeyNotFoundException($"沒有液體 {name}");
    }

    // 越多越不划算（Qud 的 Extensions.DiminishingReturns）
    public static double DiminishingReturns(double value, double scale) =>
        value < 0 ? -DiminishingReturns(-value, scale) : (Math.Sqrt(8 * value / scale + 1) - 1) / 2 * scale;
}

// 喝了一份液體：每種成分各送一次給喝的人；Permille 是這種成分佔千分之幾
public sealed class DrankLiquidEvent : MinEvent<DrankLiquidEvent>
{
    public string Liquid { get; set; } = "";
    public int Permille { get; set; }

    public override void Reset()
    {
        Liquid = "";
        Permille = 0;
    }
}
