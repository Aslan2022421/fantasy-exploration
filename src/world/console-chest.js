// 測試控制台放的寶箱：狀態裡記成 { 「x,y」: { x, y, got, item, opened } }。
// 世界層沒有這個物件，這裡把它畫成據點寶箱的樣子（開了換成開著的），並提供「當成一處來源」的形狀給採集用

import { touches } from './gather.js';

export const chestKey = (x, y) => `${x},${y}`;
export const OPEN_TICKS = 36; // 打開寶箱的刻數，照據點寶箱的量級

// 這格是不是還沒開的控制台寶箱：回傳跟據點寶箱一樣的形狀 { x, y, console: 鍵, cells } 或 null
export function consoleChestAt(state, x, y) {
  const c = state.chests?.[chestKey(x, y)];
  if (!c || c.opened) return null;
  return { x, y, console: chestKey(x, y), cells: [{ x, y }] };
}

// 打開控制台寶箱：內容是放的時候就抽好的，這裡只寫成紀錄（花一點時間，跟據點寶箱一樣）
export function planOpenChest(state, src) {
  const c = state.chests[src.console];
  return {
    verb: 'openchest',
    target: { x: src.x, y: src.y },
    data: { key: src.console, x: src.x, y: src.y, got: c.got, item: c.item, duration: OPEN_TICKS },
  };
}

// 採集時遇到寶箱（game.js 用）：戰鬥中、沒貼著回 null；控制台的寶箱寫一筆 openchest，據點寶箱照原本的流程
// env：{ cause, record(entry), openNest() }
export function openChest(chest, state, env) {
  if (state.combat || !touches(chest, state.player)) return null;
  if (!chest.console) return env.openNest();
  return env.record({ ...planOpenChest(state, chest), cause: env.cause });
}

// 世界疊上控制台的寶箱：這一格的物件換成寶箱（開了換成開著的），其他照原來的世界
export function withConsoleChests(world, data, getChests) {
  const CHEST = data.objectIndex.get('nest-chest');
  const OPEN = data.objectIndex.get('nest-chest-open');
  if (CHEST == null || OPEN == null) return world;
  const here = (x, y) => {
    const c = getChests?.()?.[chestKey(x, y)];
    return c ? (c.opened ? OPEN : CHEST) : null;
  };
  return {
    ...world,
    objectAt(x, y) {
      const o = here(x, y);
      return o ?? world.objectAt(x, y);
    },
    cell(x, y) {
      const c = world.cell(x, y);
      const o = here(x, y);
      return c && o != null ? { ...c, object: data.objects[o] } : c;
    },
  };
}
