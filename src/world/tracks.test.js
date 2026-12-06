// 追蹤足跡（tracks.js）：查看地面寫出最近的幾群生物與方向
import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { direction, trackCount, tracksAt } from './tracks.js';

const species = DATA.speciesIndex.get('wolf');
const deer = DATA.speciesIndex.get('deer');

// 只借 herdsNear 與 liveMembers：兩群，狼比較近
const world = {
  herdsNear: () => [
    {
      herd: {
        id: 'w1',
        species,
        members: [
          { x: 3, y: 4 },
          { x: 3, y: 5 },
        ],
      },
      near: { x: 3, y: 4, d: 4 },
    },
    { herd: { id: 'd1', species: deer, members: [{ x: -8, y: 0 }] }, near: { x: -8, y: 0, d: 8 } },
    { herd: { id: 'w1', species, members: [{ x: 3, y: 4 }] }, near: { x: 3, y: 4, d: 4 } },
  ],
  liveMembers: (herd) => herd.members.map((_, i) => `${herd.id}#${i}`),
};

test('方向照八方位；1 級一筆、每 5 級多一筆，沒練不寫', () => {
  expect(direction(1, 0)).toBe('東');
  expect(direction(0, -1)).toBe('北');
  expect(direction(3, 4)).toBe('東南');
  expect(trackCount(0)).toBe(0);
  expect(trackCount(1)).toBe(1);
  expect(trackCount(5)).toBe(2);
  expect(trackCount(20)).toBe(5);
  expect(tracksAt(world, 0, 0, 0)).toBeNull();
});

test('離得最近的先寫、同一群只寫一次；每 5 級多寫一群', () => {
  const one = tracksAt(world, 0, 0, 1);
  expect(one.text).toBe('地上的足跡：往東南 4 格有狼（一群 2 隻）。');
  expect(one.count).toBe(1);
  const two = tracksAt(world, 0, 0, 5);
  expect(two.count).toBe(2);
  expect(two.text).toContain('往西 8 格有鹿（一群 1 隻）');
});
