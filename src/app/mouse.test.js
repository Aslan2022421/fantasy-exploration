import { expect, test } from 'vitest';
import { drawMapLabels, hoverLines, tooltipText } from './mouse.js';

const recorder = (calls) => ({
  routeLabel: (_ctx, _s, px, py, text) => calls.push({ px, py, text }),
  floatBox: (_ctx, _s, px, py, lines) => calls.push({ px, py, text: lines.map((l) => l.text).join('／') }),
});
const worldView = { screenOf: (_cam, x, y) => ({ vx: x, vy: y }) };

test('懸停提示只取查看結果的第一句', () => {
  expect(tooltipText('細草，泥土，平原。溫帶森林（溫和、普通），高度 132')).toBe('細草，泥土，平原');
  expect(tooltipText('你自己')).toBe('你自己');
});

test('地圖標籤：有路線時標步數，有懸停時在那格旁邊出提示框', () => {
  const calls = [];
  drawMapLabels({
    ctx: null,
    screen: { map: { x: 0, y: 24, w: 900 }, tile: 24 },
    panels: recorder(calls),
    worldView,
    cam: null,
    route: { steps: [1, 2, 3], reachable: true },
    target: { x: 2, y: 1 },
    tip: { cell: { x: 5, y: 5 }, text: '細草，泥土，平原。溫帶森林' },
  });
  expect(calls).toEqual([
    { px: 48, py: 48, text: '3 步' },
    { px: 120, py: 144, text: '細草，泥土，平原／溫帶森林' },
  ]);
});

test('懸停的正是路線終點：合成一個框', () => {
  const calls = [];
  drawMapLabels({
    ctx: null,
    screen: { map: { x: 0, y: 0, w: 900 }, tile: 24 },
    panels: recorder(calls),
    worldView,
    cam: null,
    route: { steps: new Array(18), reachable: true },
    target: { x: 2, y: 1 },
    tip: { cell: { x: 2, y: 1 }, text: '雪，山地。凍原' },
  });
  expect(calls.map((c) => c.text)).toEqual(['18 步｜雪，山地']);
});

test('懸停框：是什麼、聚落或據點的現況、生態與高度', () => {
  const texts = (lines) => lines.map((l) => l.text);
  expect(texts(hoverLines('細草，泥土，平原。溫帶森林，高度 3', false))).toEqual([
    '細草，泥土，平原',
    '溫帶森林，高度 3',
  ]);
  const village = '松鴉村。村莊，人口穩定，經濟貧窮。泥土，平原。草原，高度 2';
  expect(texts(hoverLines(village, true))).toEqual(['松鴉村', '村莊，人口穩定，經濟貧窮', '草原，高度 2']);
  expect(texts(hoverLines('你自己', false))).toEqual(['你自己']);
});

test('右鍵查看：完整結果一句一行浮在那格旁邊，步數併在最後一行，不另外標', () => {
  const calls = [];
  drawMapLabels({
    ctx: null,
    screen: { map: { x: 0, y: 0, w: 900 }, tile: 24 },
    panels: recorder(calls),
    worldView,
    cam: null,
    route: { steps: [1, 2], reachable: true },
    target: { x: 2, y: 1 },
    tip: null,
    look: { cell: { x: 2, y: 1 }, text: '狼（一群 4 隻）。攻擊 +3。草原，高度 2' },
  });
  expect(calls.map((c) => c.text)).toEqual(['狼（一群 4 隻）／攻擊 +3／草原，高度 2／2 步（空白鍵出發）']);
});
