namespace FantasyExploration.Engine;

public enum BeastSex { Male, Female }

// 野獸的公母與幼崽（G15）：掛在野獸藍圖上。生出來時擲公母；一群裡偶爾有幼崽（ZoneBuilder.AddPack），
// 幼崽名稱前面加「幼」，力量、體質、生命、傷害、護甲都減半左右，屍體較輕，切肉跟成年的一樣一份（R25），沒事跟著成年的同一種走（GameState.FollowYoung）。
// 人、怪物、蟲、不死族不掛。下蛋、擠奶、長大不做
public sealed class BeastLife : Part, IHandle<ObjectCreatedEvent>
{
    public const int YoungPercent = 50;

    public BeastSex Sex { get; set; }
    public bool Young { get; set; }

    public string SexText => Sex == BeastSex.Male ? "公" : "母";
    public string Text => Young ? $"幼崽，{SexText}的。" : $"{SexText}的。";

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        Sex = e.Rng.Next(2) == 0 ? BeastSex.Male : BeastSex.Female;
        ApplyName();
        return true;
    }

    internal void MakeYoung()
    {
        if (Young) return;
        Young = true;
        Parent.GetStat(Stats.Strength)!.BaseValue = Math.Max(1, Parent.Stat(Stats.Strength) * YoungPercent / 100);
        Parent.GetStat(Stats.Constitution)!.BaseValue = Math.Max(1, Parent.Stat(Stats.Constitution) * YoungPercent / 100);
        Parent.GetStat(Stats.Agility)!.BaseValue = Math.Max(1, Parent.Stat(Stats.Agility) * (YoungPercent + 25) / 100);
        Parent.GetStat(Stats.Hitpoints)!.BaseValue = Math.Max(1, Parent.Stat(Stats.Hitpoints) * YoungPercent / 100);
        if (Parent.GetStat(Stats.AV) is { } av) av.BaseValue = Math.Max(0, av.BaseValue - 1);
        if (Parent.GetPart<MeleeWeapon>() is { } weapon)
        {
            weapon.MinDamage = Math.Max(1, weapon.MinDamage * YoungPercent / 100);
            weapon.MaxDamage = Math.Max(weapon.MinDamage, weapon.MaxDamage * YoungPercent / 100);
        }
        if (Parent.GetPart<Corpse>() is { } corpse) corpse.Weight = Math.Max(1, corpse.Weight / 2);
        ApplyName();
    }

    private void ApplyName()
    {
        if (!Young || Parent.GetPart<Render>() is not { } look) return;
        var baseName = GameObjectFactory.NameOf(Parent.Blueprint);
        look.DisplayName = $"幼{baseName}";
    }
}
