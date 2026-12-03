// 生物的戰鬥數字：用階段 4 的數值塊（data/blocks.js，Dungeon World 的建怪問答）換算（v0.1.7，雛形 tools/proto-combat.mjs 量過）。
// 生命＝數值塊生命 ×3；命中看傷害骰；閃避看體型（越大越好打中）；護甲 AV＝數值塊護甲 ×2；
// 破甲 PV＝基本 4＋正的傷害加值＋穿刺；每穿透一次擲一次傷害骰，弱小（負的傷害加值）每次少幾點、最少 1。
// 速度每種生物自己寫（資料的 moveTicks：走一格幾刻），只管走路；攻擊一律 ATTACK_TICKS 刻

import { buildBlock } from '../data/blocks.js';
import { diceText } from './rules.js';

const ACC_BY_DIE = { 4: 14, 6: 17, 8: 20, 10: 23, 12: 26 };
const EV_BY_SIZE = { tiny: 18, small: 14, human: 10, large: 7, huge: 5 };
const HP_PER_BLOCK = 3;
const BASE_PV = 4;
export const ATTACK_TICKS = 9; // 生物攻擊一次幾刻

export function foeStats(sp, env = {}) {
  const b = buildBlock(sp.answers, env);
  return {
    hp: b.hp * HP_PER_BLOCK,
    acc: ACC_BY_DIE[b.die],
    ev: EV_BY_SIZE[sp.answers.size],
    av: b.armor * 2,
    pv: BASE_PV + Math.max(0, b.bonus) + (b.piercing ?? 0),
    dice: [1, b.die],
    bonus: Math.min(0, b.bonus),
    moveTicks: sp.moveTicks,
    attackTicks: ATTACK_TICKS,
  };
}

// 再生：受傷後每 every 刻回 amount 生命，回到滿為止；hp 是上次受傷後剩的、hurtAt 是那一刻。
// 用時間算，不另外寫紀錄（遊戲還沒有火焰傷害，「受火那段停止」先不判定）
export function regenHp(sp, max, hp, hurtAt, time) {
  const regen = sp.traits?.find((t) => t.id === 'regenerate');
  if (hp == null || !regen || hurtAt == null || hp <= 0) return hp;
  const ticks = Math.max(0, time - hurtAt);
  return Math.min(max, hp + Math.floor(ticks / regen.every) * regen.amount);
}

// 右鍵查看用：「命中 20，閃避 7，護甲 2，破甲 4，傷害 1d8，走一格 6 刻」
export function foeText(stats) {
  return `命中 ${stats.acc}，閃避 ${stats.ev}，護甲 ${stats.av}，破甲 ${stats.pv}，傷害 ${diceText(stats.dice, stats.bonus)}，走一格 ${stats.moveTicks} 刻`;
}
