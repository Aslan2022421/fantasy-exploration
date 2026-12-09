// 生物平常的遊蕩：位置由「種子＋這一群＋現在的時間」算出來，不寫紀錄、不進存檔，讀檔重放結果一樣。
// 每一群每隔一段時間（WANDER.period，每群固定、各群錯開）在落腳處附近（radius 格內）換一個位置，
// 整群一格一格走過去（照 DF：大家走路一樣快，一格 BASE_ACTION_TICKS 刻，跟冒險者一樣），到了就站著。第 0 段在落腳處。
// 整群一起決定站哪：有一隻在新位置放不下（水、走不過去、冒險者站在那裡）整群就留在上一個位置，再不行整群回落腳處的原位。
// 整群一起動，各隻的相對位置不變，所以不會疊在一起

import { creatureCells } from './herds.js';
import { hash01 } from './noise.js';
import { lineSteps } from './path.js';
import { BASE_ACTION_TICKS } from './rules.js';

export const WANDER = {
  herbivore: { period: [240, 720], radius: 6 }, // 草食：1～3 分鐘換一次吃草的位置
  predator: { period: [120, 360], radius: 12 }, // 掠食：巡得勤、範圍大
  omnivore: { period: [120, 360], radius: 12 }, // 混食（怪物）：照掠食的節奏
};

// 第 k 段要去的位置（相對落腳處）
function spot(seed, home, k, radius) {
  if (k <= 0) return { x: 0, y: 0 };
  const a = hash01(seed, home.x, home.y, 7000 + 2 * k) * Math.PI * 2;
  const r = Math.round(hash01(seed, home.x, home.y, 7001 + 2 * k) * radius);
  return { x: Math.round(Math.cos(a) * r), y: Math.round(Math.sin(a) * r) };
}

// 這一群在 time 時相對落腳處偏了多少：{ now 現在, prev 這一段出發前 }。radius 有給就照它（據點那群照據點的範圍）
export function herdOffset(seed, herd, sp, time, radius = null) {
  const cfg = WANDER[sp.diet] ?? WANDER.herbivore;
  const r = radius ?? cfg.radius;
  const home = herd.members[0];
  const [lo, hi] = cfg.period;
  const period = lo + Math.floor(hash01(seed, home.x, home.y, 6990) * (hi - lo + 1));
  const phase = Math.floor(hash01(seed, home.x, home.y, 6991) * period);
  const t = Math.max(0, time) + phase;
  const k = Math.floor(t / period);
  const from = spot(seed, home, k - 1, r);
  const to = spot(seed, home, k, r);
  const steps = lineSteps(from, to);
  const n = Math.min(steps.length, Math.floor((t - k * period) / BASE_ACTION_TICKS));
  return { now: n ? steps[n - 1] : from, prev: from };
}

// 第 m 隻在 time 時的錨點；hero 是冒險者站的格子（生物不會走到他身上）。
// opts：{ radius 遊蕩半徑（據點那群）, avoid(x, y) 不去的格子（動物避開據點的範圍）}
export function wanderAt(world, sp, herd, m, time, hero, opts = {}) {
  const base = herd.members[m];
  const off = herdChoice(world, sp, herd, time, hero, opts);
  return { x: base.x + off.x, y: base.y + off.y };
}

// 整群這個時間站哪個偏移：同一群、同一刻、同一個冒險者位置只算一次。
// opts.taken(x, y)：別群已經站的格子（creatures.js 照群的編號排先後，後面的讓前面的）
const choices = new Map();
function herdChoice(world, sp, herd, time, hero, opts) {
  // 有沒有讓別群（taken）算出來的結果不一樣，分開記
  const key = `${world.seed}|${herd.id}|${time}|${hero?.x},${hero?.y}|${opts.taken ? 1 : 0}`;
  const hit = choices.get(key);
  if (hit && hit.herd === herd) return hit.off;
  const { now, prev } = herdOffset(world.seed, herd, sp, time, opts.radius);
  const fits = (a) =>
    creatureCells(sp, a).every(
      (c) =>
        world.groundPassable(c.x, c.y) &&
        world.waterAt(c.x, c.y) < 0 &&
        !(hero && c.x === hero.x && c.y === hero.y) &&
        !opts.avoid?.(c.x, c.y) &&
        !opts.taken?.(c.x, c.y),
    );
  const all = (o) => herd.members.every((b) => fits({ x: b.x + o.x, y: b.y + o.y }));
  const off = [now, prev].find(all) ?? { x: 0, y: 0 };
  if (choices.size > 4000) choices.clear();
  choices.set(key, { herd, off });
  return off;
}
