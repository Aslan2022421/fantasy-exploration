import { expect, test } from 'vitest';
import { DOTS } from '../view/cell.js';
import { MAP_AREA } from '../view/screen.js';
import { createMoverWatch, NEAR } from './movers.js';

test('比對範圍蓋得到縮到最小時整個地圖區', () => {
  expect(NEAR).toBeGreaterThanOrEqual(Math.ceil(MAP_AREA.w / DOTS / 2));
  expect(NEAR).toBeGreaterThanOrEqual(Math.ceil(MAP_AREA.h / DOTS / 2));
});

test('動作前後比對：動了的丟快取，附近每一隻的左右移動交給朝向', () => {
  let pos = { a: { x: 5, y: 5 }, b: { x: 9, y: 9 } };
  const world = {
    creaturesNear: () => Object.entries(pos).map(([id, p]) => ({ id, cells: [p] })),
  };
  const got = { moves: null, cells: [] };
  const worldView = {
    face: (m) => {
      got.moves = m;
    },
    invalidateCells: (c) => got.cells.push(...c),
  };
  const watch = createMoverWatch(world, worldView, () => ({ x: 0, y: 0 }));
  watch(() => {
    pos = { a: { x: 4, y: 5 }, b: { x: 9, y: 9 } };
  });
  expect([...got.moves]).toEqual([
    ['a', -1],
    ['b', 0],
  ]);
  expect(got.cells).toEqual([
    { x: 5, y: 5 },
    { x: 4, y: 5 },
  ]);
});
