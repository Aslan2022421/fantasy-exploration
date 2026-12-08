import { expect, test, vi } from 'vitest';
import { createPlayback, framesFrom } from './playback.js';

test('生物移動照走過的每一格各出一格畫面，出手時停一下；訊息播到哪一筆才顯示到哪一筆', () => {
  const records = [
    { id: 10, verb: 'engage', data: { foes: [{ id: 'a', x: 0, y: 0, hp: 15 }] } },
    {
      id: 11,
      verb: 'cmove',
      actor: 'a',
      data: {
        from: { x: 0, y: 0 },
        to: { x: 2, y: 0 },
        path: [
          { x: 1, y: 0 },
          { x: 2, y: 0 },
        ],
      },
    },
    { id: 12, verb: 'attack', actor: 'a', target: 'player', data: { hp: 12 } },
  ];
  const frames = framesFrom(records, {});
  const at = frames.map((f) => (f.creatures.a ? `${f.creatures.a.x},${f.creatures.a.y}` : '-'));
  expect(at).toEqual(['0,0', '1,0', '2,0', '2,0']); // 第一格是出場的位置，再來每走一格一格
  expect(frames.map((f) => f.upTo)).toEqual([11, 11, 11, 13]);
  expect(frames[3].ms).toBeGreaterThan(frames[1].ms);
});

test('同一筆紀錄裡所有生物一起走：畫面數等於走最遠那隻的格數，快的走完就在那一格出手', () => {
  const records = [
    { id: 10, verb: 'engage', data: { foes: [{ id: 'a', x: 0, y: 0, hp: 15 }] } },
    {
      id: 11,
      verb: 'cmove',
      actor: 'a',
      data: {
        from: { x: 0, y: 0 },
        to: { x: 3, y: 0 },
        path: [
          { x: 1, y: 0 },
          { x: 2, y: 0 },
          { x: 3, y: 0 },
        ],
      },
    },
    { id: 12, verb: 'cmove', actor: 'b', data: { from: { x: 0, y: 0 }, to: { x: 1, y: 0 } } },
    { id: 13, verb: 'attack', actor: 'b', target: 'player', data: { hp: 9 } },
  ];
  const frames = framesFrom(records, { a: { x: 0, y: 0, hp: 15 }, b: { x: 0, y: 0, hp: 15 } });
  // 走最遠的 a 走了 3 格：移動畫面 3 格，b 出手的那一格夾在 b 走完之後
  expect(frames.filter((f) => f.ms > 0)).toHaveLength(4); // 3 格移動＋1 格出手
  expect(frames.map((f) => `${f.creatures.a.x},${f.creatures.b.x}`)).toEqual([
    '0,0', // 出場那一格
    '1,1',
    '1,1',
    '2,1',
    '3,1',
  ]);
  // b 走完才出手：出手那一格 b 已經在 (1, 0)，a 還在前一格
  expect(frames[0].ms).toBe(0); // 出場那一格不用停
  expect(frames[1].ms).toBe(60);
  expect(frames[2].ms).toBe(80);
});

test('冒險者打倒的生物在那一格畫面消失', () => {
  const records = [{ id: 5, verb: 'attack', actor: 'player', target: 'a', data: { hp: 0 } }];
  const frames = framesFrom(records, { a: { x: 3, y: 3, hp: 4 } });
  expect(frames.at(-1).creatures.a).toMatchObject({ dead: true, hp: 0 });
});

test('播放中 skip()：畫面直接跳到結果，之後不再往下演', () => {
  vi.useFakeTimers();
  const records = [
    {
      id: 11,
      verb: 'cmove',
      actor: 'a',
      data: {
        from: { x: 0, y: 0 },
        to: { x: 3, y: 0 },
        path: [
          { x: 1, y: 0 },
          { x: 2, y: 0 },
          { x: 3, y: 0 },
        ],
      },
    },
  ];
  const shown = [];
  const game = { log: { all: () => records }, showCreatures: (c) => shown.push(c) };
  const redraw = vi.fn();
  const playback = createPlayback({ game, redraw, invalidate: () => {} });
  playback.play({ a: { x: 0, y: 0, hp: 15 } }, 0);
  expect(playback.busy).toBe(true); // 一叫就開始播
  vi.advanceTimersByTime(70);
  expect(playback.busy).toBe(true);
  expect(playback.upTo).toBe(11);
  expect(playback.skip()).toBe(true);
  expect(playback.busy).toBe(false);
  expect(playback.upTo).toBe(null);
  expect(shown.at(-1)).toBe(null); // 交回現在的狀態
  const painted = shown.length;
  vi.advanceTimersByTime(1000);
  expect(shown.length).toBe(painted);
  expect(redraw).toHaveBeenCalled();
  vi.useRealTimers();
});

test('同時走時訊息只往前播：先出手的那筆顯示了，後面的移動畫面不收回', () => {
  const records = [
    {
      id: 11,
      verb: 'cmove',
      actor: 'a',
      data: {
        path: [
          { x: 1, y: 0 },
          { x: 2, y: 0 },
          { x: 3, y: 0 },
        ],
      },
    },
    { id: 12, verb: 'cmove', actor: 'b', data: { to: { x: 1, y: 0 } } },
    { id: 13, verb: 'attack', actor: 'b', target: 'player', data: { hp: 9 } },
  ];
  const ups = framesFrom(records, { a: { x: 0, y: 0 }, b: { x: 0, y: 0 } }).map((f) => f.upTo);
  for (let i = 1; i < ups.length; i++) expect(ups[i]).toBeGreaterThanOrEqual(ups[i - 1]);
  expect(ups.at(-1)).toBe(14);
});
