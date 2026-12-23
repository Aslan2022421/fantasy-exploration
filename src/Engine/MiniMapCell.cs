namespace FantasyExploration.Engine;

// 小地圖上一格是什麼（V11）。沒看過的是 Unseen；現在看不到的格子只算記得的地形與東西，不算生物
public enum MiniMapKind { Unseen, Ground, Liquid, Wall, Door, Chest, Creature, Stairs, Foe, Self }

public static class MiniMapCell
{
    // 一格有好幾樣時取後面的（MiniMapKind 的順序）
    public static MiniMapKind Of(GameState game, int x, int y)
    {
        if ((x, y) == (game.Player.X, game.Player.Y)) return MiniMapKind.Self;
        if (!game.Seen[x, y]) return MiniMapKind.Unseen;
        var best = MiniMapKind.Ground;
        foreach (var o in game.Zone.ObjectsAt(x, y))
        {
            var kind = Kind(game, o, game.Visible[x, y]);
            if (kind > best) best = kind;
        }
        return best;
    }

    private static MiniMapKind Kind(GameState game, GameObject o, bool visible)
    {
        if (o.IsCreature)
            return !visible || o.IsDead ? MiniMapKind.Ground : game.IsHostile(o) ? MiniMapKind.Foe : MiniMapKind.Creature;
        if (o.HasTag("Stairs")) return MiniMapKind.Stairs;
        if (o.BlueprintTag("Chest") != null) return MiniMapKind.Chest;
        if (o.HasPart<Door>()) return MiniMapKind.Door;
        if (o.HasTag("Wall")) return MiniMapKind.Wall;
        return o.GetPart<LiquidVolume>() is { IsPool: true } ? MiniMapKind.Liquid : MiniMapKind.Ground;
    }
}
