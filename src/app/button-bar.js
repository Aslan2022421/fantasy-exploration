// 地圖下面右邊的按鈕列（照舊版的快捷列）：每顆標按鍵、可以點，按下去跟按那個鍵一樣；開著的視窗那顆亮起來。
// Q 那顆寫對選定的目標會做什麼（攻擊、伐木、說話⋯⋯），沒選定寫「動手」

import { drawButtons, inside } from '../view/ui-kit.js';
import { qVerb } from './foot.js';

const BUTTONS = [
  { code: 'KeyQ', label: 'Q 動手' },
  { code: 'KeyR', label: 'R 休息' },
  { code: 'KeyC', label: 'C 角色' },
  { code: 'KeyB', label: 'B 裝備' },
  { code: 'KeyH', label: 'H 紀錄' },
  { code: 'KeyM', label: 'M 地圖' },
  { code: 'Escape', label: 'Esc 選單' },
];
const WINDOW_OF = { KeyC: 'sheet', KeyB: 'bag', KeyH: 'history', KeyM: 'map', Escape: 'menu' };

// 這一個畫面的按鈕：{ labels, cur 亮起來的那顆, w 整列寬（畫之前先量，地圖下面的字才知道要讓多少）}
export function buttonBar(s, panels, { world, examined, open }) {
  const cell = examined ? world.cell(examined.x, examined.y) : null;
  const verb = cell ? qVerb(cell) : null;
  const labels = BUTTONS.map((b) => (b.code === 'KeyQ' && verb ? `Q ${verb}` : b.label));
  const cur = BUTTONS.findIndex((b) => WINDOW_OF[b.code] && WINDOW_OF[b.code] === open);
  const w = labels.reduce((sum, l) => sum + panels.measure(l, s) + s.pad * 8, 0) - s.pad * 2;
  return { labels, cur, w };
}

// 靠右擺、上下置中；回傳 [{ rect, code }]
export function drawButtonBar(ctx, s, panels, bar) {
  const h = Math.round(s.lineHeight * 1.4);
  const x = s.foot.x + s.foot.w - bar.w - s.pad * 2;
  const y = s.foot.y + Math.round((s.foot.h - h) / 2);
  const t = drawButtons(ctx, s, panels, x, y, bar.labels, bar.cur);
  return t.hits.map((hit) => ({ rect: hit.rect, code: BUTTONS[hit.i].code }));
}

export const buttonAt = (hits, x, y) => hits.find((b) => inside(b.rect, x, y))?.code ?? null;
