namespace FantasyExploration.Engine;

// 攻擊（照 Qud 的 GetMeleeAttackChanceEvent、BodyPart.GetFirstValidWeapon）：主手（Body.MainSlot，沒選過是右手，那隻手空著就是另一隻）
// 每次都打；其他每隻手各有 15% 打一次，那隻手有武器用武器，空手就用天生武器。沒有 Body 的生物（狼這類）只打一次
public sealed partial class GameState
{
    private static readonly (string Slot, string Label)[] Hands = { ("RightHand", "右手的"), ("LeftHand", "左手的") };

    internal void Attack(GameObject attacker, GameObject target)
    {
        // 目前的目標只看跟冒險者有關的：他打誰、誰打他。看不到對方就不設（照 Qud 的 Combat）
        if ((attacker == Player ? target : target == Player ? attacker : null) is { } other && other.Zone == Zone && Visible[other.X, other.Y]) Target = other;
        if (attacker == Player && target.Zone is { } there) KeepRunning(there);
        Swing(attacker, target);
        // 有尾針的再螫一下
        if (attacker.GetPart<Stinger>() is { } tail && !attacker.IsDead && !target.IsDead && rng.Next(100) < tail.Chance) Strike(attacker, target, tail.WeaponObject, "");
        // 不管打沒打中都是被攻擊了（Combat.PerformMeleeAttack）
        Attacked(target, attacker);
    }

    private void Swing(GameObject attacker, GameObject target)
    {
        // 打牆時挖掘工具拿在哪隻手都算主手（自訂）
        if (attacker == Player && IsDiggable(target) && DigTool is { } tool)
        {
            Strike(attacker, target, tool, "");
            return;
        }
        if (attacker.GetPart<Body>() is not { } body)
        {
            Strike(attacker, target, attacker, "");
            return;
        }
        var mainSlot = body.MainSlot;
        Strike(attacker, target, body.In(mainSlot) ?? attacker, "");
        foreach (var (slot, label) in Hands)
        {
            // 兩隻手拿同一件（長矛）只打一次
            if (slot == mainSlot || target.IsDead || attacker.IsDead || (body.In(slot) is { } same && same == body.In(mainSlot))) continue;
            if (rng.Next(100) < MeleeCombat.OffhandPercent)
                Strike(attacker, target, body.In(slot) ?? attacker, label);
        }
    }

    // 打一下；訊息寫出武器、格擋、穿透次數、傷害，以及命中率與穿透率。顏色照 Qud 的 Combat：
    // 冒險者打中暗綠、沒打中或沒造成傷害暗紅；敵人打中他紅、沒打中是灰；穿透次數另外照次數上色
    private void Strike(GameObject attacker, GameObject target, GameObject weaponObject, string hand)
    {
        // 手上拿的不是武器：照樣敲
        if ((weaponObject.GetPart<MeleeWeapon>() ?? (weaponObject == attacker ? null : MeleeWeapon.Improvised)) is not { } weapon) return;
        if (weaponObject.IsBusted) return;
        var who = weaponObject == attacker ? attacker.Name : $"{attacker.Name}用{hand}{weaponObject.Name}";
        // 跟冒險者無關的打鬥，看得到才寫，整行灰的
        void Tell(string line)
        {
            if (attacker == Player || target == Player) AddLine(line);
            else if (Witnessed(target)) Log.Add(LogColor.Parse(line).Text);
        }
        var hit = MeleeCombat.Resolve(attacker, target, weapon, rng);
        // 跨區攻擊（C23）的目標在隔壁區，座標跟本區的格子對不上，不畫命中圖示
        if (target.Zone == Zone) Marks.Add(HitMark.FromMelee(target.X, target.Y, hit));
        if (!hit.Hit)
        {
            Tell(LogColor.Mark(attacker == Player ? 'r' : LogColor.Default, $"{who}沒{weapon.Verb}中{target.Name}。") + $"[命中率 {hit.HitPercent}%]");
            return;
        }
        ReachedTarget(attacker, target);
        if (hit.Blocked > 0)
        {
            Tell(LogColor.Mark(target == Player ? 'g' : LogColor.Default, $"{target.Name}用盾擋了一下，護甲值 +{hit.Blocked}。"));
            FloatAt(target, "格擋", BlockFloat);
        }
        if (hit.Critical) FloatCritical(target);
        var check = $"[命中率 {hit.HitPercent}%，穿透率 {hit.PenetrationPercent}%]";
        // 太累的會失手：傷害減半，不附帶其他效果
        var fumbled = hit.Penetrations > 0 && Fatigue.Fumbles(attacker, rng);
        var blow = $"{who}{weapon.Verb}中{target.Name}{(hit.Critical ? "要害" : "")}{(fumbled ? "，但是失手了" : "")}";
        if (hit.Penetrations == 0)
        {
            Tell(LogColor.Mark(attacker == Player ? 'r' : LogColor.Default, $"{blow}，沒有穿透護甲。") + check);
            SendHit(attacker, target, weaponObject, 0);
            return;
        }
        if (hit.Critical) Splatter(target);
        var (before, where) = (target.Stat(Stats.Hitpoints), target.Zone);
        Damage.Deal(target, fumbled ? Fatigue.Fumbled(hit.Damage) : hit.Damage, attacker, null, weaponObject,
            dealt => Tell(LogColor.Mark(attacker == Player ? dealt > 0 ? 'g' : 'r' : target == Player && dealt > 0 ? 'R' : LogColor.Default,
                $"{blow}，{LogColor.Mark(LogColor.OfPenetrations(hit.Penetrations), $"穿透 {hit.Penetrations} 次")}，造成 {dealt} 點傷害。{check}")));
        LoosenOre(attacker, target, weaponObject, before, where);
        if (fumbled) { Attacked(target, attacker); return; }
        if (hit.Critical && !target.IsDead) WeaponKinds.CriticalHit(attacker, target, weaponObject, rng);
        // 拿藥水打：穿透護甲就讓對方中這瓶藥，沒穿透的留著（前面就回去了）
        if (target.IsCreature) UsePotion(weaponObject, attacker, target);
        Attacked(target, attacker);
        SendHit(attacker, target, weaponObject, hit.Penetrations);
    }

