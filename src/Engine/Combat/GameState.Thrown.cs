namespace FantasyExploration.Engine;

// 冒險者投擲（S9、D6-1，T）：投擲武器格的東西丟向瞄準的格子，一次丟一個、花一個動作。
// 瞄準畫面跟弓共用；丟自己由畫面先問。數字照 ThrowCombat；落點撞到擋路的東西停在前一格；
// 沒壞的掉在停下的那一格可以撿回；裝備格空了自動從背包補同一種；打中誰誰就變目前目標
public sealed partial class GameState
{
    public GameObject? ThrownWeaponObject => Body.In(Body.ThrownSlot);

    // 不能投擲的原因；可以丟就是 null
    public string? CannotThrow()
    {
        if (PlayerDead) return "你倒下了。";
        if (OnWorldMap) return "在世界地圖上不能投擲。";
        if (ThrownWeaponObject is not { } item) return "你沒有投擲武器。";
        return item.IsBusted ? $"{item.BaseName}，不能投擲。" : null;
    }

    // 投擲瞄準 (x, y)：不偏時飛過的格子（到目標或第一個擋住的地方為止），那格看得到的生物，以及丟中它的機率（%）
    public (List<(int x, int y)> Line, GameObject? Target, int Percent) AimThrow(int x, int y)
    {
        var line = new List<(int x, int y)>();
        if ((x, y) == (Player.X, Player.Y)) return (line, null, 0);
        foreach (var c in MissileCombat.Path(Player.X, Player.Y, x, y, 0))
        {
            line.Add(c);
            if (c == (x, y) || MissileCombat.Blocks(Zone, c.x, c.y)) break;
        }
        var target = Visible[x, y] ? Zone.CreatureAt(x, y) : null;
        return (line, target, target == null ? 0 : (int)Math.Round(100 * ThrowChance(target)));
    }

    // 丟中 target 的機率：每一種偏移角度、射程照 Throw 的規則飛一次，中途被擋下、先碰到別的生物都不算，
    // 再乘上丟得準的機率。跟實際丟中的比例一致
    private double ThrowChance(GameObject target)
    {
        var distance = Math.Max(Math.Abs(target.X - Player.X), Math.Abs(target.Y - Player.Y));
        var reached = 0.0;
        for (var raw = -ThrowCombat.AngleSpread; raw <= ThrowCombat.AngleSpread; raw++)
        {
            var path = MissileCombat.Path(Player.X, Player.Y, target.X, target.Y, ThrowCombat.Offset(raw, Player.StatMod(Stats.Agility)));
            // 要飛幾格才碰到 target、一路沒被掩護擋下的機率；碰不到是 0
            var (need, survive) = (0, 1.0);
            var hit = false;
            foreach (var c in path)
            {
                if (MissileCombat.Blocks(Zone, c.x, c.y)) break;
                need++;
                survive *= MissileCombat.CoverSurvive(Zone, c.x, c.y);
                if (Zone.CreatureAt(c.x, c.y) is { } found && found != Player) { hit = found == target; break; }
                if (c == (target.X, target.Y)) break;
            }
            if (!hit) continue;
            for (var roll = 1; roll <= ThrowCombat.RangeRollMax; roll++)
            {
                var range = ThrowCombat.Range(Player.StatMod(Stats.Strength), roll);
                var steps = distance > range ? new[] { range - 1, range, range + 1 } : new[] { range };
                reached += survive * steps.Count(s => Math.Max(1, s) >= need) / steps.Length;
            }
        }
        return reached / ((2 * ThrowCombat.AngleSpread + 1) * ThrowCombat.RangeRollMax) * ThrowCombat.AccurateChance(Player.Stat(Stats.Agility));
    }

