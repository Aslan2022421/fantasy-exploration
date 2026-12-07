// 據點跟著冒險者的動作變（見 design/PLAN.md「據點」）。冒險者每做完一個動作看一次附近的據點：
// - 外面那群全倒了：記一筆清光（人口在每隻倒下時已經扣過，標籤跟著換）
// - 清光後過了 NEST.respawn 刻、人口還沒用完：重生新的一群（舊的倒下紀錄清掉）
// - 看得到據點（圖樣任一格）、離上次擲隔了 NEST.rollEvery 刻：擲一次 D12 對抗（暫定：看到時才結算，加入劇情戰役時要再改）
//   v0.1-combat 定稿取代 D12：兩邊照共用檢定的形狀算成功率（以 50 為 50%），相減後擲一次均勻亂數看誰贏；
//   兩邊差 6 以上時贏面 5%／95% 封頂；擲到最兩端 5% 算「自然 12」加倍。贏輸增減人口上限的 NEST.share。
//   據點 SETTLE.rival 格內有聚落時，對手換成那座聚落（照它的人口標籤修正）；據點贏又擲到自然 12，聚落人口減上限的 SETTLE.loss
// 寶箱：第一次打開才做開箱檢定（盜竊），成功拿寶箱表上最好的一列、失敗拿普通的一列（chest.js）
// 結果都先算好再寫成紀錄（狀態怎麼改在 nest-apply.js），骰子用「主種子＋紀錄編號」開

import { effLevel } from './body.js';
import { chestOption, chestRow } from './chest.js';
import { PART_TRUNK } from './footprint.js';
import { visibleFrom } from './fov.js';
import { heroStats } from './hero.js';
import { NEST, nestArea, tagOf } from './nests.js';
import { regardAt } from './regard.js';
import { checkChance } from './rules.js';
import { gapBetweenRects, POP_TAGS, popTagIndex, SETTLE } from './settlements.js';

export const OPEN_TICKS = 18; // 打開寶箱花幾刻
const WATCH = 48; // 冒險者幾格內的據點才看清光與重生

