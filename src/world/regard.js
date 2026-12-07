// 聚落經濟第二批：好感度、談價（交涉）與表演換錢。數字都是暫定。
// 好感度記在 state.regard（聚落 id → −5～10）；今天談過幾次記在 state.haggle（同一天第二次起難度 +2），
// 表演一天一次記在 state.perform。價格的換算只在這裡，買賣（trade.js）與雜貨鋪視窗共用。
// 第二輪 B1：好感度只從「做了事」的紀錄來（清附近據點、打倒會攻擊人的生物、完成委託），
// 談價談成不談成都不再動好感度（談成的折扣照舊）。

import { effLevel } from './body.js';
import { attrMod, checkChance, dayOf } from './rules.js';

// 好感度：買價最多便宜 20%（每點 2%）、賣價最多多 10%（每點 1%）
export const REGARD = {
  min: -5,
  max: 10,
  buyPer: 0.02,
  sellPer: 0.01,
  buyCap: 0.2,
  sellCap: 0.1,
  range: 48, // 聚落這麼多格內做的事才算（暫定）
  gain: { nest: 2, kill: 1 }, // 清一個據點、打倒一隻會攻擊人的生物各加多少（暫定）
};
export const regardOf = (state, id) => state.regard?.[id] ?? 0;
export const clampRegard = (n) => Math.max(REGARD.min, Math.min(REGARD.max, Math.round(n)));
export const regardOff = (n = 0) => Math.min(REGARD.buyCap, Math.max(0, n) * REGARD.buyPer);
export const regardBonus = (n = 0) => Math.min(REGARD.sellCap, Math.max(0, n) * REGARD.sellPer);

// 談價：共用檢定（商人難度 16），談成買價便宜 10%、交涉 14 級起 25%；同一天每多談一次難度 +2
export const HAGGLE = { dc: 16, off: 0.1, offHigh: 0.25, high: 14, repeat: 2 };
export const hagglesToday = (state, id, day = dayOf(state.time ?? 0)) =>
  state.haggle?.[id]?.day === day ? (state.haggle[id].n ?? 0) : 0;
export const haggleDc = (state, id, day) => HAGGLE.dc + HAGGLE.repeat * hagglesToday(state, id, day);
export const haggleChance = (state, id, day) => {
  const level = effLevel(state.food ?? 100, state.hero?.skills?.influence ?? 0);
  const cha = attrMod(state.hero?.attrs?.cha ?? 10);
  return checkChance(50, 3, level, cha, haggleDc(state, id, day));
};
export const haggleOff = (state) => ((state.hero?.skills?.influence ?? 0) >= HAGGLE.high ? HAGGLE.offHigh : HAGGLE.off);
// 買價折扣取「好感度」與「談成的價」較高的那一項（照規格：價格取高的那一項）
export const priceOff = (state, id) => Math.max(regardOff(regardOf(state, id)), state.haggle?.[id]?.off ?? 0);
export const buyPrice = (base, state, id) => Math.max(1, Math.round(base * (1 - priceOff(state, id))));
export const sellPrice = (base, state, id) => Math.max(1, Math.round(base * (1 + regardBonus(regardOf(state, id)))));

// 做了一件事之後，附近聚落各該加多少好感度：回傳要寫的紀錄（verb 'regard'）
export function regardAt(world, state, at, why) {
  const add = REGARD.gain[why] ?? 0;
  return (world.settlesNear?.(at.x, at.y, REGARD.range) ?? []).map((s) => {
    const total = clampRegard(regardOf(state, s.id) + add);
    return {
      verb: 'regard',
      target: { ...s.plaza },
      data: { settle: s.id, settleName: s.name, why, add, total },
    };
  });
}

// 紀錄 → 狀態；不是好感度的動詞回 null（game-state.js 接著往下試）
export function applyRegard(state, rec) {
  if (rec.verb !== 'regard') return null;
  return { ...state, regard: { ...state.regard, [rec.data.settle]: rec.data.total } };
}

// 表演：收入 =（3 + 等級 + 魅力修正）× 聚落係數（村 1、鎮 2、城 3；堡壘、要塞照城鎮）；
// 吟遊詩人 ×1.5；每 5 級好感度 +1；一天在同一座聚落表演一次，花半小時
export const PERFORM = { base: 3, per5: 5, ticks: 30 * 60 * 4 };
const FACTOR = { village: 1, town: 2, city: 3, fort: 2, fortress: 3 };
export const performFactor = (kind) => FACTOR[kind] ?? 1;
export const performRegard = (level = 0) => Math.floor(Math.max(0, level) / PERFORM.per5);
export function performIncome(state, kind) {
  const level = state.hero?.skills?.performance ?? 0;
  const cha = attrMod(state.hero?.attrs?.cha ?? 10);
  const bard = state.hero?.cls === 'bard' ? 1.5 : 1;
  return Math.max(1, Math.round((PERFORM.base + level + cha) * performFactor(kind) * bard));
}
export const performedToday = (state, id, day = dayOf(state.time ?? 0)) => state.perform?.[id]?.day === day;
