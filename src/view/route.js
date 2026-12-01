// 路線：從冒險者連到每一步中心的虛線，跟著地面高度錯開，越高越亮。
// 每一點的高度取前後幾格的平均：爬坡時線慢慢升上去，從高山下來時落差攤成一段長斜坡，不會在岩壁那裡突然折下去
// （代價是線跟格子差幾個像素）

import { DOTS } from './cell.js';
import { COLORS } from './colors.js';
import { groundHeight } from './perspective.js';
import { dimColor } from './shades.js';

// 亮度隨高度、線寬、虛線的 [畫, 空]（字元的點）、高度取前後幾格平均
export const PATH_LIGHT = { base: 0.75, perLayer: 0.025, max: 1.2, width: 2.25, dash: [4.5, 4.5], smooth: 5 };

// placeOf(x, y, h)：世界格 (x, y) 在高度 h 時畫在地圖區哪裡（字元像素，左上角）
export function drawRoute(mapView, world, placeOf, route, player) {
  if (!route?.steps.length) return;
  const cells = [player, ...route.steps];
  const raw = cells.map((c) => groundHeight(world.tierAt(c.x, c.y)));
  const r = PATH_LIGHT.smooth;
  const pts = cells.map((c, i) => {
    const near = raw.slice(Math.max(0, i - r), i + r + 1);
    const h = near.reduce((a, v) => a + v, 0) / near.length;
    // 地面的錯開量每層落在整點上（往右每兩層才 1 點），平均出來的小數高度在上下兩個整層之間內插，線才平順
    const lo = placeOf(c.x, c.y, Math.floor(h));
    const hi = placeOf(c.x, c.y, Math.ceil(h));
    const t = h - Math.floor(h);
    const px = lo.px + (hi.px - lo.px) * t;
    const py = lo.py + (hi.py - lo.py) * t;
    return { x: px + DOTS / 2, y: py + DOTS / 2, h };
  });
  let walked = 0;
  for (let i = 1; i < pts.length; i++) {
    const a = pts[i - 1];
    const b = pts[i];
    const k = Math.min(PATH_LIGHT.max, PATH_LIGHT.base + PATH_LIGHT.perLayer * Math.max(a.h, b.h));
    mapView.line(a.x, a.y, b.x, b.y, dimColor(COLORS.path, k), PATH_LIGHT.width, PATH_LIGHT.dash, walked);
    walked += Math.hypot(b.x - a.x, b.y - a.y);
  }
}
