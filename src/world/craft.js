// 製造、修理、熔煉、用掉補給品、裝備壞掉（階段 9）：算好要寫進紀錄的 data（craft-apply.js 照紀錄套）。
// 上限的帳（gather.js 的「現存數量」）：做進成品裡的材料照算；燒掉的燃料、用掉的補給品、壞掉或熔掉讓出的原料扣掉，
// 原料在礦坑、樹、草叢又會出現。成品回推原料照「做它的第一個配方」；「任一種木頭」扣現存最多的那種

import { effLevel, FOOD_MAX, foodValue, hpCap, isFood } from './body.js';
import { heroStats } from './hero.js';
import { checkChance } from './rules.js';
import { handTicks } from './skill-effects.js';
import { maxOf } from './wear.js';

export const REPAIR_SHARE = 0.25; // 修理花做它的主料的幾成（無條件進位）
export const SMELT_SHARE = 0.5; // 熔煉拿回金屬錠的幾成（無條件捨去）
// 工藝：修理每級少 0.5%（最低一成），熔煉每級多 1%（最多八成）
export const CRAFT_SHARE = { repairPer: 0.005, repairMin: 0.1, smeltPer: 0.01, smeltMax: 0.8 };
export const repairShare = (level = 0) =>
  Math.max(CRAFT_SHARE.repairMin, REPAIR_SHARE - CRAFT_SHARE.repairPer * Math.max(0, level));
export const smeltShare = (level = 0) =>
  Math.min(CRAFT_SHARE.smeltMax, SMELT_SHARE + CRAFT_SHARE.smeltPer * Math.max(0, level));
export const REPAIR_TICKS = 240;
export const SMELT_TICKS = 240;
export const USE_TICKS = 60;

const recipeFor = (data, makes) =>
  data.recipes.find((r) => (makes.item ? r.makes.item === makes.item : r.makes.material === makes.material)) ?? null;
const add = (map, id, n) => {
  if (n) map[id] = (map[id] ?? 0) + n;
  return map;
};
const isRaw = (data, id) => !!data.materials[data.materialIndex.get(id)]?.cap;

// 一類材料裡照數量湊：**只有皮可以混著湊**（使用者定：3 張皮可以 2 張鹿皮＋1 張狼皮），
// 木頭、礦石等照舊要同一種（取 pickFrom 最多的那一種）。一樣多照 id 排；
// 湊不到需要的量就照拿得到的，交給 has() 判斷材料夠不夠
const byStock = (pickFrom) => (a, b) => (pickFrom[b] ?? 0) - (pickFrom[a] ?? 0) || a.localeCompare(b);
function pickSpread(data, category, pickFrom, need) {
  const ids = data.materials
    .filter((m) => m.category === category)
    .map((m) => m.id)
    .sort(byStock(pickFrom));
  if (!ids.length) return {};
  if (category !== 'pelt') return { [ids[0]]: need };
  const out = {};
  let left = need;
  for (const id of ids) {
    if (left <= 0) break;
    const take = Math.min(left, pickFrom[id] ?? 0);
    if (take > 0) {
      add(out, id, take);
      left -= take;
    }
  }
  return out;
}

// 配方的材料換成實際的材料 id：{ id: 數量 }（category 從 pickFrom 湊；只有皮會混不同種）
function resolve(data, needs, pickFrom, times = 1) {
  const out = {};
  for (const n of needs) {
    if (n.material) add(out, n.material, n.n * times);
    else for (const [id, k] of Object.entries(pickSpread(data, n.category, pickFrom, n.n * times))) add(out, id, k);
  }
  return out;
}

// 成品（{ item } 或 { material }）n 個回推成採來的原料：{ 原料: 數量 }；回推不了（沒有配方的裝備）回傳 {}
export function rawOf(data, makes, n, stock) {
  if (makes.material && isRaw(data, makes.material)) return { [makes.material]: n };
  const r = recipeFor(data, makes);
  if (!r) return {};
  const out = {};
  for (const [id, k] of Object.entries(resolve(data, r.needs, stock))) {
    const sub = rawOf(data, { material: id }, (k * n) / r.makes.n, stock);
    for (const [m, v] of Object.entries(sub)) add(out, m, v);
  }
  for (const m of Object.keys(out)) out[m] = Math.ceil(out[m]);
  return out;
}

const has = (bag, need) => Object.entries(need).every(([id, n]) => (bag[id] ?? 0) >= n);
const minus = (a, b) => {
  const out = { ...a };
  for (const [id, n] of Object.entries(b)) out[id] = Math.max(0, (out[id] ?? 0) - n);
  return Object.fromEntries(Object.entries(out).filter(([, n]) => n > 0));
};

