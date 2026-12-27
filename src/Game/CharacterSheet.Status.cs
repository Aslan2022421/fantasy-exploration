using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 角色頁（照 Qud 的 CharacterStatusScreen）：屬性、數值、抗性、生效中的效果；亮著哪一項，右邊就寫它影響什麼與現在的基本值。
// 說明照我們自己的規則寫，沒有做的用途不寫
internal sealed partial class CharacterSheet
{
    private const int StatusCols = 62;

    private static readonly Dictionary<string, string> AttributeHelp = new()
    {
        [Stats.Strength] = "力量決定近戰穿透護甲的能力、負重上限，還有東西丟得多遠、丟中了穿不穿得透。也用來掙脫纏住你的東西。",
        [Stats.Agility] = "敏捷決定近戰、射擊與投擲準不準，還有你的閃避值。也用來掙脫定住你的攻擊。",
        [Stats.Constitution] = "體質決定生命上限、每次升級多幾點生命、生命回復多快。也用來抵抗中毒、流血與昏迷。",
        [Stats.Intelligence] = "智力決定檢查不認得的東西時，看不看得懂、會不會弄壞。",
        [Stats.Perception] = "感知決定生命回復多快。",
        [Stats.Charisma] = "魅力決定交易的價格，越高買得越便宜、賣得越貴。",
    };

    private static readonly Dictionary<string, string> ResistanceHelp = new()
    {
        [Stats.HeatResistance] = "火與高溫的傷害", [Stats.ColdResistance] = "寒冷的傷害", [Stats.AcidResistance] = "酸的傷害", [Stats.ElectricResistance] = "電的傷害",
    };

    private List<ListRow> StatusRows()
    {
        var game = host.Game;
        var me = game.Player;
        var (hp, max) = Cp437.Hp(me);
        var rows = new List<ListRow>
        {
            Value("等級", game.Level.ToString(), $"打倒敵人、完成任務得到經驗。再 {GameState.XpForLevel(game.Level + 1) - game.Xp} 點升到 {game.Level + 1} 級。", $"經驗 {game.Xp} / {GameState.XpForLevel(game.Level + 1)}"),
            Value("屬性點", game.AttributePoints.ToString(), "第 3 級拿到第一點，之後每 6 級一點。選一項屬性就花在它上面。", game.AttributePoints > 0 ? "選一項屬性來加" : ""),
        };
        foreach (var (stat, name) in GameState.Attributes)
            rows.Add(new ListRow(null, $"{name}　{me.Stat(stat)}（{me.StatMod(stat):+0;-0;0}）", "", game.CanRaise(stat) ? () => AskRaise(name, stat) : null) { Help = AttributeHelp[stat] + BaseText(name, stat) });
        rows.Add(Blank);
        rows.Add(Value("生命", $"{hp} / {max}", "降到 0 就會死。" + (me.GetStat(Stats.Hitpoints) is { } s ? $"\n\n你的基本生命是 {s.BaseValue}。" : "")));
        rows.Add(Value("護甲值", me.ArmorValue.ToString(), "擋住打中你的攻擊：越高越不容易被穿透，被穿透的次數也越少。" + BaseText("護甲值", Stats.AV)));
        rows.Add(Value("閃避值", me.DodgeValue.ToString(), "越高越不容易被打中。6 加上敏捷修正，再加裝備與效果。" + BaseText("閃避值", Stats.DV)));
        rows.Add(Value("迅捷", me.Stat(Stats.Speed, 100).ToString(), "做每件事有多快，100 是一般人。" + BaseText("迅捷", Stats.Speed)));
        rows.Add(Value("移動速度", game.PlayerMoveSpeed.ToString(), $"走一格有多快，100 是一般人。現在的步態是{game.Gait.Name}。" + BaseText("移動速度", Stats.MoveSpeed)));
        rows.Add(Value("負重", $"{me.CarriedWeight} / {me.MaxCarriedWeight}", "身上東西的重量。上限是力量的 15 倍，超過就走不動。"));
        rows.Add(Blank);
        foreach (var (stat, name, _) in Damage.Resistances)
            rows.Add(Value(name, me.Stat(stat).ToString(), $"少受百分之幾{ResistanceHelp[stat]}；100 完全不受傷，負的會傷得更重。" + BaseText(name, stat)));
        rows.Add(Blank);
        rows.Add(Value("時間", $"{game.Now.Year} 年 {game.Now.DateText} {game.Now.TimeText}", $"從開局到現在經過 {game.TurnsSurvived} 回合。"));
        var effects = me.Effects.Where(e => e.Name != "").ToList();
        rows.Add(new ListRow(null, "生效中的效果", effects.Count == 0 ? "無" : "", null, Tint: Palette.Of(DfColor.Yellow)));
        rows.AddRange(effects.Select(e => new ListRow(null, "  " + e.Name, e.Duration == Effect.Indefinite ? "" : $"剩 {e.Duration} 回合", null) { Help = e.Details != "" ? e.Details : e.Name }));
        return rows;

        static ListRow Value(string name, string value, string help, string note = "") => new(null, $"{name}　{value}", note, null) { Help = help };

        // 基本值，以及裝備、效果各加減多少（沒有加減就不寫）
        string BaseText(string name, string stat)
        {
            if (me.GetStat(stat) is not { } s) return "";
            var text = $"\n\n你的基本{name}是 {s.BaseValue}。";
            if (s.Gear != 0) text += $"\n裝備 {s.Gear:+0;-0}";
            if (s.Bonus != s.Penalty) text += $"\n效果 {s.Bonus - s.Penalty:+0;-0}";
            return text;
        }
    }

    private static ListRow Blank => new(null, "", "", null);

    private void AskRaise(string name, string stat) => host.Open(WindowSpec.YesNo("屬性點",
        $"要花 1 點屬性點，把{name}從 {host.Game.Player.Stat(stat)} 提高到 {host.Game.Player.Stat(stat) + 1} 嗎？",
        () => { host.Game.RaiseAttribute(stat); host.Refresh(); Open(StatusPage); }, () => Open(StatusPage)));
}
