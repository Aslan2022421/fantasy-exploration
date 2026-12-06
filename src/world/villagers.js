// 村民（階段 7）：人數照聚落現在的人口標籤；種族人類 70%、矮人 15%、精靈 15%；名字照種族從字表組。
// 每人有一張床（照民房的順序分）。位置由「種子＋這個人＋現在的時間」算出來，不寫紀錄、不進存檔：
// 照一天的作息換場所——夜裡與清晨在家，白天到田裡（一部分顧市集的攤位），中午與傍晚到廣場的井邊，
// 時間一到就沿著圖樣裡的最短路從上一處走過去，走到就待著；走一格的刻數照種族的速度與移動速度。
// 村民擋路；冒險者站的格子村民不會走上去

import { hash01 } from './noise.js';
import { minuteOfDay, stepTicks, TICKS_PER_HOUR } from './rules.js';
import { walkable } from './settle-layouts.js';
import { popTagIndex } from './settlements.js';
import { shopkeeperOf } from './shopkeeper.js';

export const VILLAGER = { moveTicks: 9 }; // moveTicks：找不到種族資料時用
const MINUTE_TICKS = TICKS_PER_HOUR / 60;
const RACES = [
  ['human', 0.7],
  ['dwarf', 0.85],
  ['elf', 1],
];

// 一個聚落現在住的人：[{ id, name, race, home（民房編號）}]
export function residentsOf(world, data, s) {
  const def = data.settlements[s.kind];
  const homes = s.layout.homes;
  if (!homes.length) return [];
  const tag = popTagIndex(world.settleState?.(s.id).pop ?? s.pop0, def);
  const [lo, hi] = def.residents[tag];
  const n = lo + Math.floor(hash01(world.seed, s.x0, s.y0, 9400 + tag) * (hi - lo + 1));
  // 床位：照民房的順序一張一張分（大房子住 2～3 人）；床不夠時從頭再分
  const beds = homes.flatMap((h, home) => h.beds.map((_, bed) => ({ home, bed })));
  const out = [];
  for (let i = 0; i < n; i++) {
    const r = hash01(world.seed, s.x0 + i, s.y0, 9410);
    const race = RACES.find(([, p]) => r < p)[0];
    const parts = data.races[data.raceIndex.get(race)]?.villager?.names ?? [['無'], ['名']];
    const a = parts[0][Math.floor(hash01(world.seed, s.x0 + i, s.y0, 9411) * parts[0].length)];
    const b = parts[1][Math.floor(hash01(world.seed, s.x0 + i, s.y0, 9412) * parts[1].length)];
    // 走一格的刻數照種族的速度與移動速度（跟冒險者、生物同一套，rules.js）
    const def = data.races[data.raceIndex.get(race)];
    const ticks = def ? stepTicks(def.qn, def.ms) : VILLAGER.moveTicks;
    out.push({ id: `${s.id}#${i}`, i, name: `${a}${b}`, race, ticks, ...beds[i % beds.length] });
  }
  return out;
}

// 圖樣裡兩格之間的最短路（八方向，只走 walkable 的格子）：回傳不含起點的每一步 { i, j }；走不到回傳 []
function pathIn(layout, from, to) {
  const key = (c) => `${c.i},${c.j}`;
  const came = new Map([[key(from), null]]);
  const queue = [from];
  for (let q = 0; q < queue.length; q++) {
    const c = queue[q];
    if (c.i === to.i && c.j === to.j) {
      const out = [];
      for (let p = c; p && key(p) !== key(from); p = came.get(key(p))) out.push(p);
      return out.reverse();
    }
    for (let dj = -1; dj <= 1; dj++)
      for (let di = -1; di <= 1; di++) {
        const n = { i: c.i + di, j: c.j + dj };
        if (n.i < 0 || n.j < 0 || n.i >= layout.w || n.j >= layout.h || came.has(key(n))) continue;
        if (!walkable(layout.grid[n.j][n.i])) continue;
        came.set(key(n), c);
        queue.push(n);
      }
  }
  return [];
}

// 作息表（分鐘）：00:00～07:00 與 21:00 以後在家，07:00～12:00、13:00～18:00 上工，
// 12:00～13:00 與 18:00～21:00 到廣場。時間到就從上一段的場所走過去
const SCHEDULE = [
  { from: 0, at: 'home' },
  { from: 7 * 60, at: 'work' },
  { from: 12 * 60, at: 'plaza' },
  { from: 13 * 60, at: 'work' },
  { from: 18 * 60, at: 'plaza' },
  { from: 21 * 60, at: 'home' },
];

// 現在的時刻落在哪一段：at 是這一段的場所、prev 是上一段的（從那裡走過來）、start 是這一段從幾點開始
export function scheduleAt(minute) {
  let k = 0;
  for (let i = 0; i < SCHEDULE.length; i++) if (minute >= SCHEDULE[i].from) k = i;
  return {
    index: k,
    at: SCHEDULE[k].at,
    prev: SCHEDULE[(k + SCHEDULE.length - 1) % SCHEDULE.length].at,
    start: SCHEDULE[k].from,
  };
}

