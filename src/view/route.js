// 路線：從冒險者連到每一步中心的虛線

import { DOTS } from './cell.js';
import { COLORS } from './colors.js';
import { dimColor } from './shades.js';

// 亮度、線寬、虛線的 [畫, 空]（字元的點）
export const PATH_LIGHT = { base: 0.85, width: 2.25, dash: [4.5, 4.5] };

// placeOf(x, y)：世界格 (x, y) 畫在地圖區哪裡（字元像素，左上角）
export function drawRoute(mapView, placeOf, route, player) {
  if (!route?.steps.length) return;
  const color = dimColor(COLORS.path, PATH_LIGHT.base);
  const pts = [player, ...route.steps].map((c) => {
    const { px, py } = placeOf(c.x, c.y);
    return { x: px + DOTS / 2, y: py + DOTS / 2 };
  });
  let walked = 0;
  for (let i = 1; i < pts.length; i++) {
    const a = pts[i - 1];
    const b = pts[i];
    mapView.line(a.x, a.y, b.x, b.y, color, PATH_LIGHT.width, PATH_LIGHT.dash, walked); // 花紋接續上一段
    walked += Math.hypot(b.x - a.x, b.y - a.y);
  }
}
