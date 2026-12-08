// 大視窗（H 紀錄與歷史、B 裝備與背包、C 角色、K 技能、M 地圖、Esc 選單）：同一時間只開一個，按自己的鍵或 Esc 關掉。
// 自己畫的視窗（custom）：content[name](ctx, screen, body) 畫，content[name + 'Key'](code) 接鍵、
// content[name + 'Click'](x, y, double) 接滑鼠、content[name + 'Scroll'](幾行) 接滾輪、
// content[name + 'Title']() 換標題、content[name + 'Open']() 在打開時呼叫。
// 文字視窗（Esc 選單）用方向鍵、PageUp／PageDown、滾輪捲動，數字鍵執行選項（actions）。
// 角色、裝備、紀錄、地圖四個視窗上方有共用的頁籤列（照舊版，標按鍵、可以點），點了換到那個視窗

import { drawButtons, inside } from '../view/ui-kit.js';

const WINDOWS = {
  KeyH: { name: 'history', title: '紀錄與歷史', custom: true },
  KeyB: { name: 'bag', title: '裝備與背包', custom: true },
  KeyC: { name: 'sheet', title: '角色', custom: true },
  KeyK: { name: 'skills', title: '技能（K 或 Esc 關閉）', custom: true },
  KeyT: { name: 'shop', title: '雜貨鋪（T 或 Esc 關閉）', custom: true },
  KeyJ: { name: 'quest', title: '委託（J 或 Esc 關閉）', custom: true },
  KeyM: { name: 'map', title: '世界地圖（M 或 Esc 關閉）', custom: true },
  Backquote: { name: 'test', title: '測試（` 或 Esc 關閉）', custom: true },
  Escape: {
    name: 'menu',
    title: '選單（Esc 關閉）',
    actions: { Digit1: 'export', Numpad1: 'export', Digit2: 'restart', Numpad2: 'restart' },
  },
};
const SCROLL_KEYS = { ArrowUp: -1, ArrowDown: 1, PageUp: -10, PageDown: 10 };
// 共用頁籤列：照按鍵的順序
export const WINDOW_TABS = [
  { code: 'KeyC', label: '角色 C' },
  { code: 'KeyK', label: '技能 K' },
  { code: 'KeyB', label: '裝備 B' },
  { code: 'KeyH', label: '紀錄 H' },
  { code: 'KeyM', label: '地圖 M' },
];

// content：每個視窗的內容。文字視窗是 name() → entries；custom 的是 name(ctx, screen, body) 自己畫；
// actions 指到的是 content 裡的函式
export function createWindows(panels, content) {
  let open = null; // WINDOWS 裡的一個
  let scroll = 0;
  let maxScroll = 0;
  let tabHits = []; // 共用頁籤列的點擊範圍

  const show = (w) => {
    open = w;
    scroll = 0;
    content[`${w.name}Open`]?.();
  };

  return {
    get open() {
      return open?.name ?? null;
    },
    // 回傳 true 表示這個鍵由視窗處理了（開著的時候所有鍵都由視窗處理）
    key(code) {
      if (!open) {
        if (!WINDOWS[code]) return false;
        show(WINDOWS[code]);
        return true;
      }
      if (code === 'Escape' || WINDOWS[code] === open) open = null;
      else if (open.actions?.[code]) content[open.actions[code]]();
      else if (open.custom && content[`${open.name}Key`]?.(code)) return true;
      else if (WINDOWS[code]) show(WINDOWS[code]);
      else if (SCROLL_KEYS[code]) this.scroll(SCROLL_KEYS[code]);
      return true;
    },
    // 滑鼠點在開著的視窗上（畫布像素）；double 是點兩下
    click(x, y, double) {
      const tab = tabHits.find((t) => inside(t.rect, x, y));
      if (tab) return show(WINDOWS[WINDOW_TABS[tab.i].code]);
      if (open?.custom) content[`${open.name}Click`]?.(x, y, double);
    },
    // 滑鼠在開著的視窗上移動（畫布像素；x 是 null 表示離開畫布）；有用到的視窗回傳 true，要重畫
    hover(x, y) {
      const fn = open?.custom && content[`${open.name}Hover`];
      if (!fn) return false;
      fn(x, y);
      return true;
    },
    close() {
      open = null;
    },
    // 跟村民說話的小視窗（沒有自己的鍵，Esc 關掉）：talk = { title, lines }
    talk(talk) {
      open = { name: 'talk', title: `${talk.title}（Esc 關閉）`, small: true, lines: talk.lines };
    },
    // 滾輪：自己畫的視窗交給 content[name + 'Scroll']
    scroll(delta) {
      if (open?.custom) content[`${open.name}Scroll`]?.(delta);
      else scroll = Math.max(0, Math.min(maxScroll, scroll + delta));
    },
    draw(ctx, screen) {
      if (!open) return;
      if (open.small) {
        panels.dialog(ctx, screen, open.title, open.lines);
        return;
      }
      const title = content[`${open.name}Title`]?.() ?? open.title;
      tabHits = [];
      if (open.custom) {
        let body = panels.windowBox(ctx, screen, title);
        const cur = WINDOW_TABS.findIndex((t) => WINDOWS[t.code] === open);
        if (cur >= 0) {
          const labels = WINDOW_TABS.map((t) => t.label);
          const t = drawButtons(ctx, screen, panels, body.x, body.y, labels, cur);
          tabHits = t.hits;
          const top = body.y + t.h + screen.pad * 4;
          body = { ...body, y: top, h: body.y + body.h - top };
        }
        content[open.name](ctx, screen, body);
        return;
      }
      maxScroll = panels.window(ctx, screen, title, content[open.name](), scroll);
      scroll = Math.min(scroll, maxScroll);
    },
  };
}
