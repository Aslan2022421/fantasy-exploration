import { expect, test } from 'vitest';
import { drawMapLabels, hoverText, tooltipText } from './mouse.js';

const recorder = (calls) => ({
  routeLabel: (_ctx, _s, px, py, text) => calls.push({ px, py, text }),
  floatBox: (_ctx, _s, px, py, lines) => calls.push({ px, py, text: lines.map((l) => l.text).join('／') }),
});
const worldView = { screenOf: (_cam, x, y) => ({ vx: x, vy: y }) };

test('懸停提示只取查看結果的第一句', () => {
  expect(tooltipText('細草，泥土，平原。溫帶森林（溫和、普通），高度 132')).toBe('細草，泥土，平原');
  expect(tooltipText('你自己')).toBe('你自己');
});

test('地圖標籤：有路線時標步數，有懸停時在那格旁邊出一行提示', () => {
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
    { px: 120, py: 144, text: '細草，泥土，平原' },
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

test('懸停提示一行：是什麼；在聚落或據點裡接上現況', () => {
  expect(hoverText('細草，泥土，平原。溫帶森林，高度 3', false)).toBe('細草，泥土，平原');
  const village = '松鴉村。村莊，人口穩定，經濟貧窮。泥土，平原。草原，高度 2';
  expect(hoverText(village, true)).toBe('松鴉村｜村莊，人口穩定，經濟貧窮');
  expect(hoverText('你自己', false)).toBe('你自己');
});

test('右鍵查看：那格旁邊的小框只寫是什麼與幾步（完整說明在訊息欄），不另外標步數', () => {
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
  expect(calls.map((c) => c.text)).toEqual(['狼（一群 4 隻）／2 步（空白鍵出發）']);
});
