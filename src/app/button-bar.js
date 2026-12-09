// 按鈕（照 Caves of Qud）：右上角的視窗按鈕列（角色、裝備、紀錄、地圖、選單，開著的那顆亮），
// 最下面的動作列（「動作：」後面一排大按鈕，寫名字與按鍵）。點按鈕等於按那個鍵。
// 動手那顆寫對選定的目標會做什麼（攻擊、伐木、說話⋯⋯）

import { COLORS } from '../view/colors.js';
import { inside } from '../view/ui-kit.js';
import { GAIT_NAMES } from '../world/gait.js';
import { canRest, qVerb } from './foot.js';

const TOOLS = [
  { code: 'KeyC', label: '角色', key: 'C', win: 'sheet' },
  { code: 'KeyK', label: '技能', key: 'K', win: 'skills' },
  { code: 'KeyB', label: '裝備', key: 'B', win: 'bag' },
  { code: 'KeyH', label: '紀錄', key: 'H', win: 'history' },
  { code: 'KeyM', label: '地圖', key: 'M', win: 'map' },
  { code: 'Backquote', label: '測試', key: '`', win: 'test' },
  { code: 'Escape', label: '選單', key: 'Esc', win: 'menu' },
];

// 一顆按鈕：亮起來的有淡黃框；文字置中
function button(ctx, s, panels, rect, text, on, dim) {
  panels.box(ctx, rect, on ? COLORS.panel2 : COLORS.bg, on ? COLORS.head : COLORS.line);
  const w = panels.measure(text, s);
  const x = rect.x + Math.round((rect.w - w) / 2);
  const y = rect.y + Math.round((rect.h - s.lineHeight) / 2) + s.scale;
  panels.text(ctx, s, text, x, y, on ? COLORS.head : dim ? COLORS.dim : COLORS.text);
}

// 右上角：五顆一樣寬，填滿訊息欄上面那一塊；上面一行名字、下面一行暗色的按鍵（Qud 是圖示，這裡用字）
function drawToolbar(ctx, s, panels, open) {
  const { toolbar: t, pad, lineHeight: L } = s;
  panels.box(ctx, t, COLORS.panelDark);
  const gap = pad;
  const w = Math.floor((t.w - pad * 2 - gap * (TOOLS.length - 1)) / TOOLS.length);
  return TOOLS.map((b, i) => {
    const rect = { x: t.x + pad + i * (w + gap), y: t.y, w, h: t.h };
    const on = b.win === open;
    panels.box(ctx, rect, on ? COLORS.panel2 : COLORS.bg, on ? COLORS.head : COLORS.line);
    const mid = (text) => rect.x + Math.round((w - panels.measure(text, s)) / 2);
    const top = rect.y + Math.round((rect.h - L * 2) / 2);
    panels.text(ctx, s, b.label, mid(b.label), top + s.scale, on ? COLORS.head : COLORS.text);
    panels.text(ctx, s, b.key, mid(b.key), top + L - s.scale, COLORS.dim);
    return { rect, code: b.code };
  });
}

// 最下面：「動作：」後面一排大按鈕
function drawActions(ctx, s, panels, verb, canRest, inCombat, gait) {
  const { acts: a, pad } = s;
  panels.box(ctx, a, COLORS.panelDark);
  panels.text(ctx, s, '動作：', a.x + pad * 4, a.y + Math.round((a.h - s.lineHeight) / 2), COLORS.dim);
  const list = [
    { code: 'KeyQ', text: `${verb ?? '動手'}  <Q>`, dim: !verb },
    { code: 'KeyF', text: '威嚇  <F>', dim: !inCombat },
    { code: 'KeyR', text: '休息  <R>', dim: !canRest },
    { code: 'KeyP', text: '祈禱  <P>', dim: false },
    { code: 'KeyG', text: `${GAIT_NAMES[gait] ?? '走'}  <G>`, dim: false },
    { code: 'Space', text: '沿路線出發  <空白>', dim: false },
  ];
  const x0 = a.x + pad * 4 + panels.measure('動作：　', s);
  const w = Math.floor((a.w - x0 - pad * 4) / list.length);
  return list.map((b, i) => {
    const rect = { x: x0 + i * w, y: a.y + pad, w: w - pad * 2, h: a.h - pad * 2 };
    button(ctx, s, panels, rect, b.text, false, b.dim);
    return { rect, code: b.code };
  });
}

// 回傳所有按鈕的 [{ rect, code }]
export function drawButtons({ ctx, s, panels, world, examined, open, state }) {
  const cell = examined ? world.cell(examined.x, examined.y) : null;
  const verb = cell ? qVerb(cell) : null;
  return [
    ...drawToolbar(ctx, s, panels, open),
    ...drawActions(ctx, s, panels, verb, canRest(state), !!state.combat, state.gait),
  ];
}

export const buttonAt = (hits, x, y) => hits.find((b) => inside(b.rect, x, y))?.code ?? null;