// env：{ world, data, state()（現在的狀態）, record(entry), dice(tag) }
export function createNestWatch(env) {
  const { world, data } = env;
  const st = () => env.state();
  const defOf = (n) => data.nests[n.kind];
  const herdOf = (n) => world.herdsOf(n.zx, n.zy).find((h) => h.nest === n.id) ?? null;
  const center = (n) => ({ x: n.x0 + (n.w >> 1), y: n.y0 + (n.h >> 1) });
  const area = nestArea; // 據點範圍可能變的區塊（畫面丟快取用）

  function cleared(n, s, cause) {
    const herd = herdOf(n);
    if (!herd || s.clearedAt != null || s.pop <= 0 || world.liveMembers(herd).length) return;
    // 一隻都沒出來過（人口 0、還沒生）不算清光
    if (!Object.keys(st().creatures).some((id) => id.startsWith(`${herd.id}#`))) return;
    env.record({ verb: 'nestclear', target: center(n), data: { nest: n.id, kind: defOf(n).id, area: area(n) }, cause });
    // 清掉據點讓附近聚落的好感度變好（第二輪 B1：好感度從紀錄來）
    for (const r of regardAt(world, st(), center(n), 'nest')) env.record({ ...r, cause });
  }

  function respawn(n, s, cause) {
    const herd = herdOf(n);
    if (!herd) return;
    const size = Math.min(herd.members.length, s.pop);
    env.record({
      verb: 'nestspawn',
      target: center(n),
      data: { nest: n.id, herd: herd.id, size, kind: defOf(n).id, area: area(n) },
      cause,
    });
  }

  // 據點 SETTLE.rival 格內最近的聚落（有的話對手換成它）
  function rivalOf(n) {
    const near = world.settlesNear?.(center(n).x, center(n).y, SETTLE.rival + Math.max(n.w, n.h)) ?? [];
    let best = null;
    for (const s of near) {
      const d = gapBetweenRects(n, s);
      if (d < SETTLE.rival && (!best || d < best.d)) best = { s, d };
    }
    return best?.s ?? null;
  }

  function roll(n, s, cause) {
    const def = defOf(n);
    const dice = env.dice('nest');
    const tag = tagOf(s.pop, def.popMax);
    // 對手的修正：附近有聚落時是聚落（人口標籤修正），不然是世界系統
    const town = rivalOf(n);
    const sdef = town && data.settlements[town.kind];
    const oppMod = town ? world.settleTag(town).mod : NEST.worldMod;
    // 兩邊照共用檢定的形狀算（技能當 0），差 6 以上封頂 5%／95%；平手（差 0）剛好一半
    const mine = checkChance(50, 0, 0, tag.mod, 12);
    const theirs = checkChance(50, 0, 0, oppMod, 12);
    const chance = Math.max(5, Math.min(95, 50 + (mine - theirs)));
    const roll = dice.getUniformInt(1, 100);
    const win = roll <= chance;
    const crit = win ? roll <= 5 : roll > 95;
    const step = Math.max(1, Math.round(def.popMax * NEST.share)) * (crit ? 2 : 1);
    const pop = Math.max(0, Math.min(def.popMax, s.pop + (win ? step : -step)));
    // 據點贏而且自然 12：聚落的人口減上限的 SETTLE.loss
    const before = town ? world.settleState(town.id).pop : null;
    const settlePop =
      town && win && crit ? Math.max(0, before - Math.max(1, Math.round(sdef.pop[1] * SETTLE.loss))) : before;
    const herd = herdOf(n);
    env.record({
      verb: 'nestroll',
      target: center(n),
      data: {
        nest: n.id,
        kind: def.id,
        chance,
        roll,
        mod: tag.mod,
        opp: theirs,
        oppMod,
        win,
        ...(town
          ? {
              settle: town.id,
              settleName: town.name,
              settlePop,
              settleTag: POP_TAGS[popTagIndex(settlePop, sdef)].name,
              settleTagBefore: POP_TAGS[popTagIndex(before, sdef)].name,
            }
          : {}),
        before: s.pop,
        pop,
        // 外面那群第一次被看到時，出來幾隻就定下來（之後人口變了也不會憑空消失）
        size: s.size ?? Math.min(herd?.members.length ?? 0, s.pop),
        tag: tagOf(pop, def.popMax).name,
        area: area(n),
      },
      cause,
    });
  }

  return {
    // 冒險者做完一個動作之後
    afterAction(cause) {
      const s0 = st();
      const p = s0.player;
      for (const n of world.nestsNear(p.x, p.y, WATCH)) {
        const s = world.nestState(n.id);
        if (s.clearedAt == null) cleared(n, s, cause);
        else if (s.pop > 0 && st().time >= s.clearedAt + NEST.respawn) respawn(n, s, cause);
      }
      let view = null;
      for (const n of world.nestsNear(p.x, p.y, NEST.sight)) {
        const s = world.nestState(n.id);
        if (s.pop <= 0 || (s.rolledAt != null && st().time - s.rolledAt < NEST.rollEvery)) continue;
        view ??= visibleFrom(world, data, p, NEST.sight);
        let seen = false;
        for (let y = n.y0; y < n.y0 + n.h && !seen; y++)
          for (let x = n.x0; x < n.x0 + n.w && !seen; x++) seen = view.has(`${x},${y}`);
        if (seen) roll(n, s, cause);
      }
    },
    // 這格是不是還沒開的寶箱：回傳當成「來源」的樣子 { x, y, chest（據點 id）, cells } 或 null
    chestAt(x, y) {
      const at = world.nestAt?.(x, y);
      if (!at?.inside || at.nest.chest.x !== x || at.nest.chest.y !== y) return null;
      if (world.nestState(at.nest.id).opened) return null;
      return { x, y, chest: at.nest.id, cells: [{ x, y }] };
    },
    // 打開寶箱（要貼著、不在戰鬥中，呼叫的人先檢查）：開箱檢定（盜竊對難度 12），成功拿好的一列、失敗拿普通的
    open(src, cause) {
      const n = world.nestById(src.chest);
      const def = defOf(n);
      const dice = env.dice('chest');
      const mods = heroStats(data, st().hero).mods;
      const skill = effLevel(st().food, st().hero.skills.thievery ?? 0);
      const chance = checkChance(50, 3, skill, Math.max(mods.dex, mods.int), 12);
      const roll = Math.round(dice.getUniform() * 100);
      const ok = roll < chance;
      const { index, row } = chestRow(def, ok);
      const option = chestOption(dice, row);
      const got = {};
      let item = null;
      if (option.item) item = option.item;
      else {
        const material = option.wood ? nearbyWood(n) : option.material;
        got[material] = dice.getUniformInt(option.count[0], option.count[1]);
      }
      return env.record({
        verb: 'open',
        target: { x: src.x, y: src.y },
        data: {
          nest: n.id,
          kind: def.id,
          chance,
          roll,
          ok,
          row: index,
          got,
          item,
          duration: OPEN_TICKS,
          cells: { [`${src.x},${src.y}`]: true },
        },
        cause,
      });
    },
  };

  // 據點附近最近的一棵樹砍得出什麼木材（陰暗的沼澤的寶箱用）；附近沒有樹給石塊
  function nearbyWood(n) {
    const c = center(n);
    for (let r = 1; r <= 30; r++)
      for (let dy = -r; dy <= r; dy++)
        for (let dx = -r; dx <= r; dx++) {
          if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
          const o = world.objectAt(c.x + dx, c.y + dy);
          if (o < 0 || world.objectPartAt(c.x + dx, c.y + dy) !== PART_TRUNK) continue;
          const yields = data.objects[o].gather?.yields?.[0]?.weights;
          if (yields) return Object.keys(yields)[0];
        }
    return 'stone';
  }
}
