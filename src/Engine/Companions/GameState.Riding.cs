namespace FantasyExploration.Engine;

// 騎馬（G14）：騎上、下來、速度和位置跟著走、跨區時馬一起過來、馬死掉摔下來
public sealed partial class GameState
{
    public GameObject? MountedHorse => World.Zones.Values.SelectMany(z => z.Creatures)
        .FirstOrDefault(c => c.GetPart<Steed>() is { Mounted: true } && !c.IsDead);

    // 騎上去：要在旁邊、同一區，不能在世界地圖上，也不能已經在騎
    public bool Mount(GameObject horse)
    {
        if (PlayerDead || OnWorldMap || Player.HasEffect<RidingEffect>() || horse.IsDead || horse.Zone != Zone
            || horse.GetPart<Steed>() is not { Mounted: false } steed
            || Math.Max(Math.Abs(horse.X - Player.X), Math.Abs(horse.Y - Player.Y)) > 1) return false;
        steed.Mounted = true;
        // 騎走馬廄裡的算偷，看到的人記一筆；騎過就不再算
        if (horse.Owner.Length > 0)
        {
            CallForHelp(horse, Player, HelpCause.Theft, null);
            horse.GetPart<Physics>()!.Owner = "";
        }
        Player.ApplyEffect(new RidingEffect { Duration = Effect.Indefinite });
        Log.Add($"你騎上了{horse.Name}。");
        return true;
    }

    // 下來：馬不在當前區就先帶到旁邊。世界地圖上不能下來，馬不在那裡
    public bool Dismount(GameObject? horse = null)
    {
        if (PlayerDead || OnWorldMap || Player.GetEffect<RidingEffect>() is not { } ride) return false;
        var mount = horse?.GetPart<Steed>() is { Mounted: true } ? horse : MountedHorse;
        if (mount == null) return false;
        mount.GetPart<Steed>()!.Mounted = false;
        Player.RemoveEffect(ride);
        if (mount.Zone != Zone) BringMountTo(Zone, mount);
        Log.Add($"你從{mount.Name}上下來了。");
        return true;
    }

    // 冒險者走了一步：馬移到冒險者剛才那一格
    internal void CarryMount(int oldX, int oldY)
    {
        if (Player.GetEffect<RidingEffect>() is null) return;
        var horse = MountedHorse;
        if (horse == null || horse.Zone != Zone || (horse.X, horse.Y) == (oldX, oldY)) return;
        if (Zone.Inside(oldX, oldY) && Zone.CanEnter(horse, oldX, oldY)) Zone.TryMove(horse, oldX, oldY);
    }

    // 跨區：馬也一起帶到新的一區，放在冒險者旁邊。上世界地圖時馬留在原來那一區（還算騎著），下來時再帶過來；
    // 回到原來那一區時，馬要是離開了旁邊也帶回來
    internal void BringMount(Zone next)
    {
        if (next.IsWorldMap || Player.GetEffect<RidingEffect>() is null || MountedHorse is not { } horse) return;
        if (horse.Zone == next && Math.Max(Math.Abs(horse.X - Player.X), Math.Abs(horse.Y - Player.Y)) <= 1) return;
        BringMountTo(next, horse);
    }

    private void BringMountTo(Zone next, GameObject horse)
    {
        var spots = Around(Player.X, Player.Y).Where(p => next.CanEnter(horse, p.x, p.y)).ToList();
        if (spots.Count == 0) return;
        horse.Zone?.Remove(horse);
        next.Add(horse, spots[0].x, spots[0].y);
    }

    // 馬死了：冒險者摔下來
    internal void MountDied(GameObject horse)
    {
        if (horse.GetPart<Steed>() is not { Mounted: true } steed) return;
        steed.Mounted = false;
        if (Player.GetEffect<RidingEffect>() is { } ride) Player.RemoveEffect(ride);
        Log.Add($"{horse.Name}倒下了，你摔了下來！");
    }
}
