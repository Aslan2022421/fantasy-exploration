// 主地圖的畫法（照 DF 冒險模式）：一格一個字，地形或物件，冒險者、生物、村民畫在上面；不疊層、不錯開。
// 世界切成 CHUNK×CHUNK 的分塊，每塊畫一次存成離屏圖層，之後只貼圖；相機位置是小數，每個畫面往目標靠近一點。
// 冒險者、路線、目標每個畫面另外畫。地圖內容改變時呼叫 invalidate()；只改了幾格（採集、生物走動）用 invalidateCells

import { DOTS } from './cell.js';
import { COLORS } from './colors.js';
import { approach } from './perspective.js';
import { drawRoute } from './route.js';

const CHUNK = 16; // 分塊邊長（格）
const MAX_CHUNKS = 160; // 快取最多留幾塊，超過丟最久沒用的

// look：{ ground(x, y) → { glyph, fg, bg }, object(x, y, o) → { glyph, fg }, creature(cr) → { glyph, fg } }
export function createGridView(mapView, world, objects, look, { now = () => performance.now() } = {}) {
  const chunks = new Map(); // "cx,cy" → 圖層
  let view = null; // { x, y 相機左上（小數）, t 上次畫的時間 }

  // 這格站著的生物或村民：沒有物件或物件走得過去（墓碑、床、矮叢）時才算，這時畫生物不畫物件
  function creatureOn(x, y) {
    const o = world.objectAt(x, y);
    return o < 0 || objects[o].passable ? (world.creatureAt?.(x, y) ?? world.npcAt?.(x, y)) : null;
  }

  // 一格的樣子：{ glyph, fg, bg }。大生物一隻一個字，畫在錨點那格，佔地的其他格只留地面（照 DF）
  function cellLook(x, y) {
    const g = look.ground(x, y);
    const cr = creatureOn(x, y);
    if (cr) {
      if (cr.member.x !== x || cr.member.y !== y) return { glyph: ' ', fg: g.fg, bg: g.bg };
      const cl = look.creature(cr);
      return { glyph: cl.glyph, fg: cl.fg, bg: g.bg };
    }
    const o = world.objectAt(x, y);
    if (o < 0) return g;
    const ol = look.object(x, y, o);
    return { glyph: ol.glyph, fg: ol.fg, bg: g.bg };
  }

  // 一塊先塗完底色再畫字：底色四邊多塗一點，跟字一起逐格畫會切斷隔壁格碰到邊的框線
  function renderChunk(cx, cy) {
    const layer = mapView.layer(CHUNK, CHUNK);
    const x0 = cx * CHUNK;
    const y0 = cy * CHUNK;
    const cells = [];
    for (let y = y0; y < y0 + CHUNK; y++)
      for (let x = x0; x < x0 + CHUNK; x++) if (world.inside(x, y)) cells.push({ x, y, ...cellLook(x, y) });
    for (const it of cells) layer.drawShifted(it.x - x0, it.y - y0, 0, 0, ' ', null, it.bg);
    for (const it of cells) if (it.glyph !== ' ') layer.drawShifted(it.x - x0, it.y - y0, 0, 0, it.glyph, it.fg, null);
    return layer;
  }

  function chunkAt(cx, cy) {
    const key = `${cx},${cy}`;
    let layer = chunks.get(key);
    if (layer && layer.tile !== mapView.tile()) layer = null; // 格子大小變了
    if (layer)
      chunks.delete(key); // 重新放到最後＝最近用過
    else layer = renderChunk(cx, cy);
    chunks.set(key, layer);
    if (chunks.size > MAX_CHUNKS) chunks.delete(chunks.keys().next().value);
    return layer;
  }

  // 世界格 (x, y) 畫在地圖區哪裡（字元像素，左上角）
  const placeOf = (f, x, y) => ({ px: (x - f.x) * DOTS, py: (y - f.y) * DOTS });

  // 目標、查看中的格子：腳下塗底色（生物整塊佔地、礦坑整處），再把那裡的字畫回去
  function drawMark(f, c, bg) {
    if (!c || !world.inside(c.x, c.y)) return;
    const cr = creatureOn(c.x, c.y);
    const o = world.objectAt(c.x, c.y);
    let cells = [c];
    if (cr) cells = [cr.member];
    else if (o >= 0 && objects[o].layers) {
      const a = world.anchorAt(c.x, c.y);
      const d = objects[o].sizes[0];
      cells = [];
      for (let j = 0; j < d; j++) for (let i = 0; i < d; i++) cells.push({ x: a.x + i, y: a.y + j });
    }
    for (const p of cells) {
      const it = cellLook(p.x, p.y);
      const { px, py } = placeOf(f, p.x, p.y);
      mapView.paint(0, 0, px, py, bg);
      if (it.glyph !== ' ') mapView.drawShifted(0, 0, px, py, it.glyph, it.fg, null);
    }
  }

  // 畫一次。cam 是相機該到的位置（整數）；相機還在半路上回傳 true，呼叫的人下一個畫面再畫
  function draw(screen, cam, overlay) {
    const { player, route, target, examined } = overlay;
    const t = now();
    if (!view) view = { x: cam.x, y: cam.y, t };
    const dt = Math.min(100, t - view.t);
    view = { x: approach(view.x, cam.x, dt), y: approach(view.y, cam.y, dt), t };
    const f = view;
    mapView.clipped(() => {
      mapView.fill(COLORS.dark);
      const cx0 = Math.max(0, Math.floor(f.x / CHUNK));
      const cy0 = Math.max(0, Math.floor(f.y / CHUNK));
      const cx1 = Math.min(Math.ceil(world.width / CHUNK) - 1, Math.floor((f.x + screen.cols) / CHUNK));
      const cy1 = Math.min(Math.ceil(world.height / CHUNK) - 1, Math.floor((f.y + screen.rows) / CHUNK));
      for (let cy = cy0; cy <= cy1; cy++) {
        for (let cx = cx0; cx <= cx1; cx++)
          mapView.blit(chunkAt(cx, cy), (cx * CHUNK - f.x) * DOTS, (cy * CHUNK - f.y) * DOTS);
      }
      drawMark(f, examined, COLORS.examined);
      drawMark(f, target, route?.reachable ? COLORS.target : COLORS.blocked);
      drawRoute(mapView, (x, y) => placeOf(f, x, y), route, player);
      // 冒險者照 DF 畫 @：腳下塗回地面底色，蓋掉那格的地形字
      const { px, py } = placeOf(f, player.x, player.y);
      const onMark = [target, examined].some((m) => m?.x === player.x && m?.y === player.y);
      if (!onMark) mapView.paint(0, 0, px, py, look.ground(player.x, player.y).bg);
      mapView.drawShifted(0, 0, px, py, '@', COLORS.player, null);
    });
    return view.x !== cam.x || view.y !== cam.y;
  }

  // 視窗格 → 世界格：fx、fy 是滑鼠在地圖區的字元像素（沒給就用那格中心）；世界外回傳 null
  function cellAt(cam, vx, vy, fx = (vx + 0.5) * DOTS, fy = (vy + 0.5) * DOTS) {
    const f = view ?? cam;
    const x = Math.floor(f.x + fx / DOTS);
    const y = Math.floor(f.y + fy / DOTS);
    return world.inside(x, y) ? { x, y } : null;
  }

  // 世界格 → 視窗格（路線標籤用，可以是小數）
  function screenOf(cam, x, y) {
    const f = view ?? cam;
    return { vx: x - f.x, vy: y - f.y };
  }

  // 相機該到哪（左上角，可以是小數）：冒險者那格落在地圖區正中間。不限制在世界裡，走到世界邊緣時外面是黑的
  function focus(screen, player) {
    return {
      x: player.x + 0.5 - screen.map.w / screen.tile / 2,
      y: player.y + 0.5 - screen.map.h / screen.tile / 2,
    };
  }

  // 這幾格變了：丟掉它們所在的分塊
  function invalidateCells(cells) {
    for (const { x, y } of cells) chunks.delete(`${Math.floor(x / CHUNK)},${Math.floor(y / CHUNK)}`);
  }

  return { draw, cellAt, screenOf, focus, invalidate: () => chunks.clear(), invalidateCells };
}
