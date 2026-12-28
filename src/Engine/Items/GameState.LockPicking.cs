namespace FantasyExploration.Engine;

// 撬鎖（使用者定，Qud 沒有）：成功率與機關照舊版 v0.1.7 的 src/world/doors.js 與 rules.js 的 checkChance
public sealed partial class GameState
{
    // checkChance(50, 3, 技能 0, 修正, 難度 16)＝50＋3×修正−5×(16−12)，夾在 5～95。技能還沒有，之後加在這裡
    private const int PickBase = 30, PickPerModifier = 3, PickLeast = 5, PickMost = 95;

    // 門上的機關射出的箭（DOOR.trapDice、trapBonus）
    private const string LockTrap = "1d6+2";

    // 撬開一扇門的機會（%）：敏捷與智力的修正取高的
    public int PickChance => PickChanceAt(Math.Max(Player.StatMod(Stats.Agility), Player.StatMod(Stats.Intelligence)));

    public static int PickChanceAt(int modifier) => Math.Clamp(PickBase + PickPerModifier * modifier, PickLeast, PickMost);

    // 撬一次花一個動作：舊版是一分鐘，這裡一回合是 1.2 分鐘（Calendar 一小時 50 回合）。
    // 撬開門就跟著開；一扇門第一次失敗時射一支箭，生命至少剩 1，之後不再射，可以一直重試
    public void PickLock(GameObject doorObject)
    {
        if (PlayerDead || !Beside(doorObject) || doorObject.GetPart<Door>() is not { Locked: true } door) return;
        if (rng.Next(100) < PickChance)
        {
            door.Locked = false;
            door.Set(true);
            Log.Add($"你撬開了{doorObject.Name}的鎖，把門打開。");
        }
        else
        {
            Log.Add($"你沒撬開{doorObject.Name}的鎖。");
            if (!door.Sprung) SpringLock(door);
        }
        Spend(ActionManager.ActionCost);
    }

    private void SpringLock(Door door)
    {
        door.Sprung = true;
        var damage = Math.Min(Dice.Roll(LockTrap, rng), Player.Stat(Stats.Hitpoints) - 1);
        Damage.Deal(Player, damage, report: dealt => Player.Say(dealt > 0
            ? $"門上的機關射出一支箭，你受到 {dealt} 點傷害。" : "門上的機關射出一支箭，從你身邊擦過去。", badFor: true));
    }
}
