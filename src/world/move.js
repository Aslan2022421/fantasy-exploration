// 移動：八個方向，擋住就留在原地；跟腳下差 3 層以上的落差也走不過去（climb.js）。
// 走一格的刻數照地形加成（涉水、穿越高草與蘆葦、上坡），運動每級少 3%（skill-effects.js）

import { DIRS as ROT_DIRS } from 'rot-js';
import { canStep } from './climb.js';
import { travelTicks } from './skill-effects.js';

// ROT.js 的八方向表依序是北、東北、東、東南、南、西南、西、西北
const NAMES = ['n', 'ne', 'e', 'se', 's', 'sw', 'w', 'nw'];
export const DIRS = Object.fromEntries(NAMES.map((name, i) => [name, ROT_DIRS[8][i]]));

// 這些覆蓋會拖慢腳步（矮草、苔蘚不算）
const SLOW_COVER = new Set(['tall-grass', 'mixed', 'reeds', 'deadwood']);

// world 要有 isPassable(x, y)；有 tierAt(x, y) 才看高低差
export function tryMove(world, pos, dir) {
  const d = DIRS[dir];
  if (!d) return pos;
  const next = { x: pos.x + d[0], y: pos.y + d[1] };
  return world.isPassable(next.x, next.y) && canStep(world, pos, next) ? next : pos;
}

// 從 from 走到 to 的基礎刻數（不含 ±10% 浮動）：地形加成乘上運動減少的比例
export function stepCost(world, from, to, base, level = 0) {
  const c = world.cell?.(to.x, to.y) ?? {};
  const water = !!c.water && !c.object?.bridge;
  const cover = !!c.cover && SLOW_COVER.has(c.cover.id);
  const uphill = !!world.tierAt && world.tierAt(to.x, to.y) > world.tierAt(from.x, from.y);
  return travelTicks(base, level, { water, cover, uphill });
}
