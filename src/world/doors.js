// 盜竊的門鎖與陷阱（design/FREEBUFF.md 第 6 題）：墓室的石門上鎖，Q 撬開（盜竊對難度 16）；
// 撬不開會觸發門上的機關受傷，機關只射一次。開過的門記在狀態的 doors，走路與尋路都照它擋不擋。
// 目前只有墓地墓室那種石門（據點圖樣裡的 stone-door）上鎖，聚落裡的石門照舊走得過去。數字都是暫定。

import { effLevel } from './body.js';
import { heroStats } from './hero.js';
import { checkChance, TICKS_PER_HOUR } from './rules.js';

export const DOOR = {
  dc: 16,
  ticks: TICKS_PER_HOUR / 60, // 撬一次一分鐘
  trapDice: [1, 6],
  trapBonus: 2,
};

export const doorKey = (x, y) => `${x},${y}`;
export const doorOpen = (state, key) => !!state.doors?.[key]?.open;

// 這格是不是據點裡的石門：{ x, y, nest, key } 或 null（聚落的石門不算）
export function cryptDoor(world, data, x, y) {
  const at = world.nestAt?.(x, y);
  if (!at?.inside) return null;
  const o = world.objectAt?.(x, y);
  if (data.objects[o]?.id !== 'stone-door') return null;
  return { x, y, nest: at.nest.id, key: doorKey(x, y) };
}

// 撬鎖：回傳 { refused } 或要寫進紀錄的 data。撬開門就開；第一次撬不開時機關射一支箭（1d6+2）
export function planUnlock(world, data, state, x, y, rng) {
  if (state.combat) return { refused: 'busy' };
  const door = cryptDoor(world, data, x, y);
  if (!door) return { refused: 'nodoor' };
  const p = state.player;
  if (Math.max(Math.abs(x - p.x), Math.abs(y - p.y)) > 1) return { refused: 'range' };
  if (doorOpen(state, door.key)) return { refused: 'open' };
  const before = state.doors?.[door.key] ?? {};
  const skill = effLevel(state.food, state.hero.skills.thievery ?? 0);
  const mods = heroStats(data, state.hero).mods;
  const chance = checkChance(50, 3, skill, Math.max(mods.dex, mods.int), DOOR.dc);
  const roll = Math.round(rng.getUniform() * 100);
  const ok = roll < chance;
  const trap = !ok && !before.sprung ? rng.getUniformInt(DOOR.trapDice[0], DOOR.trapDice[1]) + DOOR.trapBonus : 0;
  return {
    x,
    y,
    nest: door.nest,
    chance,
    roll,
    ok,
    trap,
    hp: Math.max(1, state.hp - trap),
    doors: { ...state.doors, [door.key]: { open: ok, sprung: !!(before.sprung || trap) } },
    duration: DOOR.ticks,
  };
}

// game.js 用：doorAt 只回報還沒開的門（Q 才有事做），unlock 寫一筆 unlock 紀錄
export function createDoors({ world, data, state, record, dice, after }) {
  return {
    doorAt(at) {
      const door = cryptDoor(world, data, at.x, at.y);
      return door && !doorOpen(state(), door.key) ? door : null;
    },
    unlock(at, cause = null) {
      const plan = planUnlock(world, data, state(), at.x, at.y, dice());
      if (plan.refused) return plan;
      return after(record({ verb: 'unlock', target: { x: at.x, y: at.y }, data: plan, cause }));
    },
  };
}