// 貼著（八方向 1 格內）有沒有鐵砧
export function nearAnvil(world, data, p) {
  for (let dy = -1; dy <= 1; dy++)
    for (let dx = -1; dx <= 1; dx++) if (data.objects[world.objectAt(p.x + dx, p.y + dy)]?.id === 'anvil') return true;
  return false;
}

// 能不能做：回傳 { recipe, spend, burn } 或 { refused: 'combat' | 'anvil' | 'materials' }
export function checkCraft(data, state, recipeId, anvil) {
  const r = data.recipes[data.recipeIndex.get(recipeId)];
  if (!r) return { refused: 'gone' };
  if (state.combat) return { refused: 'busy' };
  if (r.anvil && !anvil) return { refused: 'anvil' };
  const spend = resolve(data, r.needs, state.bag);
  const burn = resolve(data, r.fuel, state.bag);
  const all = { ...spend };
  for (const [id, n] of Object.entries(burn)) add(all, id, n);
  if (!has(state.bag, all)) return { refused: 'materials' };
  return { recipe: r, spend, burn };
}

// 製造（v0.1-combat 定稿，取代 D12）：成功率＝45＋5×工藝等級＋3×（智力、敏捷修正取高的）−5×(難度−12)，夾 5～95%。
// 失敗：時間多花一倍、材料不扣；擲到最差的 5% 又失敗：做進去的材料損失一半（無條件進位）、燃料照燒
export function planCraft(data, state, recipeId, anvil, rng) {
  const c = checkCraft(data, state, recipeId, anvil);
  if (c.refused) return c;
  const r = c.recipe;
  const m = heroStats(data, state.hero).mods;
  const mod = Math.max(m.int, m.dex);
  const chance = checkChance(45, 5, effLevel(state.food, state.hero.skills.craft), mod, r.dc);
  const roll = Math.round(rng.getUniform() * 100);
  const ok = roll < chance;
  const lost = !ok && roll < 5;
  const spent = ok
    ? c.spend
    : lost
      ? Object.fromEntries(Object.entries(c.spend).map(([id, n]) => [id, Math.ceil(n / 2)]))
      : {};
  return {
    recipe: r.id,
    chance,
    roll,
    mod,
    dc: r.dc,
    ok,
    lost,
    spent,
    burned: ok || lost ? c.burn : {},
    made: ok ? r.makes : null,
    // 失敗時間加倍；靈巧縮短手工動作（取整）
    duration: handTicks(r.ticks * (ok ? 1 : 2), effLevel(state.food, state.hero.skills.deftness ?? 0)),
  };
}

// 修理身上那一格：花主料的兩成五（工藝每級少 0.5%，最低一成；無條件進位），修回滿；金屬的要鐵砧。
// 沒有配方的（還做不出來的皮甲）修不了
export function planRepair(data, state, slot, anvil) {
  const id = state.hero.gear[slot];
  const used = state.hero.wear?.[slot] ?? 0;
  if (!maxOf(slot, id) || !used) return { refused: 'fine' };
  if (state.combat) return { refused: 'busy' };
  const r = recipeFor(data, { item: id });
  if (!r) return { refused: 'norecipe' };
  if (r.anvil && !anvil) return { refused: 'anvil' };
  const main = r.needs[0];
  const spent = resolve(
    data,
    [{ ...main, n: Math.ceil(main.n * repairShare(state.hero.skills.craft ?? 0)) }],
    state.bag,
  );
  if (!has(state.bag, spent)) return { refused: 'materials' };
  return {
    slot,
    item: id,
    spent,
    released: rawOf(data, { material: Object.keys(spent)[0] }, Object.values(spent)[0], state.stock),
    duration: handTicks(REPAIR_TICKS, effLevel(state.food, state.hero.skills.deftness ?? 0)),
  };
}

// 熔煉背包裡第 index 件金屬裝備：拿回做它的金屬錠的一半（工藝每級多 1%，最多八成；無條件捨去），
// 其餘的原料讓出上限；要鐵砧
export function planSmelt(data, state, index, anvil) {
  const id = state.hero.items[index];
  const r = id && recipeFor(data, { item: id });
  const metal = r?.needs.filter((n) => data.materials[data.materialIndex.get(n.material)]?.category === 'metal') ?? [];
  if (!metal.length) return { refused: 'nometal' };
  if (state.combat) return { refused: 'busy' };
  if (!anvil) return { refused: 'anvil' };
  const got = {};
  for (const n of metal) add(got, n.material, Math.floor(n.n * smeltShare(state.hero.skills.craft ?? 0)));
  let back = {};
  for (const [m, n] of Object.entries(got)) back = { ...back, ...rawOf(data, { material: m }, n, state.stock) };
  const released = minus(rawOf(data, { item: id }, 1, state.stock), back);
  return {
    index,
    item: id,
    got,
    released,
    duration: handTicks(SMELT_TICKS, effLevel(state.food, state.hero.skills.deftness ?? 0)),
  };
}

