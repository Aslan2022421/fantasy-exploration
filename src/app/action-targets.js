// 選定的目標是什麼、怎麼走過去：這一格上的生物與村民當成一處目標，以及要畫的路線（actions.js 用）

import { DATA } from '../data/load.js';
import { distanceTo } from '../world/chase.js';
import { findPath, findPathNextTo } from '../world/path.js';

export function createTargets({ game, world, player }) {
  // 這格上的生物當成一處目標：{ id, x, y（那一隻的錨點）, cells, species（資料的 id）}，不是生物回傳 null
  function creatureSrc(cell) {
    const cr = cell && world.creatureAt(cell.x, cell.y);
    return cr
      ? { id: cr.id, x: cr.member.x, y: cr.member.y, cells: cr.cells, species: DATA.species[cr.species].id }
      : null;
  }

  // 這格上的村民：{ id, x, y, cells } 或 null
  function npcSrc(cell) {
    const v = cell && world.npcAt?.(cell.x, cell.y);
    return v ? { id: v.id, x: v.member.x, y: v.member.y, cells: v.cells } : null;
  }

  const inRange = (cr) => distanceTo(cr.cells, player()) <= game.hero.range;

  // 走到 target 旁邊的路線：{ steps, reachable }
  function routeNextTo(target) {
    const steps = findPathNextTo(world, player(), target);
    return { steps: steps ?? [], reachable: steps !== null };
  }

  // 要畫的路線：走路中顯示剩下的路，否則顯示目標怎麼走（能採的來源走到旁邊；礦坑貼著佔的任一格就算，跟 Q 一樣）
  function shownPath(examined, walking) {
    if (walking.length) return { steps: walking, reachable: true };
    if (!examined) return null;
    const cr = creatureSrc(examined) ?? npcSrc(examined);
    // 拿遠程武器、目標在射程內又看得到：站著就能射，不畫路線與步數（線會擋住視線），只標出目標
    if (cr && !cr.id.startsWith('npc:') && game.hero.ranged && game.fight.foe(cr.id) && inRange(cr)) return null;
    if (cr) return routeNextTo(cr);
    const door = game.doorAt(examined);
    if (door) return routeNextTo(door);
    const src = game.sourceAt(examined);
    if (src) return routeNextTo(src);
    const steps = findPath(world, player(), examined);
    return { steps, reachable: steps.length > 0 };
  }

  return { creatureSrc, npcSrc, inRange, shownPath };
}