    // 朝 (x, y) 丟出投擲武器格的東西。丟自己直接打在自己身上（畫面先問過）
    public void Throw(int x, int y)
    {
        if (CannotThrow() is { } why) { Log.Add(why); return; }
        var item = ThrownWeaponObject!;
        var name = item.FullName;
        var profile = ThrowCombat.Profile(item);
        var tags = new HashSet<string> { DamageTags.Thrown };
        if (profile.IsBlunt) tags.Add(DamageTags.Blunt);
        var aimed = AimThrow(x, y);
        var aimedAt = Zone.CreatureAt(x, y);

        // 從裝備格（或那一疊）拿出一個丟出去
        var thrown = item.Split(1);
        if (thrown == item)
        {
            var key = Body.Equipped.FirstOrDefault(kv => kv.Value == item).Key;
            if (key != null) Body.Equipped.Remove(key);
        }
        thrown.Holder = null;
        var left = true;

        var (lx, ly) = (Player.X, Player.Y);
        if ((x, y) == (Player.X, Player.Y))
        {
            Log.Add($"你把{name}丟向自己。");
            ThrowHits(Player, thrown, profile, tags, name, Player, -1, out left);
        }
        else
        {
            var flight = FlyThrown(Player, x, y);
            (lx, ly) = flight.End;
            var aimNote = aimed.Target != null ? $"[命中率 {aimed.Percent}%]" : "";
            if (flight.Victim is not { } victim)
                Log.Add(flight.Accurate ? $"你丟出{name}，沒有丟中任何東西。{aimNote}" : $"你丟出{name}，沒有丟準。{aimNote}");
            else
            {
                // 打中誰誰就變目前目標（擋下來的東西、看不到的不算）
                if (victim.IsCreature && Visible[victim.X, victim.Y]) Target = victim;
                Alert(victim);
                if (Stray(victim, aimedAt, (x, y)) is { } stray) tags.UnionWith(stray);
                if (ThrowHits(Player, thrown, profile, tags, name, victim, aimed.Target == victim ? aimed.Percent : -1, out left)) HurtFromAfar(victim, Player, aimedAt);
            }
        }
        // 丟出去的火把會點著，掉進水裡的會熄（TorchProperties 的 AfterThrownEvent）
        thrown.GetPart<Torch>()?.Set(Zone.WaterDepth(lx, ly) < LiquidVolume.WadingDepth);
        // 沒壞的、沒用掉的掉在停下的那一格，可以撿回
        if (left) Zone.Drop(thrown, lx, ly);

        // 裝備格空了自動從背包補同一種，不另外花時間
        if (ThrownWeaponObject == null && Bag.Objects.FirstOrDefault(o => o.Blueprint == item.Blueprint && !o.IsBusted) is { } same)
        {
            var one = same.Split(1);
            if (one == same) Bag.Objects.Remove(same);
            one.Holder = Player;
            Body.Equipped[Body.ThrownSlot] = one;
        }
        Spend(ActionManager.ActionCost);
    }

    // 丟出去的東西怎麼飛（冒險者與生物共用）：停在哪一格、打到誰（沒有是 null）、丟得準不準
    private (GameObject? Victim, (int x, int y) End, bool Accurate) FlyThrown(GameObject thrower, int x, int y)
    {
        var zone = thrower.Zone!;
        var (lx, ly) = (thrower.X, thrower.Y);
        var maxRange = ThrowCombat.Range(thrower.StatMod(Stats.Strength), rng.Next(1, ThrowCombat.RangeRollMax + 1));
        var distance = Math.Max(Math.Abs(x - thrower.X), Math.Abs(y - thrower.Y));
        // 瞄準點超出射程時，落點再前後差 −1～+1 格
        var maxSteps = Math.Max(1, maxRange + (distance > maxRange ? rng.Next(-1, 2) : 0));
        var accurate = ThrowCombat.Accurate(rng.Next(1, Math.Max(1, thrower.Stat(Stats.Agility)) + 1));
        var raw = rng.Next(-ThrowCombat.AngleSpread, ThrowCombat.AngleSpread + 1);
        var angle = ThrowCombat.Offset(raw, thrower.StatMod(Stats.Agility));
        var steps = 0;
        foreach (var c in MissileCombat.Path(thrower.X, thrower.Y, x, y, angle))
        {
            // 撞到擋路的東西（牆、樹、關著的門）停在前一格
            if (steps >= maxSteps || MissileCombat.Blocks(zone, c.x, c.y)) break;
            (lx, ly) = c;
            steps++;
            // 掩護（S10）：每進一格對那格每樣有 MissileCover 的東西擲一次，擋到就打在它身上（不管準不準）
            if (MissileCombat.FindCoverHit(zone, c.x, c.y, rng) is { } cover) return (cover, (lx, ly), accurate);
            // 沒丟準的會從所有生物身邊飛過去
            if (accurate && zone.CreatureAt(c.x, c.y) is { } found && found != thrower) return (found, (lx, ly), accurate);
            // 沒偏到別的地方就落在瞄準的格子
            if (c == (x, y)) break;
        }
        return (null, (lx, ly), accurate);
    }

