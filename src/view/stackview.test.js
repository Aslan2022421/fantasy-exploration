import { expect, test } from 'vitest';
import { DOTS as D } from './cell.js';
import { groundHeight, LERP, liftUp, shiftUp } from './perspective.js';
import { createStackView } from './stackview.js';

// 40×40 的小世界，全是第 1 層，y 20～24 是第 4 層的台地
const N = 40;
const tiers = Array.from({ length: N }, () => new Array(N).fill(1));
for (let y = 20; y <= 24; y++) for (let x = 0; x < N; x++) tiers[y][x] = 4;
const world = {
  width: N,
  height: N,
  inside: (x, y) => x >= 0 && y >= 0 && x < N && y < N,
  tierAt: (x, y) => tiers[y]?.[x] ?? 0,
  objectAt: () => -1,
};
const drawn = [];
let layers = 0;
const mapView = {
  fill() {},
  clipped: (fn) => fn(),
  tile: () => 16,
  layer() {
    layers++;
    return { tile: 16, drawShifted() {} };
  },
  blit: (_layer, gx, gy) => drawn.push({ blit: true, gx, gy }),
  line: (x1, y1, x2, y2, color, _w, dash, offset) => drawn.push({ line: true, x1, y1, x2, y2, color, dash, offset }),
  drawShifted: (_vx, _vy, px, py, ch, _fg, bg, _w, _h, flip) => drawn.push({ px, py, ch, bg, flip }),
};
const look = { ground: () => ({ glyph: '.', fg: '#ffffff', bg: '#000000' }), object: () => null, slope: () => null };
let clock = 0;
const view = createStackView(mapView, world, [], look, { now: () => clock });
const screen = { cols: 20, rows: 20 };
const draw = (cam, player, route = null) => {
  drawn.length = 0;
  return view.draw(screen, cam, { player, route });
};

test('路線是線：從冒險者連到每一步，跟著地面高度錯開，爬上台地那段比較亮', () => {
  // 從平地往南走上台地（y 20～24），走 12 步
  const steps = Array.from({ length: 12 }, (_, i) => ({ x: 10, y: 11 + i }));
  draw({ x: 0, y: 0 }, { x: 10, y: 10 }, { steps, reachable: true });
  const lines = drawn.filter((d) => d.line);
  expect(lines).toHaveLength(12);
  expect(drawn.some((d) => d.ch === '•')).toBe(false);
  // 高度取前後幾格的平均：踏上台地那格（y 20）畫在平地與台地頂面之間，線一段一段慢慢往上錯開，不會突然折上去
  const at20 = lines[9]; // 第 10 段的終點是 y 20
  const flat = 20 * D + shiftUp(groundHeight(1)).oy + D / 2;
  const top = 20 * D + shiftUp(groundHeight(4)).oy + D / 2;
  expect(at20.y2).toBeLessThan(flat);
  expect(at20.y2).toBeGreaterThan(top);
  expect(lines[11].color).not.toBe(lines[0].color);
  expect(lines.every((l) => l.dash?.length === 2)).toBe(true); // 虛線
  expect(lines[1].offset).toBeGreaterThan(lines[0].offset); // 花紋接續上一段
});

test('斜坡上貼地的物件（矮叢、樹樁）畫在斜坡多疊的那層之後，不會被它的底色蓋掉', () => {
  const calls = [];
  const flatWorld = { ...world, tierAt: () => 1, objectAt: (x, y) => (x === 5 && y === 5 ? 0 : -1) };
  let chunk = 0; // 第幾個分塊（第一個是左上那塊，(5, 5) 在裡面）
  const mv = {
    ...mapView,
    layer: () => {
      const id = chunk++;
      return { tile: 16, drawShifted: (gx, gy, _ox, _oy, ch, _fg, bg) => id === 0 && calls.push({ gx, gy, ch, bg }) };
    },
  };
  const lk = {
    ground: () => ({ glyph: '.', fg: '#ffffff', bg: '#000000' }),
    object: () => ({ glyph: 'φ', fg: '#888888', isTrunk: false }),
    slope: (x, y) => (x === 5 && y === 5 ? { gx: 1 } : null),
  };
  const v = createStackView(mv, flatWorld, [{ height: 1, trunk: false }], lk, { now: () => 0 });
  v.draw(screen, { x: 0, y: 0 }, { player: { x: 1, y: 1 } });
  const here = calls.filter((c) => c.gx === 5 && c.gy === 5);
  expect(here.at(-1).ch).toBe('φ');
  expect(here.filter((c) => c.bg).length).toBe(2); // 斜坡兩層地面都在物件之前
});

