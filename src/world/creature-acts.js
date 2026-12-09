// 戰鬥中生物自己的三個動作各寫成一筆紀錄：走一步（追、逃、遊走）、離開戰鬥、咬冒險者。
// 要不要做、往哪走由 fight.js 決定；這裡只算這一筆的內容

import { woundFrom } from './body.js';
import { creatureCells } from './herds.js';
import { paced, resolveAttack } from './rules.js';
import { wearFor } from './wear.js';

const PLAYER = 'player';

// env：{ data, st()（現在的狀態）, hero()（冒險者的數值）, record(entry), dice(tag), startAt（倒下後回到的起點）}
export function createCreatureActs(env) {
  const { data, st } = env;

  // aim：這一步之後牠在打誰（改了才要寫；逃的不寫）。
  // more：{ path 跑的時候一個動作走過的格子（最後一格是 to）, run 跑步的狀態（gait.js）}
  function step(f, to, seenAt, cause, aim, more = {}) {
    const sp = data.species[f.species];
    return env.record({
      verb: 'cmove',
      actor: f.id,
      // path：走過的格子（畫面逐格播放用）；cells：起點與終點佔的格子（丟畫面快取用）
      data: {
        from: f.member,
        to,
        path: more.path ?? [to],
        ...(more.run ? { run: more.run } : {}),
        species: sp.id,
        ticks: paced(f.stats.moveTicks, env.dice('pace')),
        seenAt,
        cells: [...f.cells, ...creatureCells(sp, to)],
        ...(aim !== undefined ? { aim } : {}),
      },
      cause,
    });
  }

  function leave(f, reason, cause) {
    env.record({ verb: 'leave', actor: f.id, data: { reason, species: data.species[f.species].id }, cause });
  }

  // run：出手時加速重來（gait.js 的 pause）
  function creatureAttack(f, cause, run) {
    const h = env.hero();
    const res = resolveAttack(env.dice('bite'), { ...f.stats, ev: h.ev, av: h.av });
    const hp = Math.max(0, st().hp - res.damage);
    const wound = woundFrom(res.damage, h.hpMax, st().wounds, env.dice('wound')); // 重擊留下傷勢（body.js）
    const species = data.species[f.species].id;
    const p = { ...st().player };
    const rec = env.record({
      verb: 'attack',
      actor: f.id,
      target: PLAYER,
      data: {
        ...res,
        hp,
        ...(wound && { wound }),
        species,
        ticks: paced(f.stats.attackTicks, env.dice('pace')),
        seenAt: p,
        aim: PLAYER,
        ...(run ? { run } : {}),
        wear: wearFor(st().hero, { hit: res.hit }),
      },
      cause,
    });
    if (hp <= 0) env.record({ verb: 'down', data: { at: env.startAt, from: p, hp: h.hpMax }, cause: rec.id });
  }

  return { step, leave, creatureAttack };
}
