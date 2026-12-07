// 村民的小委託：在田裡或攤位上的村民，請你把口信、一籃菜或一把工具帶給同一座聚落的另一個人。
// 內容由「種子＋村民＋第幾天」算，不存清單；一次仍只接一筆（state.quest）。
// 送到對方面前說話就由對方給謝禮，不必再回原處追會走動的村民；沒有新狀態。

import { hash01 } from './noise.js';
import { dayOf, minuteOfDay, TICKS_PER_DAY } from './rules.js';
import { shopkeeperOf } from './shopkeeper.js';
import { residentsOf, scheduleAt, workKindOf } from './villagers.js';

export const ERRAND = {
  dueDays: 1, // 期限（暫定）
  minReward: 4, // 謝禮（暫定）
  maxReward: 8,
  regard: 1,
};

const PLACES = { fields: '田裡', market: '攤位' };
const THINGS = ['一籃菜', '一句口信', '一把工具'];

// 這個村民現在是不是在田裡或攤位上工：時間落在上工那一段，而且他的工作場所是田或攤位
export function atWork(seed, s, v, time) {
  if (scheduleAt(minuteOfDay(time)).at !== 'work') return false;
  return workKindOf(seed, s, v) in PLACES;
}

// 這個村民現在會給的小委託；沒有其他村民可以當收件人時改用店主
export function offerFor(world, data, s, v, state) {
  const done = state.quests?.[s.id] ?? 0;
  const day = dayOf(state.time);
  const roll = hash01(world.seed, s.x0 + v.i, s.y0, 9600 + day * 5 + done);
  const others = residentsOf(world, data, s).filter((o) => o.id !== v.id);
  const shop = shopkeeperOf(world.seed, data, s);
  const pick = (list) => list[Math.min(list.length - 1, Math.floor(roll * list.length))];
  let target;
  if (others.length) {
    const o = pick(others);
    target = { id: `npc:${o.id}`, name: o.name };
  } else if (shop) target = { id: shop.id, name: shop.villager.name };
  if (!target) return null;
  const what = THINGS[Math.floor(hash01(world.seed, s.x0 + v.i, s.y0, 9620 + day) * THINGS.length)];
  const span = ERRAND.maxReward - ERRAND.minReward + 1;
  return {
    kind: 'errand',
    settle: s.id,
    settleName: s.name,
    giver: `npc:${v.id}`,
    giverName: v.name,
    giverAt: PLACES[workKindOf(world.seed, s, v)],
    target: target.id,
    targetName: target.name,
    what,
    due: state.time + ERRAND.dueDays * TICKS_PER_DAY,
    reward: ERRAND.minReward + Math.floor(hash01(world.seed, s.x0 + v.i, s.y0, 9630 + day) * span),
    regard: ERRAND.regard,
    done: false,
  };
}

// 冒險者旁邊那個在田裡或攤位上工、可以給委託的村民；沒有回 null
export function errandAccess(world, data, state) {
  const p = state.player;
  for (let dy = -1; dy <= 1; dy++)
    for (let dx = -1; dx <= 1; dx++) {
      if (!dx && !dy) continue;
      const npc = world.npcAt?.(p.x + dx, p.y + dy);
      if (!npc || npc.villager?.role === 'merchant') continue;
      if (!atWork(world.seed, npc.settle, npc.villager, state.time)) continue;
      const offer = offerFor(world, data, npc.settle, npc.villager, state);
      if (offer) return { npc, offer };
    }
  return null;
}
