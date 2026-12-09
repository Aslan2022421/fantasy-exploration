// 遊戲狀態的格式與「一筆紀錄怎麼改狀態」（apply）。狀態只由「種子＋紀錄」決定，這裡不擲骰，只照紀錄套

import { z } from 'zod';
import { FOOD_START, tick } from './body.js';
import { applyConsole } from './console-apply.js';
import { applyCraft } from './craft-apply.js';
import { applyLoot } from './drops.js';
import { applyFight } from './fight.js';
import { freshRun } from './gait.js';
import { applyGather } from './gather.js';
import { applyXp, emptyGrowth } from './growth.js';
import { applyNest } from './nest-apply.js';
import { applyQuest } from './quest.js';
import { applyRegard } from './regard.js';
import { addWear } from './wear.js';

const Counts = z.record(z.string(), z.number());
export const StateSchema = z.object({
  player: z.object({ x: z.number(), y: z.number() }),
  time: z.number(), // 刻
  bag: Counts, // 背包：材料 → 幾個
  stock: Counts, // 現存數量（算上限用）：採到的都算，之後消耗了才扣
  money: z.number(), // 錢幣（聚落經濟）
  regard: z.record(z.string(), z.number()), // 好感度：聚落 id → −5～10（regard.js）
  haggle: z.record(z.string(), z.object({}).passthrough()), // 今天談價的次數與折扣：聚落 id → { day, n, off }
  perform: z.record(z.string(), z.object({}).passthrough()), // 今天表演過的聚落：聚落 id → { day }
  quest: z.object({}).passthrough().nullable(), // 現在這一筆委託（quest.js）；沒有是 null
  quests: z.record(z.string(), z.number()), // 各店完成過幾筆（下一筆委託照這個換）
  cells: z.record(z.string(), z.object({}).passthrough()), // 採過的格子（changes.js）
  seen: z.record(z.string(), z.number()), // 見過的物種 → 第一次見到是哪一筆紀錄
  know: z.record(z.string(), z.object({}).passthrough()), // 看透的物種（observe）：{ lore 看得懂數字, judge 強弱 }
  hero: z.object({}).passthrough().nullable(), // 冒險者的 sheet（hero.js）
  hp: z.number(),
  food: z.number(), // 飽食度 0～100（body.js）
  wounds: z.array(z.object({ sev: z.number(), part: z.string() })), // 傷勢：壓低生命上限，包紮會好
  creatures: z.record(z.string(), z.object({}).passthrough()), // 動過的生物（creatures.js）
  combat: z.object({}).passthrough().nullable(), // 戰鬥中（fight.js）
  restDay: z.number(), // 哪一天休息過
  prayDay: z.number(), // 哪一天祈禱過（信仰，每天一次）
  rests: z.number(), // 那一天休息過幾次（生存 8 級兩次、16 級三次）
  nests: z.record(z.string(), z.object({}).passthrough()), // 動過的據點（nest-overlay.js）
  doors: z.record(z.string(), z.object({}).passthrough()), // 開過的門與機關（doors.js）：{ open, sprung }
  settles: z.record(z.string(), z.object({}).passthrough()), // 動過的聚落（settle-overlay.js）
  // 測試控制台生成的東西：不屬於任何一群的生物（不會遊蕩、倒下後不重生）與放下的寶箱（console-chest.js）
  spawned: z.record(z.string(), z.object({}).passthrough()),
  chests: z.record(z.string(), z.object({}).passthrough()),
  // 成長（growth.js）：total 累積的經驗（決定等級）、spent 花掉的、firsts「第一次」的記號（採集記次數）
  growth: z.object({ total: z.number(), spent: z.number(), firsts: Counts }),
  // 步態（gait.js）：冒險者選的步態（G 鍵換）與跑步的狀態（連續幾格、體力、累了沒）
  gait: z.string().default('walk'),
  run: z.object({}).passthrough().default(freshRun),
});
export const emptyState = () => ({
  player: { x: 0, y: 0 },
  time: 0,
  bag: {},
  stock: {},
  money: 0,
  regard: {},
  haggle: {},
  perform: {},
  quest: null,
  quests: {},
  cells: {},
  seen: {},
  know: {},
  hero: null,
  hp: 0,
  food: 0,
  wounds: [],
  creatures: {},
  combat: null,
  restDay: -1,
  prayDay: -1,
  rests: 0,
  nests: {},
  doors: {},
  settles: {},
  spawned: {},
  chests: {},
  growth: emptyGrowth(),
  gait: 'walk',
  run: freshRun(),
});

