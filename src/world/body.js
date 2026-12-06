// 食物與傷勢（design/FREEBUFF.md 定稿第 7、12 題）：飽食度照時間掉，飽食見底會失血；
// 挨重擊留下傷勢，傷勢壓低生命上限；繃帶、草藥膏包紮（醫療）把傷養好。數字都是暫定。
// 狀態只在 apply 的時候照紀錄往前走（game-state.js 的 tick），所以讀檔重放結果一樣。

import { DATA } from '../data/load.js';
import { heroStats } from './hero.js';
import { TICKS_PER_HOUR } from './rules.js';

export const FOOD_MAX = 100; // 飽食度上限
export const FOOD_START = FOOD_MAX; // 開局是吃飽的
export const FOOD_PER_HOUR = 2; // 每小時掉幾點飽食（暫定）
export const FOOD_PER_LEVEL = 0.05; // 生存每級少掉這些
export const FOOD_MIN_RATE = 1; // 再怎麼會打獵，每小時至少掉這些
export const STARVE_HP_HOUR = 1; // 飽食 0 時每小時掉幾點生命（暫定，不會餓死）
export const WOUND_SHARE = 0.04; // 每一級傷勢壓低生命上限的幾成
export const WOUND_CAP = 0.4; // 傷勢最多壓低四成
export const WOUND_MAX = 4; // 最多同時幾處
const MEAT_FOOD = 22; // 一份生肉回多少飽食
const HERB_FOOD = 8; // 一份漿果回多少飽食
const PARTS = ['手臂', '腿', '胸腹', '頭'];
// 重擊留下傷勢的門檻：傷害佔生命上限的比例
const HEAVY = [0.18, 0.3, 0.5];

// 能吃的：動物肉（資料寫 edible）、寒地漿果
export const isFood = (m) => !!m && (m.edible || m.id === 'cold-berry');
// 吃一份回多少飽食：生肉照生存多回一點（比較會處理），漿果少一點
export const foodValue = (m, level = 0) =>
  Math.round((m?.category === 'meat' ? MEAT_FOOD + Math.max(0, level) : HERB_FOOD + 0.5 * Math.max(0, level)) * 10) /
  10;
// 每小時掉多少飽食：生存越高越耐餓
export const foodRate = (level = 0) => Math.max(FOOD_MIN_RATE, FOOD_PER_HOUR - FOOD_PER_LEVEL * Math.max(0, level));

// 傷勢壓低多少生命上限（每處傷勢分 1～3 級，一級佔上限的 4%）
export function woundLoss(hpMax, wounds = []) {
  const each = Math.ceil(hpMax * WOUND_SHARE);
  const cap = Math.floor(hpMax * WOUND_CAP);
  const sum = (wounds ?? []).reduce((s, w) => s + each * Math.max(1, w.sev ?? 1), 0);
  return Math.min(cap, sum);
}
export const hpCap = (hpMax, wounds = []) => Math.max(1, hpMax - woundLoss(hpMax, wounds));
export const woundText = (sev) => ['', '輕傷', '重傷', '致命傷'][sev] ?? '傷';

// 這一下會不會留下傷勢：傷害佔生命上限 18% 起算，最多 4 處；部位用骰子挑
export function woundFrom(damage, hpMax, wounds, rng) {
  if (!(damage > 0) || (wounds?.length ?? 0) >= WOUND_MAX) return null;
  const share = damage / Math.max(1, hpMax);
  const sev = share >= HEAVY[2] ? 3 : share >= HEAVY[1] ? 2 : share >= HEAVY[0] ? 1 : 0;
  return sev ? { sev, part: PARTS[rng.getUniformInt(0, PARTS.length - 1)] } : null;
}

// 時間往前走：飽食照生存掉，飽食 0 時累積餓的刻數、每小時掉 1 點生命；生命不超過傷勢壓低的上限
export function tick(state, before) {
  if (typeof state.food !== 'number' || !state.hero) return state;
  const ticks = state.time - (before?.time ?? state.time);
  let { food, starve, hp } = { food: state.food, starve: state.starve ?? 0, hp: state.hp };
  if (ticks > 0) {
    const level = state.hero.skills?.survival ?? 0;
    food = Math.max(0, Math.round((food - (ticks / TICKS_PER_HOUR) * foodRate(level)) * 100) / 100);
    starve = food > 0 ? 0 : starve + ticks;
    const hours = Math.floor(starve / TICKS_PER_HOUR);
    if (hours > 0) {
      hp = Math.max(1, hp - hours * STARVE_HP_HOUR);
      starve -= hours * TICKS_PER_HOUR;
    }
  }
  const cap = hpCap(heroStats(DATA, state.hero).hpMax, state.wounds);
  if (hp > cap) hp = cap;
  if (food === state.food && starve === (state.starve ?? 0) && hp === state.hp) return state;
  return { ...state, food, starve, hp };
}
