namespace FantasyExploration.Engine;

// 東西生鏽（D7-4，照 Qud 的 Rusted.Apply）
public sealed partial class GameState
{
    // 讓一樣東西生鏽，回傳有沒有起作用。一疊的只鏽一個；穿在身上的自動卸下放回背包；已經生鏽的變成灰，不見了
    public bool Rust(GameObject item)
    {
        if (!RustedEffect.CanRust(item)) return false;
        var name = item.FullName;
        var (holder, zone) = (item.Holder, item.Zone);
        if (item.IsRusted)
        {
            Tell("鏽成了灰！");
            RemoveOne(item);
            return true;
        }
        var one = item.Split(1);
        if (!one.ApplyEffect(new RustedEffect { Duration = Effect.Indefinite }))
        {
            if (one != item) item.GetPart<Stacker>()!.Count++;
            return false;
        }
        if (one != item)
        {
            if (holder?.GetPart<Inventory>() is { } bag) bag.Add(one);
            else if (zone != null) zone.Drop(one, item.X, item.Y);
            else holder?.Zone?.Drop(one, holder.X, holder.Y);
            Tell("生鏽了。");
        }
        else if (!TakeOffBusted(item, "生鏽了")) Tell("生鏽了。");
        return true;

        void Tell(string what)
        {
            if (holder == Player) AddLine(LogColor.Mark('r', $"你的{name}{what}"));
            else if (item.GroundSpot() is { } at && at.zone == Zone && Visible[at.x, at.y]) Log.Add($"{(holder == null ? "" : $"{holder.Name}的")}{name}{what}");
        }
    }
}