    // 生物丟背包裡的投擲武器（照 Qud 的 Kill.TryThrownWeapon）：距離估起來丟得到、路線上沒有牠不敵對的生物
    // 也沒有擋路的東西才丟，不然回傳 false。丟法、傷害、落地跟冒險者一樣。
    // 智力每 5 點多估一次射程（最多 5 次），取最短的，愈聰明愈不會白丟
    internal bool TryEnemyThrow(GameObject c, GameObject target)
    {
        if (c.GetPart<Inventory>() is not { } bag || bag.Objects.FirstOrDefault(o => o.HasPart<ThrownWeapon>() && !o.IsBusted && o.BlueprintTag("NoAIEquipAsThrownWeapon") == null) is not { } item) return false;
        var guesses = Math.Clamp(c.Stat(Stats.Intelligence) / 5, 1, 5);
        var roll = Enumerable.Range(0, guesses).Min(_ => rng.Next(1, ThrowCombat.RangeRollMax + 1));
        if (Steps(c, target) > ThrowCombat.Range(c.StatMod(Stats.Strength), roll)) return false;
        if (!ClearLine(c, target)) return false;

        var name = item.FullName;
        var profile = ThrowCombat.Profile(item);
        var thrown = item.Split(1);
        if (thrown == item) bag.Objects.Remove(item);
        thrown.Holder = null;
        var left = true;
        // 牠可能被彈回來的傷害弄死、離開地圖，東西照樣掉在這一區
        var zone = c.Zone!;
        var flight = FlyThrown(c, target.X, target.Y);
        if (flight.Victim is not { } victim)
        {
            if (Witnessed(c, target)) Log.Add($"{c.Name}丟出{name}，{(flight.Accurate ? "沒有丟中任何東西" : "沒有丟準")}。");
        }
        else if (ThrowHits(c, thrown, profile, (Stray(victim, target, (target.X, target.Y)) ?? new()).Append(DamageTags.Thrown).ToHashSet(), name, victim, -1, out left)) HurtFromAfar(victim, c, target);
        if (left) zone.Drop(thrown, flight.End.x, flight.End.y);
        return true;
    }

    // 牠到目標的直線上沒有牠不敵對的生物、也沒有牆、樹、關著的門（射箭與投擲共用，Kill.TryMissileWeapon）
    private bool ClearLine(GameObject c, GameObject target)
    {
        var zone = c.Zone!;
        foreach (var (x, y) in MissileCombat.Path(c.X, c.Y, target.X, target.Y, 0))
        {
            if ((x, y) == (target.X, target.Y)) break;
            if (MissileCombat.Blocks(zone, x, y) || (zone.CreatureAt(x, y) is { } between && AttitudeOf(c, between) != Attitude.Hostile)) return false;
        }
        return true;
    }

    // 投擲打中：穿透照近戰同一套（加值＝力量修正至少 1、上限＝投擲物的穿透上限），每穿一次一份傷害。回傳有沒有受傷；
    // left 是丟出去的東西還在不在（藥水生效就用掉了，沒穿透就碎了）
    private bool ThrowHits(GameObject thrower, GameObject thrownObject, ThrowProfile profile, HashSet<string> tags, string name, GameObject victim, int aimPercent, out bool left)
    {
        var bonus = Math.Max(1, thrower.StatMod(Stats.Strength)) + profile.PenetrationBonus + victim.PenetrationTaken;
        var maxBonus = profile.MaxPenetration + victim.PenetrationTaken;
        var armor = victim.ArmorValue;
        var penPercent = MeleeCombat.PenetrationPercent(bonus, maxBonus, armor);
        var penetrations = MeleeCombat.RollPenetrations(bonus, maxBonus, armor, rng);
        var damage = 0;
        for (var i = 0; i < penetrations; i++) damage += rng.Next(profile.MinDamage, profile.MaxDamage + 1);
        var check = aimPercent >= 0 ? $"[命中率 {aimPercent}%，穿透率 {penPercent}%]" : $"[穿透率 {penPercent}%]";
        var blow = victim == thrower ? $"你用{name}砸中自己" : $"{thrower.Name}用{name}丟中{victim.Name}";
        // 冒險者丟的照穿透次數上色，別人丟的看對誰不利（Qud 的 PerformThrow）
        var color = thrower == Player ? LogColor.OfPenetrations(penetrations) : victim == Player ? ColorFor(null, victim) : LogColor.Default;
        void Tell(string line) { if (Witnessed(thrower, victim)) AddLine(line); }
        ReachedTarget(thrower, victim);
        if (victim != thrower)
        {
            if (victim.Zone == Zone) Marks.Add(new HitMark(victim.X, victim.Y, penetrations == 0 ? HitKind.NoPenetration : HitKind.Penetrated, penetrations));
            if (penetrations == 0)
            {
                Tell(LogColor.Mark(color, $"{blow}，沒有穿透護甲。{check}"));
                left = ThrownPotionLeft(thrower, thrownObject, victim, penetrations);
                return false;
            }
        }
        // 太累的會失手：傷害減半，丟的是藥水就當成沒穿透、不起作用
        var fumbled = penetrations > 0 && Fatigue.Fumbles(thrower, rng);
        if (fumbled) (damage, blow) = (Fatigue.Fumbled(damage), blow + "，但是失手了");
        var dealtTotal = Damage.Deal(victim, damage, thrower, tags, thrownObject,
            dealt => Tell(LogColor.Mark(color, $"{blow}，穿透 {penetrations} 次，造成 {dealt} 點傷害。{check}")));
        left = ThrownPotionLeft(thrower, thrownObject, victim, fumbled ? 0 : penetrations);
        return dealtTotal > 0;
    }
}