// 一筆紀錄對狀態的影響；沒列到的動作（查看、決定路線、被擋住）不改變狀態。
// 套完之後照時間往前走一步（body.js 的 tick：飽食、餓、傷勢的上限）
export function apply(state, rec) {
  return tick(step(state, rec), state);
}

function step(state, rec) {
  switch (rec.verb) {
    case 'start':
      return {
        ...state,
        player: { ...rec.data.at },
        time: rec.time,
        hero: rec.data.hero,
        hp: rec.data.hp,
        food: FOOD_START,
      };
    case 'move': {
      // 跑步的狀態與戰鬥中欠生物的動作數（零頭）照紀錄
      const d = rec.data;
      const combat = state.combat && d.owed !== undefined ? { ...state.combat, owed: d.owed } : state.combat;
      return { ...state, player: { ...d.to }, time: rec.time + d.duration, run: d.run ?? state.run, combat };
    }
    case 'gait':
      return { ...state, gait: rec.data.gait };
    case 'gather':
      return { ...applyGather(state, rec.data), time: rec.time + rec.data.duration };
    case 'spot':
      return { ...state, seen: { ...state.seen, [rec.data.species]: rec.id } };
    case 'equip': {
      // 換裝備：紀錄裡寫好換完的裝備欄與背包（耐久跟著那一件走；舊紀錄沒有就照舊）
      const d = rec.data;
      const hero = { ...state.hero, gear: d.gear, items: d.items };
      if (d.wear) Object.assign(hero, { wear: d.wear, itemWear: d.itemWear });
      return { ...state, hero, time: rec.time + d.duration };
    }
    case 'trade': {
      const d = rec.data;
      if (d.refused) return state;
      const next = { ...state, money: d.money };
      if (d.bag) next.bag = d.bag;
      if (d.stock) next.stock = d.stock;
      if (d.items) next.hero = { ...state.hero, items: d.items, itemWear: d.itemWear };
      return next;
    }
    // 談價（regard.js）：今天談成的次數與折扣（不動好感度）；表演：拿錢、好感度、花半小時
    case 'haggle': {
      const d = rec.data;
      return { ...state, haggle: { ...state.haggle, [d.settle]: { day: d.day, n: d.n, off: d.off } } };
    }
    case 'perform': {
      const d = rec.data;
      return {
        ...state,
        money: d.money,
        regard: d.regard,
        perform: { ...state.perform, [d.settle]: { day: d.day } },
        time: rec.time + d.duration,
      };
    }
    // 成長（growth.js）：拿到經驗、升級（生命跟著加）、花經驗升技能或屬性
    case 'xp':
      return { ...state, growth: applyXp(state.growth, rec.data.gains) };
    case 'levelup':
      return { ...state, hero: { ...state.hero, level: rec.data.level }, hp: state.hp + rec.data.hp };
    case 'untrain':
      return {
        ...state,
        hero: { ...state.hero, xpIn: rec.data.xpIn },
        growth: { ...state.growth, spent: state.growth.spent - rec.data.refund },
      };
    case 'unlock': {
      const d = rec.data;
      return { ...state, doors: d.doors, hp: d.hp, time: rec.time + d.duration };
    }
    case 'train':
      return {
        ...state,
        hero: { ...state.hero, attrs: rec.data.attrs, skills: rec.data.skills, xpIn: rec.data.xpIn },
        growth: { ...state.growth, spent: state.growth.spent + rec.data.cost },
        hp: rec.data.hp ?? state.hp,
      };
    default: {
      const next =
        applyConsole(state, rec) ??
        applyRegard(state, rec) ??
        applyCraft(state, rec) ??
        applyQuest(state, rec) ??
        applyLoot(state, rec) ??
        applyFight(state, rec) ??
        applyNest(state, rec) ??
        state;
      // 出手、挨打磨到的裝備（wear.js）
      return rec.data?.wear ? addWear(next, rec.data.wear) : next;
    }
  }
}
