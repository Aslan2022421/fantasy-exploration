// Esc 選單：上面兩顆可以點的按鈕（也可以按 1、2），中間兩欄的操作說明，最下面一行暗色的版本與種子

import { COLORS } from '../view/colors.js';
import { inside } from '../view/ui-kit.js';
import { HELP } from './help.js';
import { downloadPlaylog } from './playlog.js';

export function menuWindow({ panels, game, version, debugInfo, restart }) {
  const ui = { hits: [], exported: null, armed: false };
  const run = (i) => {
    if (i === 0) ui.exported = downloadPlaylog(game, version);
    else if (ui.armed) restart();
    else ui.armed = true;
  };
  return {
    menu(c, s, body) {
      // 兩顆大按鈕，跟測試視窗的按鈕一樣高
      const labels = ['1　匯出試玩紀錄', '2　重新建角'];
      const w = Math.max(...labels.map((l) => panels.measure(l, s))) + s.pad * 12;
      const h = Math.round(s.lineHeight * 2);
      const mid = body.y + Math.round((h - s.lineHeight) / 2);
      ui.hits = labels.map((label, i) => {
        const rect = { x: body.x + i * (w + s.pad * 2), y: body.y, w, h };
        panels.box(c, rect, COLORS.panel2, COLORS.line2);
        panels.text(c, s, label, rect.x + Math.round((w - panels.measure(label, s)) / 2), mid, COLORS.text);
        return { rect, i };
      });
      let y = body.y + h + s.pad * 3;
      if (ui.exported) panels.text(c, s, `已匯出：${ui.exported}（交給 Claude 讀）`, body.x, y, COLORS.good);
      if (ui.armed) panels.text(c, s, '現在的存檔會被蓋掉。確定的話再按一次「重新建角」。', body.x, y, COLORS.bad);
      y += s.lineHeight * 2;
      panels.text(c, s, '操作說明', body.x, y, COLORS.head);
      y += s.lineHeight * 1.5;
      const col = body.x + panels.measure('移動　　', s);
      for (const [what, how] of HELP) {
        panels.text(c, s, what, body.x, y, COLORS.head);
        panels.text(c, s, how, col, y, COLORS.text);
        y += s.lineHeight * 1.4;
      }
      const foot = `v${version}　種子 ${game.seed}　${debugInfo()}`;
      panels.text(c, s, foot, body.x, body.y + body.h - s.lineHeight, COLORS.dim);
    },
    menuOpen() {
      ui.exported = null;
      ui.armed = false;
    },
    menuKey(code) {
      if (code === 'Digit1' || code === 'Numpad1') run(0);
      else if (code === 'Digit2' || code === 'Numpad2') run(1);
      else return false;
      return true;
    },
    menuClick(x, y) {
      const hit = ui.hits.find((h) => inside(h.rect, x, y));
      if (hit) run(hit.i);
    },
  };
}
