// 聚落圖樣的收尾：城鎮斜角的角樓、門外接到街道的巷子、廣場外圈的市場攤位。
// 都直接改傳進來的格子（grid），get／set 是 settle-layouts.js 裡有邊界檢查的讀寫

import { GROUND, ROAD, WELL } from './settle-codes.js';
import { STEPS4 } from './settle-shape.js';

// 城鎮在四個斜角的牆上再各一座：從中心往斜角走到牆為止。ring 是牆那一圈，wall 是牆的代碼
export function cornerTowers({ ring, W, H, cx, cy, wall, tower, get, set }) {
  const at = (i, j) => j * W + i;
  for (const [sx, sy] of [
    [1, 1],
    [1, -1],
    [-1, 1],
    [-1, -1],
  ]) {
    let i = cx;
    let j = cy;
    while (i > 0 && j > 0 && i < W - 1 && j < H - 1 && !ring[at(i, j)]) {
      i += sx;
      j += sy;
    }
    if (ring[at(i, j)] && get(i, j) === wall) set(i, j, tower);
  }
}

// 巷子：d（門外那一格）不是街，就鋪一條接到最近的街（四方向，只走空地）
export function paveLane(grid, W, get, d) {
  const key = (c) => c.j * W + c.i;
  const prev = new Map([[key(d), -1]]);
  const q = [d];
  for (let h = 0; h < q.length; h++) {
    const c = q[h];
    if (grid[c.j][c.i] === ROAD) {
      for (let k = key(c); k >= 0; k = prev.get(k)) {
        const i = k % W;
        const j = (k - i) / W;
        if (grid[j][i] === GROUND) grid[j][i] = ROAD;
      }
      return;
    }
    for (const [di, dj] of STEPS4) {
      const n = { i: c.i + di, j: c.j + dj };
      const code = get(n.i, n.j);
      if ((code !== GROUND && code !== ROAD) || prev.has(key(n))) continue;
      prev.set(key(n), key(c));
      q.push(n);
    }
  }
}

// 城鎮廣場外圈擺市場攤位（不擋住街道的口：只放在外圈、兩旁都是廣場的格子）；pr 是廣場半徑
export function placeStalls({ grid, cx, cy, pr, get, set }) {
  for (let j = cy - pr; j <= cy + pr; j++)
    for (let i = cx - pr; i <= cx + pr; i++) {
      const d = Math.hypot(i - cx, j - cy);
      if (d < pr - 1.2 || d > pr - 0.4 || (i + j) % 3 || grid[j][i] !== ROAD) continue;
      const ok = STEPS4.every(([di, dj]) => [ROAD, WELL].includes(get(i + di, j + dj)));
      if (ok) set(i, j, 'stall');
    }
}
