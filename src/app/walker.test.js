import { expect, test, vi } from 'vitest';
import { createWalker } from './walker.js';

// 假的遊戲：冒險者在一條線上走，move 照方向改位置
function setup() {
  const pos = { x: 0, y: 0 };
  const moves = [];
  const game = {
    state: { combat: null },
    plan: () => ({ id: 1 }),
    blocked: () => {},
    move: (dir) => {
      const d = { e: [1, 0], w: [-1, 0], n: [0, -1], s: [0, 1] }[dir] ?? [0, 0];
      pos.x += d[0];
      pos.y += d[1];
      moves.push({ ...pos });
      return { verb: 'move' };
    },
  };
  const walker = createWalker({
    game,
    turns: { playersTurn: true },
    act: (fn) => fn(),
    note: (fn) => fn(),
    busy: () => false,
    player: () => pos,
    redraw: () => {},
  });
  return { walker, moves, pos };
}

test('目標會移動時，每一步前照牠現在的位置重算路線，走到牠現在的旁邊', () => {
  vi.useFakeTimers();
  const { walker, moves, pos } = setup();
  let target = { x: 4, y: 0 };
  const route = (to) => {
    const out = [];
    for (let x = pos.x + 1; x < to.x; x++) out.push({ x, y: 0 });
    return out; // 走到 to 的左邊一格
  };
  let arrived = false;
  walker.walk(
    route(target),
    target,
    () => (arrived = true),
    () => route(target),
  );
  vi.advanceTimersByTime(80); // 走一步之後目標往東跑了 3 格
  target = { x: 7, y: 0 };
  vi.advanceTimersByTime(1000);
  expect(arrived).toBe(true);
  expect(moves.at(-1)).toEqual({ x: 6, y: 0 }); // 停在牠現在的旁邊，不是舊位置 (4, 0) 的旁邊
  vi.useRealTimers();
});

test('目標不見了就停下，不做走到之後的事', () => {
  vi.useFakeTimers();
  const { walker } = setup();
  let gone = false;
  let arrived = false;
  walker.walk(
    [
      { x: 1, y: 0 },
      { x: 2, y: 0 },
    ],
    { x: 3, y: 0 },
    () => (arrived = true),
    () => (gone ? null : [{ x: 1, y: 0 }]),
  );
  gone = true;
  vi.advanceTimersByTime(1000);
  expect(arrived).toBe(false);
  expect(walker.steps).toEqual([]);
  vi.useRealTimers();
});
