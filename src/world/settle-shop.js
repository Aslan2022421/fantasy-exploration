// 店（雜貨鋪）：每座聚落一間，先找靠中心的空位，放不下再往外找；店主站在桌子（櫃檯）旁邊。
// buildSettlement 給 place（放一棟建築）與 grid；回傳 [{ cells, keeper }]，放不下回空陣列

import { BUILDINGS } from './settle-buildings.js';
import { walkable } from './settle-codes.js';

const STEPS4 = [
  [1, 0],
  [-1, 0],
  [0, 1],
  [0, -1],
];

// 櫃檯後面：桌子旁邊能站的那一格；桌子四周都堵住就回 null（改用門內的站位）
function counterSpot(grid, cells) {
  for (const t of cells.filter((c) => grid[c.j][c.i] === 'table'))
    for (const [di, dj] of STEPS4) {
      const c = { i: t.i + di, j: t.j + dj };
      if (cells.some((x) => x.i === c.i && x.j === c.j) && walkable(grid[c.j][c.i])) return c;
    }
  return null;
}

export function placeShop(place, grid) {
  for (const [salt, near] of [
    [900, true],
    [901, false],
  ]) {
    const h = place(BUILDINGS.shop, salt, near);
    const keeper = h && (counterSpot(grid, h.cells) ?? h.spot);
    if (keeper) return [{ cells: h.cells, keeper }];
  }
  return [];
}
