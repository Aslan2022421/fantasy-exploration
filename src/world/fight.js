// 戰鬥（規則草案第七章轉成遊戲版，見 design/PLAN.md「戰鬥」）：開戰、一步一步照時間輪流、逃開與跟丟、結束、倒下、休息。
// 每個動作花幾刻：冒險者與生物都照速度 QN 與移動速度 MS（rules.js），每次浮動 ±10%。冒險者每做完一個動作，
// 時間往前走，下一個動作時間比現在早的生物就一個一個動（同時到時冒險者先），所以存檔時一定停在冒險者要動的時候。
// 視線：看得到這場戰鬥的才有反應（生物那邊照冒險者的潛行縮短）。草食只有被打的那隻還手、其他看得到的逃開；
// 掠食看得到的都上來打，打的生物看不到就往最後看到他的地方走，跟丟就離開戰鬥。
// 混食的怪物也會打其他種族的生物（brawl.js），同一場戰鬥照同一個時間輪流；每隻記著自己在打誰（combat.target）。
// 每一步都先算好再寫成紀錄（狀態怎麼改在 fight-apply.js）；查看、威嚇、祈禱在 combat-acts.js；重擊留下的傷勢在 body.js

import { hungerFactor, woundFrom } from './body.js';
import { createBrawl } from './brawl.js';
import { chaseSteps, distanceTo, fleeStep, touching } from './chase.js';
import { createCombatActs } from './combat-acts.js';
import { foeStats } from './foes.js';
import { visibleFrom } from './fov.js';
import { creatureCells } from './herds.js';
import { heroStats } from './hero.js';
import { planRest } from './rest.js';
import { paced, resolveAttack } from './rules.js';
import { ambushAv, mobilityEscape, noticeRange, tameRange } from './skill-effects.js';
import { WANDER } from './wander.js';
import { wearFor } from './wear.js';

export { applyFight } from './fight-apply.js';

export const ENGAGE_RANGE = 10; // 看得到這場戰鬥的距離的預設值（有給 env.sight 就照察覺的視野半徑）：掠食生物撲上來、同群有反應
export const ESCAPE_RANGE = 20; // 生物看得到冒險者的距離；打的都離超過這麼遠算脫離，逃的超過就停下
const PLAYER = 'player';
// 休息 1 小時回多少、一天幾次是生存的事（rest.js 與 skill-effects.js）