    // 近戰打中了（沒穿透也算）：告訴攻擊的人與他用的武器，讓淬毒之類的起作用
    private void SendHit(GameObject attacker, GameObject target, GameObject weapon, int penetrations)
    {
        if (target.IsDead || attacker.IsDead) return;
        var e = AttackHitEvent.FromPool();
        (e.Attacker, e.Target, e.Penetrations, e.Rng) = (attacker, target, penetrations, rng);
        attacker.FireEvent(e);
        if (weapon != attacker) weapon.FireEvent(e);
        e.Return();
        Behead(attacker, target);
    }

    // 遺物專門對付的那一種（照 Qud 的 ModFactionSlayer）：打中、射中時有機率直接砍下頭。
    // 自訂：Qud 只有拿在手上打中的那一把有用，我們穿戴著的遺物都算，護甲與弓才不會白寫
    private void Behead(GameObject attacker, GameObject target)
    {
        if (target.IsDead || attacker.GetPart<Body>()?.Relics is not { } worn) return;
        foreach (var relic in worn)
        {
            if (relic.Prey != target.Blueprint || rng.Next(100) >= relic.SlayPercent) continue;
            Damage.Deal(target, target.Stat(Stats.Hitpoints), attacker, new[] { DamageTags.Unavoidable, DamageTags.IgnoreResist }, null,
                _ => AddLine(LogColor.Mark(attacker == Player ? 'G' : LogColor.Default, $"{attacker.Name}砍下{target.Name}的頭！")));
            return;
        }
    }

    // 有東西死了（Damage.Deal 呼叫）：寫訊息；冒險者打倒的生物給經驗、算任務。有名的人物扣聲望。
    // 死亡訊息可以自訂（S11、D6-7）：藍圖標籤 DeathMessage 是整句（{0} 換成名字），
    // DeathVerb 換掉「死了」那個動詞（「{Name}{DeathVerb}。」）；都沒有就照舊寫
    // 冒險者看不到、也不是他打倒的（流血、中毒死在別處），不寫訊息
    internal void Died(GameObject target, GameObject? killer, Zone? where)
    {
        if (target == Player) return;
        MountDied(target);
        if (target.IsCreature) SpillVampireBlood(target, where);
        if (where != null && target.HasTag("Wall")) ExposeFloor(where, target.X, target.Y);
        if (killer != null && where != null) Avenge(target, killer, where);
        if (target.IsCompanion) { CompanionDied(target, killer); return; }
        if (killer == Player || (where == Zone && Visible[target.X, target.Y])) SayDied(target, killer);
        WitnessesReact(target, where);
        // 同伴打倒的也算冒險者的
        if (killer == null || !SameParty(killer, Player)) { QuestsDeath(target, ours: false); return; }
        if (!target.IsCreature) return;
        AwardKillXp(target, killer);
        KillDeeds(target);
        QuestsDeath(target, ours: true);
        NotableDied(target);
    }

    // 看到村民死掉：看得到的村民當場說一句話，一次最多三個人；死的是配偶、戀人、朋友時說那一句，
    // 有的話優先開口。只看、不影響好感，也不做哀悼
    private const int DeathWitnesses = 3;

    private void WitnessesReact(GameObject dead, Zone? where)
    {
        if (where == null || where != Zone || !Visible[dead.X, dead.Y] || !dead.HasPart<Person>()) return;
        int Rank(GameObject o)
        {
            if (o.GetPart<Relations>() is not { } r || dead.Id == 0) return 0;
            var id = dead.Id.ToString();
            return r.Spouse == id ? 3 : r.Lover == id ? 2 : r.Friend == id ? 1 : 0;
        }
        var speakers = Zone.Creatures.Where(o => o != Player && o != dead && !o.IsDead && o.HasPart<Talker>() && o.HasPart<Person>() && Visible[o.X, o.Y])
            .OrderByDescending(Rank).ThenBy(_ => rng.Next()).Take(DeathWitnesses).ToList();
        var name = dead.GetPart<Person>()?.Name ?? dead.Name;
        foreach (var o in speakers)
        {
            var person = o.GetPart<Person>()!;
            var id = Rank(o) switch { 3 => "death.spouse", 2 => "death.lover", 1 => "death.friend", _ => "death.see" };
            Log.Add($"{person.Name}：「{Speech.Say(id, person, ("dead", name))}」");
        }
    }

    // 生物打死的是灰的，其他的看對誰不利
    private void SayDied(GameObject target, GameObject? killer)
    {
        void Say(string line) => AddLine(LogColor.Mark(target.IsCreature && (killer == null || killer == Player) ? ColorFor(null, target) : LogColor.Default, line));
        var whole = target.BlueprintTag("DeathMessage") ?? target.Tags.GetValueOrDefault("DeathMessage");
        var verb = target.BlueprintTag("DeathVerb") ?? target.Tags.GetValueOrDefault("DeathVerb");
        if (!string.IsNullOrEmpty(whole)) Say(whole.Replace("{0}", target.Name));
        else if (!string.IsNullOrEmpty(verb)) Say($"{target.Name}{verb}。");
        else Say(target.IsCreature ? $"{target.Name}死了。" : $"{target.Name}被打壞了。");
    }
}
