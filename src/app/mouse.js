// 地圖上的滑鼠：
// - 懸停：在那格旁邊顯示一個小提示框，寫那裡是什麼
// - 右鍵：查看那一格兼選定成目標，那格旁邊浮一個小框（是什麼、幾步），完整的查看結果寫在訊息欄，地圖上畫出走過去的路線；
//   再按同一格或 Esc 收起
// - 左鍵：走過去。不管有沒有畫出路線、查看有沒有開著，都直接走
// 這裡只接事件、換算成地圖格，要做什麼由 main.js 給的 handlers 決定

import { COLORS } from '../view/colors.js';

// handlers：{ cellAt(e) → 地圖格或 null, hover(cell), leave(), look(cell), go(cell) }
export function bindMapMouse(canvas, handlers) {
  canvas.addEventListener('contextmenu', (e) => {
    e.preventDefault();
    const cell = handlers.cellAt(e);
    if (cell) handlers.look(cell);
  });
  canvas.addEventListener('mousemove', (e) => handlers.hover(handlers.cellAt(e)));
  canvas.addEventListener('mouseleave', () => handlers.leave());
  canvas.addEventListener('click', (e) => {
    const cell = handlers.cellAt(e);
    if (cell) handlers.go(cell);
  });
}

// 懸停提示的文字：查看結果的第一句（例如「細草，泥土，平原」）
export function tooltipText(description) {
  return description.split('。')[0];
}

// 地圖上的標籤：路線終點的「幾步／走不到」、懸停那格旁邊的一行提示（tip：{ cell, text, place } 或 null），
// 以及右鍵查看的小框（look：{ cell, text } 或 null，只寫是什麼與幾步，不擋地圖；完整說明在訊息欄）
export function drawMapLabels({ ctx, screen, panels, worldView, cam, route, target, tip, look }) {
  const place = (c) => {
    const at = worldView.screenOf(cam, c.x, c.y);
    return { px: screen.map.x + at.vx * screen.tile, py: screen.map.y + at.vy * screen.tile };
  };
  const at = (a, b) => a && b && a.x === b.x && a.y === b.y;
  // 已經貼著目標（撞上去選定的物件）：不標步數，懸停照常出提示框
  const steps = route && target && !(route.reachable && route.steps.length === 0);
  if (look) {
    const lines = [{ text: tooltipText(look.text), color: COLORS.head }];
    if (steps && at(target, look.cell)) {
      lines.push({ text: route.reachable ? `${route.steps.length} 步（空白鍵出發）` : '走不到', color: COLORS.path });
    }
    const { px, py } = place(look.cell);
    panels.floatBox(ctx, screen, px, py, lines, Math.floor(screen.map.w / 4));
  }
  // 沒有浮框時，步數照舊標在終點旁；懸停的正是終點就合成一個框
  const merged = !look && steps && tip && at(tip.cell, target);
  if (steps && !look) {
    const { px, py } = place(target);
    let label = route.reachable ? `${route.steps.length} 步` : '走不到';
    if (merged) label += `｜${tooltipText(tip.text)}`;
    panels.routeLabel(ctx, screen, px, py, label, route.reachable ? COLORS.path : COLORS.text);
  }
  if (tip && !merged && !(look && at(tip.cell, look.cell))) {
    const { px, py } = place(tip.cell);
    panels.routeLabel(ctx, screen, px, py, hoverText(tip.text, tip.place), COLORS.text);
  }
}

// 懸停提示只有一行：那一格是什麼；在聚落或據點裡前面加上它的名字（現況在右鍵查看）。place：那一格是不是在聚落或據點裡
export function hoverText(text, place) {
  const s = text.split('。').filter(Boolean);
  return place && s.length > 2 ? `${s[0]}｜${s[2]}` : s[0];
}