// env：{ world, data, state()（現在的狀態）, record(entry), dice(tag)（這一筆的骰子）, sight()（視野半徑）, startAt（起點）}
export function createFight(env) {
  const { world, data } = env;
  const st = () => env.state();
  const hero = () => heroStats(data, st().hero, hungerFactor(st().food)); // 餓的時候技能打折（body.js）
  const sight = () => env.sight?.() ?? ENGAGE_RANGE; // 冒險者幾格內看得到：照察覺（skill-effects.js）
  // 生物幾格內發現冒險者：照冒險者的潛行縮短（同一個視野半徑，最低 50%）
  const notice = () => noticeRange(sight(), st().hero.skills.stealth ?? 0);

  function foe(id) {
    const info = world.creatureById(id);
    if (!info) return null;
    const stats = foeStats(data.species[info.species], info.herd.env);
    return { ...info, stats, hp: info.hp ?? stats.hp };
  }
  const liveFoes = () => (st().combat?.foes ?? []).filter((id) => world.creatureById(id));
  const inCombat = (id) => !!st().combat && (st().combat.foes.includes(id) || st().combat.flee.includes(id));
  const seenIn = (set, cells) => cells.some((c) => set.has(`${c.x},${c.y}`));
  const aimOf = (id) => st().combat?.target?.[id] ?? PLAYER; // 這隻在打誰：冒險者或另一隻生物的 id
  // extra：{ target 要打誰, from 逃誰（打牠的生物）, aimSpecies 目標的物種 }，沒寫的都是冒險者
  const entry = (id, extra = {}) => {
    const f = foe(id);
    return { id, x: f.member.x, y: f.member.y, hp: f.hp, species: data.species[f.species].id, ...extra };
  };
  // 據點那群的一隻被打倒（hp 0）：{ nest: { id, pop 扣完的人口 } } 寫進紀錄，不然空的
  const nestLoss = (f, hp) => {
    if (hp > 0 || !f.herd.nest || !world.nestState) return {};
    return { nest: { id: f.herd.nest, pop: Math.max(0, world.nestState(f.herd.nest).pop - 1) } };
  };
  // 查看生物、威嚇、祈禱（combat-acts.js）：都花一個動作，戰鬥中的生物接著動
  const acts = createCombatActs({ data, world, st, hero, foe, record: env.record, dice: env.dice, advance });
  const brawl = createBrawl({
    nestLoss,
    world,
    data,
    st,
    foe,
    entry,
    seenIn,
    inCombat,
    record: env.record,
    dice: env.dice,
    step: (...a) => step(...a),
    leave: (...a) => leave(...a),
    range: ENGAGE_RANGE,
  });

  // 一群裡現在看得到冒險者、還沒在戰鬥中的（10 格內）
  function watchers(herd, view, range = notice()) {
    const p = st().player;
    return world
      .liveMembers(herd)
      .filter((id) => !inCombat(id) && distanceTo(foe(id).cells, p) <= range && seenIn(view, foe(id).cells));
  }

  // target 被冒險者打到：草食的只有牠還手、看得到的同伴逃開；掠食的看得到的都加入
  function provoke(target, ambush, cause) {
    const f = foe(target);
    const view = visibleFrom(world, data, st().player, sight());
    const others = watchers(f.herd, view).filter((id) => id !== target);
    const herbivore = data.species[f.species].diet === 'herbivore';
    const fighters = herbivore ? [target] : [target, ...others];
    const fleeing = herbivore ? others : [];
    return env.record({
      verb: 'engage',
      data: { foes: fighters.map(entry), flee: fleeing.map(entry), ambush, join: !!st().combat },
      cause,
    });
  }

  // 冒險者做完一個動作之後：時間到了的生物一個一個動；再看有沒有掠食、混食生物撲上來；最後看結束沒
  function advance(cause) {
    let view = null;
    const sees = () => {
      view ??= visibleFrom(world, data, st().player, ESCAPE_RANGE);
      return view;
    };
    for (let guard = 0; guard < 200 && st().combat; guard++) {
      const { next, foes, flee } = st().combat;
      const due = [...foes, ...flee].filter((id) => next[id] < st().time && world.creatureById(id));
      if (!due.length) break;
      const id = due.reduce((a, b) => (next[b] < next[a] ? b : a)); // 同時的照加入順序
      if (flee.includes(id)) fleeAction(id, sees(), cause);
      else fightAction(id, sees(), cause);
    }
    if (!st().combat) return;
    joinHunters(cause);
    const p = st().player;
    // 逃的也算「還在附近」：威嚇過的那一群要真的跑遠才脫戰，不然下一歩又撲上來
    const around = [...st().combat.foes, ...st().combat.flee].filter((id) => world.creatureById(id));
    // 只有怪物打其他生物、沒牽涉到冒險者的打鬥，結束時不寫「你甩開了敵人」。
    // 冒險者這邊照機動縮短要跑的距離（20 − floor(L/2)）
    const away = mobilityEscape(st().hero.skills.mobility ?? 0);
    if (!around.length || !around.some((id) => distanceTo(foe(id).cells, p) <= away))
      env.record({ verb: 'escape', data: { quiet: !st().combat.hero }, cause });
  }

  // 打的生物：混食的每次重挑最近的目標；打的是另一隻生物交給 brawl.js。
  // 打冒險者：看得到就追他、貼著就咬；看不到就往最後看到他的地方走，到了還看不到就跟丟
  function fightAction(id, view, cause) {
    const f = foe(id);
    const omnivore = data.species[f.species].diet === 'omnivore';
    const aim = (omnivore && brawl.pickAim(f, view)) || aimOf(id);
    if (aim !== PLAYER) return brawl.act(f, aim, view, cause);
    const p = st().player;
    const sees = seenIn(view, f.cells);
    if (sees && touching(f.cells, p)) return creatureAttack(f, cause);
    const target = sees ? p : st().combat.seen[id];
    if (!sees && (!target || touching(f.cells, target))) return leave(f, 'lost', cause);
    const sp = data.species[f.species];
    const to = chaseSteps(world, sp, id, f.member, target, p)[0];
    if (!to && !sees) return leave(f, 'lost', cause);
    step(f, to ?? f.member, sees ? { ...p } : null, cause, PLAYER);
  }

  // 逃的生物：離威脅（冒險者或打牠的生物）超過 ESCAPE_RANGE、或冒險者看不到牠就停下，不然往遠處走一步
  function fleeAction(id, view, cause) {
    const f = foe(id);
    const p = st().player;
    const from = st().combat.from?.[id] ?? PLAYER;
    const threat = from === PLAYER ? p : foe(from)?.member;
    if (!threat || distanceTo(f.cells, threat) > ESCAPE_RANGE || !seenIn(view, f.cells)) return leave(f, 'fled', cause);
    step(f, fleeStep(world, data.species[f.species], id, f.member, threat, p) ?? f.member, null, cause);
  }

  // aim：這一步之後牠在打誰（改了才要寫；逃的不寫）
  function step(f, to, seenAt, cause, aim) {
    const sp = data.species[f.species];
    return env.record({
      verb: 'cmove',
      actor: f.id,
      // path：走過的格子（畫面逐格播放用）；cells：起點與終點佔的格子（丟畫面快取用）
      data: {
        from: f.member,
        to,
        path: [to],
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

  function creatureAttack(f, cause) {
    const h = hero();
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
        wear: wearFor(st().hero, { hit: res.hit }),
      },
      cause,
    });
    if (hp <= 0) env.record({ verb: 'down', data: { at: env.startAt, from: p, hp: h.hpMax }, cause: rec.id });
  }

  // 附近看得到冒險者的掠食生物撲上來（不在戰鬥中時開戰，在戰鬥中時加入）；
  // 混食的怪物看冒險者看得到的範圍裡有沒有不同種族的生物（冒險者也算）可以打（brawl.js）
  function joinHunters(cause) {
    const p = st().player;
    let view = null;
    let wide = null;
    let near = null;
    const nearby = () => {
      near ??= world.creaturesNear(p.x, p.y, ESCAPE_RANGE);
      return near;
    };
    // herdsNear 看的是落腳處，掠食、混食生物最遠遊蕩到 WANDER.predator.radius 格外
    for (const { herd } of world.herdsNear(p.x, p.y, ESCAPE_RANGE + 4 + WANDER.predator.radius)) {
      const diet = data.species[herd.species].diet;
      if (diet === 'omnivore') {
        wide ??= visibleFrom(world, data, p, ESCAPE_RANGE);
        brawl.spot(herd, wide, nearby, cause);
        continue;
      }
      if (diet !== 'predator' || world.inSettleArea?.(p.x, p.y)) continue; // 在聚落裡（安全區）不撲上來
      // 馴養：掠食者撲上來的距離每 5 級 −1 格（本來就要比察覺的視野半徑近）
      const reach = Math.max(1, notice() - tameRange(st().hero.skills['animal-handling'] ?? 0));
      view ??= visibleFrom(world, data, p, reach);
      const ids = watchers(herd, view, reach);
      if (!ids.length) continue;
      env.record({
        verb: 'engage',
        data: { foes: ids.map(entry), flee: [], ambush: false, join: !!st().combat },
        cause,
      });
    }
  }

  return {
    hero,
    foe,
    liveFoes,
    ...acts,
    // 冒險者走了一步之後：戰鬥中讓生物跟上；不在戰鬥中就看有沒有掠食、混食生物撲上來
    afterMove(cause) {
      if (st().combat) return advance(cause);
      joinHunters(cause);
      return null;
    },
    // 冒險者攻擊一隻生物（花一個動作的刻數）。牠還沒在打冒險者（不在戰鬥中、在逃、在打別的生物）就先惹上牠；
    // 牠不在戰鬥中時是伏擊：這一下對方閃避減半、盜賊背襲多穿透。打不到（太遠、看不到）回傳 { refused }
    attack(id, cause) {
      const f = foe(id);
      if (!f) return { refused: 'gone' };
      const h = hero();
      const p = st().player;
      const dist = distanceTo(f.cells, p);
      if (h.ranged) {
        const seen = visibleFrom(world, data, p, h.range);
        if (dist > h.range || !seenIn(seen, f.cells)) return { refused: 'range' };
      } else if (dist > 1) return { refused: 'range' };
      const unaware = !inCombat(id);
      if (!st().combat?.foes.includes(id) || aimOf(id) !== PLAYER) provoke(id, unaware, cause);
      const first = unaware;
      // 伏擊：還沒察覺的那一隻閃避減半、防護照潛行減（2～6），盜賊背襲多穿透
      const ambush = first ? ambushAv(st().hero.skills.stealth ?? 0) : 0;
      const res = resolveAttack(env.dice('strike'), {
        acc: h.acc,
        pv: h.pv,
        dice: h.dice,
        ev: first ? Math.ceil(f.stats.ev / 2) : f.stats.ev,
        av: Math.max(0, f.stats.av - ambush),
        extra: first ? h.sneak : 0,
      });
      const hp = Math.max(0, f.hp - res.damage);
      const species = data.species[f.species].id;
      const detail = {
        ...res,
        hp,
        species,
        sneak: first && h.sneak > 0 && res.hit,
        ambush,
        cells: f.cells,
        duration: paced(h.ticks, env.dice('pace')),
        wear: wearFor(st().hero, { attacking: true }),
        ...nestLoss(f, hp),
      };
      const rec = env.record({ verb: 'attack', target: id, data: detail, cause });
      if (!liveFoes().length) env.record({ verb: 'victory', data: {}, cause: rec.id });
      else advance(rec.id);
      return rec;
    },
    // 休息 1 小時（rest.js）：野外照生存多回一點、生存 8／16 級每天多休息幾次；戰鬥中不行
    rest(cause) {
      const plan = planRest(world, st(), hero().hpMax);
      return plan.refused ? plan : env.record({ ...plan, cause });
    },
  };
}