// 用掉一份補給品（v0.1-combat 定稿，取代 D12）：回「基礎×(1＋0.08×醫療等級)＋感知修正」，最少 1、不超過上限；
// 基礎寫在材料資料的 healBase（繃帶 6、草藥膏 10），沒寫的用 6；戰鬥中不行
export const BASE_HEAL = 6;
export function planUse(data, state, material) {
  const m = data.materials[data.materialIndex.get(material)];
  if (m?.category !== 'supply' || !(state.bag[material] > 0)) return { refused: 'gone' };
  if (state.combat) return { refused: 'busy' };
  const stats = heroStats(data, state.hero);
  const max = hpCap(stats.hpMax, state.wounds); // 有傷勢時回不到原本的上限（要先包紮）
  if (state.hp >= max) return { refused: 'full' };
  const heal = Math.max(
    1,
    Math.round(
      (m.healBase ?? BASE_HEAL) * (1 + 0.08 * effLevel(state.food, state.hero.skills.medicine)) + stats.mods.per,
    ),
  );
  return {
    material,
    heal,
    hp: Math.min(max, state.hp + heal),
    released: rawOf(data, { material }, 1, state.stock),
    duration: handTicks(USE_TICKS, effLevel(state.food, state.hero.skills.deftness ?? 0)),
  };
}

// 吃東西（食物，design/FREEBUFF.md 第 7 題）：生肉、寒地漿果回飽食度，生存越高生肉越有營養；吃飽了吃不下
export const EAT_TICKS = 60;
export function planEat(data, state, material) {
  const m = data.materials[data.materialIndex.get(material)];
  if (!isFood(m) || !(state.bag?.[material] > 0)) return { refused: 'gone' };
  if (state.combat) return { refused: 'busy' };
  const food = state.food ?? 0;
  if (food >= FOOD_MAX) return { refused: 'food-full' };
  const next = Math.min(
    FOOD_MAX,
    Math.round((food + foodValue(m, effLevel(state.food, state.hero.skills?.survival ?? 0))) * 10) / 10,
  );
  return {
    material,
    food: next,
    gain: Math.round((next - food) * 10) / 10,
    released: rawOf(data, { material }, 1, state.stock),
    duration: handTicks(EAT_TICKS, effLevel(state.food, state.hero.skills.deftness ?? 0)),
  };
}

// 包紮（醫療，design/FREEBUFF.md 第 12 題）：挑最重的一處傷，成功率 50＋4×醫療＋屬性修正，難度照傷勢；
// 成功降一級（降到 0 就癒合）、回一點生命；失敗白花一份補給品、時間加倍
export const TREAT_TICKS = 120;
export const TREAT_DC = 12;
export function planTreat(data, state, material, rng) {
  const m = data.materials[data.materialIndex.get(material)];
  if (m?.category !== 'supply' || !(state.bag?.[material] > 0)) return { refused: 'gone' };
  const wounds = state.wounds ?? [];
  if (!wounds.length) return { refused: 'nowound' };
  if (state.combat) return { refused: 'busy' };
  let index = 0;
  wounds.forEach((w, i) => {
    if (w.sev > wounds[index].sev) index = i;
  });
  const sev = wounds[index].sev;
  const level = effLevel(state.food, state.hero.skills.medicine ?? 0);
  const stats = heroStats(data, state.hero);
  const dc = TREAT_DC + 2 * (sev - 1);
  const chance = checkChance(50, 4, level, Math.max(stats.mods.per, stats.mods.int), dc);
  const roll = rng.getUniformInt(1, 100);
  const ok = roll <= chance;
  const next = ok
    ? wounds.map((w, i) => (i === index ? { ...w, sev: w.sev - 1 } : w)).filter((w) => w.sev > 0)
    : wounds;
  const heal = ok ? Math.max(1, Math.round(((m.healBase ?? BASE_HEAL) / 2 + 2 * sev) * (1 + 0.08 * level))) : 0;
  return {
    material,
    part: wounds[index].part,
    index,
    sev,
    sevAfter: ok ? sev - 1 : sev,
    chance,
    roll,
    ok,
    heal,
    hp: Math.min(hpCap(stats.hpMax, next), state.hp + heal),
    wounds: next,
    released: rawOf(data, { material }, 1, state.stock),
    duration: handTicks(TREAT_TICKS * (ok ? 1 : 2), effLevel(state.food, state.hero.skills.deftness ?? 0)),
  };
}

// 身上那一格壞掉：裝備消失，做它的原料讓出上限
export const planBreak = (data, state, slot) => {
  const item = state.hero.gear[slot];
  return { slot, item, released: rawOf(data, { item }, 1, state.stock) };
};