// 每座聚落的場所（第一次用到才列，不進存檔）：田、市集（攤位旁）、廣場（井邊兩格內）
const anchorCache = new WeakMap();
function anchorsOf(layout) {
  let a = anchorCache.get(layout);
  if (a) return a;
  const p = layout.plaza;
  const fields = [];
  const stalls = [];
  const plaza = [];
  for (let j = 0; j < layout.h; j++)
    for (let i = 0; i < layout.w; i++) {
      const code = layout.grid[j][i];
      if (code === 'stall') stalls.push({ i, j });
      if (!walkable(code)) continue;
      if (code === 'field' || code === 'crops') fields.push({ i, j });
      if (Math.max(Math.abs(i - p.i), Math.abs(j - p.j)) <= 2 && (code === 'road' || code === 'ground'))
        plaza.push({ i, j });
    }
  // 市集：站在攤位旁邊那一格（攤位本身擋路）；沒有攤位的村莊就用廣場
  const market = [];
  for (const st of stalls)
    for (const [di, dj] of [
      [1, 0],
      [-1, 0],
      [0, 1],
      [0, -1],
    ]) {
      const c = { i: st.i + di, j: st.j + dj };
      if (walkable(layout.grid[c.j]?.[c.i]) && !market.some((m) => m.i === c.i && m.j === c.j)) market.push(c);
    }
  a = {
    fields,
    market: market.length ? market : plaza,
    plaza: plaza.length ? plaza : [{ i: p.i, j: p.j }],
  };
  anchorCache.set(layout, a);
  return a;
}

// 這個人上工的場所：多數下田，一部分顧攤位；沒有田或攤位就待在廣場
export function workKindOf(seed, s, v) {
  const a = anchorsOf(s.layout);
  if (a.fields.length && hash01(seed, s.x0 + v.i, s.y0, 9430) < 0.7) return 'fields';
  return a.market.length ? 'market' : 'plaza';
}

// 某個人在某種場所的固定落點（圖樣裡的座標）：同一個人每天同一個地方
export function anchorOf(seed, s, v, kind) {
  const a = anchorsOf(s.layout);
  if (kind === 'home') {
    const home = s.layout.homes[v.home];
    return home.spot ?? home.beds[v.bed] ?? s.layout.plaza;
  }
  const list = kind === 'work' ? a[workKindOf(seed, s, v)] : (a[kind] ?? a.plaza);
  const k = Math.floor(hash01(seed, s.x0 + v.i, s.y0, 9440) * list.length);
  return list[Math.min(list.length - 1, k)];
}

// 這個人在 time 時站在哪（世界座標）；hero 是冒險者站的格子
export function villagerAt(seed, s, v, time, hero) {
  const minute = minuteOfDay(time);
  const slot = scheduleAt(minute);
  const from = anchorOf(seed, s, v, slot.prev);
  const to = anchorOf(seed, s, v, slot.at);
  const steps = from.i === to.i && from.j === to.j ? [] : pathIn(s.layout, from, to);
  const since = (minute - slot.start) * MINUTE_TICKS;
  const n = Math.min(steps.length, Math.floor(since / (v.ticks ?? VILLAGER.moveTicks)));
  const world = (c) => ({ x: s.x0 + c.i, y: s.y0 + c.j });
  const isHero = (c) => hero && s.x0 + c.i === hero.x && s.y0 + c.j === hero.y;
  for (const c of [n ? steps[n - 1] : from, n > 1 ? steps[n - 2] : from, from, steps[n], to])
    if (c && !isHero(c)) return world(c);
  return world(from);
}

// 世界加上村民：npcAt(x, y)、npcById(id)、npcsNear(x, y, r)；村民擋路。
// getClock()：{ time, hero }（現在的時間、冒險者站的格子）
export function withVillagers(world, data, getClock) {
  let clock = { time: -1, hx: 0, hy: 0 };
  const placed = new Map(); // 聚落 id → { cells: "x,y" → 村民, list }
  const fresh = () => {
    const { time, hero } = getClock();
    if (time !== clock.time || hero.x !== clock.hx || hero.y !== clock.hy) {
      clock = { time, hx: hero.x, hy: hero.y, hero };
      placed.clear();
    }
  };
  function peopleOf(s) {
    fresh();
    let p = placed.get(s.id);
    if (!p) {
      p = { cells: new Map(), list: [] };
      for (const v of residentsOf(world, data, s)) {
        const at = villagerAt(world.seed, s, v, clock.time, clock.hero);
        const it = { npc: true, id: `npc:${v.id}`, villager: v, settle: s, member: at, cells: [at] };
        p.list.push(it);
        if (!p.cells.has(`${at.x},${at.y}`)) p.cells.set(`${at.x},${at.y}`, it);
      }
      // 店主守著櫃檯，不照村民的作息走；站的那一格照樣擋路
      const shop = shopkeeperOf(world.seed, data, s);
      if (shop) {
        p.list.push(shop);
        const key = `${shop.member.x},${shop.member.y}`;
        if (!p.cells.has(key)) p.cells.set(key, shop);
      }
      placed.set(s.id, p);
    }
    return p;
  }
  function npcAt(x, y) {
    const at = world.settleAt?.(x, y);
    if (!at?.inside) return null;
    return peopleOf(at.settle).cells.get(`${x},${y}`) ?? null;
  }
  function npcById(id) {
    const [sid] = id.slice(4).split('#');
    const s = world.settleById(sid);
    return s ? (peopleOf(s).list.find((it) => it.id === id) ?? null) : null;
  }
  return {
    ...world,
    npcAt,
    npcById,
    // (x, y) 附近 r 格內的村民：[{ id, cells }]（畫面比對誰動了用）
    npcsNear(x, y, r) {
      const out = [];
      for (const s of world.settlesNear(x, y, r))
        for (const it of peopleOf(s).list) out.push({ id: it.id, cells: it.cells });
      return out;
    },
    isPassable: (x, y) => world.isPassable(x, y) && !npcAt(x, y),
    cell(x, y) {
      const c = world.cell(x, y);
      return c && { ...c, npc: npcAt(x, y) };
    },
  };
}
