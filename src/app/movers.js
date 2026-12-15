// 平常遊蕩的生物與走動的村民（照時間算位置，不寫紀錄）、戰鬥中的生物：動作前後比一比附近誰換了位置，
// 丟掉那些格子的畫面快取

import { DOTS } from '../view/cell.js';
import { MAP_AREA } from '../view/screen.js';

// 比對的範圍（格）：縮到最小（一格一個字元表大小）時地圖區半邊看得到的格數，多留一格
export const NEAR = Math.ceil(Math.max(MAP_AREA.w, MAP_AREA.h) / DOTS / 2) + 1;

// 回傳 watch(fn)：做 fn，前後比對附近誰動了；player() 是冒險者現在的位置
export function createMoverWatch(world, worldView, player) {
  const movers = (p) => [...world.creaturesNear(p.x, p.y, NEAR), ...(world.npcsNear?.(p.x, p.y, NEAR) ?? [])];
  return function watch(fn) {
    const before = new Map(movers(player()).map((c) => [c.id, c.cells]));
    const r = fn();
    const cells = [];
    for (const c of movers(player())) {
      const old = before.get(c.id);
      if (old && old[0].x === c.cells[0].x && old[0].y === c.cells[0].y) continue;
      cells.push(...(old ?? []), ...c.cells);
    }
    if (cells.length) worldView.invalidateCells(cells);
    return r;
  };
}