test('山峰剪影：以山峰那格為底邊中央的三角形，頂點 ▲、兩條稜線 / \\，塗滿底色、畫在最後', () => {
  const calls = [];
  let chunk = 0;
  const mv = {
    ...mapView,
    layer: () => {
      const id = chunk++;
      return {
        tile: 16,
        drawShifted: (gx, gy, _ox, oy, ch, _fg, bg) => id === 0 && calls.push({ gx, gy, oy, ch, bg }),
      };
    },
  };
  const pk = { rows: 3, west: '#555555', east: '#aaaaaa', edge: '#ffffff', bg: '#222222' };
  const lk = { ...look, peak: (x, y) => (x === 8 && y === 8 ? pk : null) };
  const v = createStackView(mv, { ...world, tierAt: () => 1 }, [], lk, { now: () => 0 });
  v.draw(screen, { x: 0, y: 0 }, { player: { x: 1, y: 1 } });
  const stamp = calls.filter((c) => c.bg === pk.bg);
  expect(stamp).toHaveLength(9); // 1＋3＋5
  expect(stamp.filter((c) => c.ch === '▲')).toHaveLength(1);
  expect(stamp.map((c) => c.gx).sort((a, b) => a - b)).toEqual([6, 7, 7, 8, 8, 8, 9, 9, 10]);
  expect(calls.indexOf(stamp[0])).toBeGreaterThan(calls.findIndex((c) => c.gx === 8 && c.gy === 9)); // 畫在地形之後
});

test('樹往上每層錯得比地形多：預設大小（一格 24 像素、一點 2 像素）離地 4 層往上 32 像素', () => {
  expect(-liftUp(4).oy * 2).toBe(32);
  expect(-liftUp(4).oy).toBeGreaterThan(-shiftUp(4).oy);
});

test('相機置中：冒險者那格地面錯開後的中心剛好落在地圖區正中間，世界邊緣也一樣', () => {
  const scr = { tile: 16, map: { w: 320, h: 320 } };
  for (const p of [
    { x: 10, y: 22 },
    { x: 0, y: 0 },
  ]) {
    const f = view.focus(scr, p);
    const s = shiftUp(groundHeight(tiers[p.y][p.x]));
    expect((p.x - f.x) * D + s.ox + D / 2).toBeCloseTo((320 / 16 / 2) * D);
    expect((p.y - f.y) * D + s.oy + D / 2).toBeCloseTo((320 / 16 / 2) * D);
  }
  expect(view.focus(scr, { x: 0, y: 0 }).x).toBeLessThan(0); // 可以捲出世界
});

test('分塊只畫一次：相機沒動時再畫，不再重畫分塊，只貼圖', () => {
  draw({ x: 0, y: 0 }, { x: 10, y: 10 });
  const first = layers;
  expect(first).toBeGreaterThan(0);
  draw({ x: 0, y: 0 }, { x: 10, y: 10 });
  expect(layers).toBe(first);
  expect(drawn.some((d) => d.blit)).toBe(true);
});

test('冒險者疊兩層：最底層在腳下地面上，往上照地形的間距、只畫字', () => {
  draw({ x: 0, y: 0 }, { x: 10, y: 22 });
  const p = drawn.filter((d) => d.ch === 'hero');
  // 最底層在腳下地面上，往上照地形的間距
  const at = (h) => ({ px: 10 * D + shiftUp(h).ox, py: 22 * D + shiftUp(h).oy });
  expect(p.map((d) => ({ px: d.px, py: d.py }))).toEqual([at(groundHeight(4)), at(groundHeight(4) + 1)]);
  expect(shiftUp(3).ox).toBeGreaterThan(0); // 往右
  expect(shiftUp(3).oy).toBeLessThan(0); // 往上
  expect(p.every((d) => d.bg === null)).toBe(true);
});

test('點畫面上看到台地頂面的那一點，選到台地那格；平地點哪格就是哪格', () => {
  draw({ x: 0, y: 0 }, { x: 10, y: 10 });
  const s4 = shiftUp(groundHeight(4)); // 台地 (5, 20) 的頂面畫在這裡
  expect(view.cellAt({ x: 0, y: 0 }, 0, 0, 5 * D + s4.ox + 1, 20 * D + s4.oy + 1)).toEqual({ x: 5, y: 20 });
  const s1 = shiftUp(groundHeight(1));
  expect(view.cellAt({ x: 0, y: 0 }, 0, 0, 5 * D + s1.ox + D / 2, 5 * D + s1.oy + D / 2)).toEqual({ x: 5, y: 5 });
});

test('相機平滑緩衝：目標一變先走一段，還沒到位回傳 true，大約半秒內到位', () => {
  draw({ x: 0, y: 0 }, { x: 10, y: 10 });
  clock += 16;
  expect(draw({ x: 1, y: 0 }, { x: 11, y: 10 })).toBe(true);
  let frames = 1;
  while (draw({ x: 1, y: 0 }, { x: 11, y: 10 }) && frames < 100) {
    clock += 16;
    frames++;
  }
  expect(frames * 16).toBeLessThan(LERP.tau * 8);
});

test('冒險者往左走就左右翻過來畫，往右走翻回來，上下走不變', () => {
  const facing = () => drawn.filter((d) => d.ch === 'hero').every((d) => d.flip);
  draw({ x: 0, y: 0 }, { x: 9, y: 10 });
  draw({ x: 0, y: 0 }, { x: 10, y: 10 }); // 先往右走一步
  expect(facing()).toBe(false);
  draw({ x: 0, y: 0 }, { x: 9, y: 10 });
  expect(facing()).toBe(true);
  draw({ x: 0, y: 0 }, { x: 9, y: 11 });
  expect(facing()).toBe(true);
  draw({ x: 0, y: 0 }, { x: 10, y: 11 });
  expect(facing()).toBe(false);
});
