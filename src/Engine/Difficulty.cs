namespace FantasyExploration.Engine;

// 難度評估（照 D12-10）：對方等級減自己等級，再照身上的 Role 標籤加減；
// 差 15 以上不可能、10 非常難、5 難、−5 以上普通、−10 以上容易、更低不值一提。
// 查看與目標列以後會用，先給自動動作判斷「忽略弱敵」用
public static class Difficulty
{
    // Role 標籤的加減：雜兵、游擊、首領、召喚者、英雄
    public static int RoleModifier(GameObject o) => o.Tags.GetValueOrDefault("Role") switch
    {
        "Minion" => -5,
        "Skirmisher" => -3,
        "Leader" => 3,
        "Summoner" => 4,
        "Hero" => 5,
        _ => 0,
    };

    // 對方相對於自己的難度數字（越大越難）
    public static int Value(GameObject me, GameObject other) =>
        other.Stat(Stats.Level, 1) - me.Stat(Stats.Level, 1) + RoleModifier(other);

    // 從這個數字起算「難」；村長不託、答應了會擔心你
    public const int Hard = 5;

    // 難度文字
    public static string Text(int value) => value switch
    {
        >= 15 => "不可能",
        >= 10 => "非常難",
        >= Hard => "難",
        >= -5 => "普通",
        >= -10 => "容易",
        _ => "不值一提",
    };

    public static string Of(GameObject me, GameObject other) => Text(Value(me, other));
}
