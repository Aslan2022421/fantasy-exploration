namespace FantasyExploration.Engine;

// 遺跡以前是什麼：堡壘、高塔、神殿、陵墓、城鎮、礦坑
public enum RuinKind { Castle, Tower, Temple, Tomb, Town, Mine }

// 怎麼毀的：被攻下、怪獸襲擊、死者爬起來、住民離開
public enum RuinFate { Taken, Beast, Risen, Abandoned }

// 史事的一段：Id 記在存檔裡（知道了哪幾段），Group 是日誌裡歸在哪一組（遺跡或古國的名字）
public sealed record Fact(string Id, string Group, int Year, string Text)
{
    // 用嘴巴講的時候不報年份；年份只寫在石碑與日誌上
    public string Told => Text.StartsWith($"{Year} 年，") ? Text[$"{Year} 年，".Length..] : Text;
}

// 一個滅亡了的古國；三段史事是何時建立、最強的時候、怎麼滅亡
public sealed record Kingdom(string Name, int Founded, int Peak, int Fallen)
{
    public IReadOnlyList<Fact> Facts { get; init; } = Array.Empty<Fact>();
}

// 一座遺跡。Enemy 是毀掉它、現在佔著它的那一種（藍圖名）；Relic 是遺物的底是哪一件；
// Below[0] 是地下第 1 層，一個數字是一群幾隻；獨居的怪獸沒有群。四段史事是建立、出名、毀滅、現在
public sealed record Ruin(int WX, int WY, int Tier, RuinKind Kind, RuinFate Fate, string Enemy, string Name, string Relic, bool Solitary,
    IReadOnlyList<IReadOnlyList<int>> Below)
{
    public Kingdom Kingdom { get; init; } = null!;
    public bool Capital { get; init; }
    public int Founded { get; init; }
    public int Famed { get; init; }
    public int Destroyed { get; init; }
    public IReadOnlyList<Fact> Facts { get; init; } = Array.Empty<Fact>();

    public const int FoundedFact = 0, FamedFact = 1, DestroyedFact = 2, NowFact = 3;

    public string Id => $"{WX}.{WY}";
    public int Bottom => Zone.SurfaceZ + Below.Count;
    public string RelicName => $"{Name}之{RelicWord(Relic)}";
    public string EnemyName => GameObjectFactory.NameOf(Enemy);

    // 在這座遺跡裡看得到的全部：自己的四段，加上古國的三段
    public IEnumerable<Fact> AllFacts => Facts.Concat(Kingdom.Facts);

    // 遺物叫什麼：照那一件是哪一類
    public static string RelicWord(string blueprint)
    {
        var o = GameObjectFactory.Template(blueprint)!;
        if (o.HasPart<MissileWeapon>()) return "弓";
        if (o.HasPart<Shield>()) return "盾";
        if (o.GetPart<Armor>() is { } armor)
            return armor.WornOn switch { "Head" => "盔", "Hands" => "手套", "Feet" => "靴", "Back" => "斗篷", _ => "甲" };
        var kinds = new[] { ("Dagger", "匕首"), ("Sword", "劍"), ("Axe", "斧"), ("Hammer", "鎚"), ("Spear", "矛"), ("Club", "棍") };
        return kinds.First(k => blueprint.Contains(k.Item1)).Item2;
    }
}
