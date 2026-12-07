// 休息 1 小時（生存，design/FREEBUFF.md 定稿第 7 題）：野外（不在聚落、據點）回 25% + 1%×生存等級，
// 聚落與據點裡照原本的 25%；生存 8 級每天可以休息兩次、16 級三次。從 fight.js 拆出來，讓那個檔留得下戰鬥。
// 回傳 { refused } 或要寫進紀錄的 { verb: 'rest', data }；不擲骰、不改狀態

import { effLevel, foodStage, hpCap } from './body.js';
import { dayOf, TICKS_PER_HOUR } from './rules.js';
import { medicineRest, restShare, restsPerDay } from './skill-effects.js';

export function planRest(world, state, hpMax) {
  if (state.combat) return { refused: 'combat' };
  const day = dayOf(state.time);
  const used = state.restDay === day ? (state.rests ?? 1) : 0; // 舊紀錄沒寫次數的當成一次
  const level = effLevel(state.food ?? 100, state.hero?.skills?.survival ?? 0);
  const medicine = effLevel(state.food ?? 100, state.hero?.skills?.medicine ?? 0);
  if (used >= restsPerDay(level)) return { refused: 'today' };
  const p = state.player;
  const wild = !(world.inSettleArea?.(p.x, p.y) || world.inNestArea?.(p.x, p.y));
  // 極餓時休息照樣過一小時，只是回不了生命（第二輪第 3 題的階段懲罰）
  const hungry = typeof state.food === 'number' && foodStage(state.food) === 'starving';
  const cap = hpCap(hpMax, state.wounds);
  const heal = hungry ? 0 : Math.ceil(hpMax * (restShare(level, wild) + medicineRest(medicine)));
  const hp = Math.min(cap, state.hp + heal);
  return {
    verb: 'rest',
    data: { heal: hp - state.hp, hp, day, rests: used + 1, wild, hungry, duration: TICKS_PER_HOUR },
  };
}
