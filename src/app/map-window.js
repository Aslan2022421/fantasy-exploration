// M 視窗：Tab 或點頁籤換頁（附近、整個世界）；↑↓ 或點清單選地方；點地圖：點到地方就選它，
// 點到別的地方就在右欄寫那一區是什麼。滑鼠指著地圖，旁邊浮出那裡的提示（照舊版：地方的名字與現況，或那一區的生態）。
// 回傳 windows.js 的 map、mapKey、mapClick、mapHover、mapTitle

import { COLORS } from '../view/colors.js';
import { drawMap, MAP_TABS } from '../view/map-view.js';
import { inside } from '../view/ui-kit.js';
import { placeSummary, regionLabel } from '../world/place.js';

export function mapWindow(env) {
  const ui = { tab: 0, cursor: 0, clicked: null, hover: null };
  let hits = { tabs: [], rows: [], map: null, places: [] };
  const show = (tab) => {
    ui.tab = tab;
    ui.cursor = 0;
    ui.clicked = null;
  };

  // 畫布上的 (x, y) 在地圖上點到什麼：{ place: 第幾個地方 } 或 { text: 那一區的說明 }；不在地圖上回傳 null
  function whatAt(x, y) {
    const f = hits.map?.f;
    if (!f || x < f.x || y < f.y || x >= f.x + f.size || y >= f.y + f.size) return null;
    const i = Math.floor((x - f.x) / f.px);
    const j = Math.floor((y - f.y) / f.px);
    // 地方（三個字以內）優先
    let best = -1;
    let bd = 3;
    hits.places.forEach((p, k) => {
      const d = Math.max(Math.abs(p.i - i), Math.abs(p.j - j));
      if (d <= bd) [best, bd] = [k, d];
    });
    if (best >= 0) return { place: best };
    const cell = hits.map.cell(i, j);
    const known = ui.tab === 0 || env.game.chronicle.known().zones.has(`${i},${j}`);
    return { text: known ? regionLabel(env.world, env.data, cell.x, cell.y) : '還沒去過，不知道那裡有什麼。' };
  }

  return {
    map(c, s, body) {
      hits = drawMap(c, s, env.panels, env, ui, body);
      ui.cursor = Math.max(0, Math.min(ui.cursor, hits.places.length - 1));
      if (!ui.hover) return;
      const at = whatAt(ui.hover.x, ui.hover.y);
      if (!at) return;
      const p = at.place != null ? hits.places[at.place] : null;
      // 只聽說過的地方不寫現況（跟右欄一樣）
      const about = (pl) =>
        pl.heard ? ['還沒去過，只聽說過'] : placeSummary(env.world, pl).split('。').slice(1).filter(Boolean);
      const lines = p
        ? [{ text: `${p.name}（${p.kind}，${p.where}）`, color: COLORS.head }, ...about(p).map((text) => ({ text }))]
        : [{ text: at.text }];
      if (p) lines.push({ text: '點一下選它', color: COLORS.dim });
      env.panels.floatBox(c, s, ui.hover.x, ui.hover.y, lines, Math.floor(s.map.w / 3));
    },
    mapTitle: () => '世界地圖（M 或 Esc 關閉）',
    mapKey(code) {
      const n = hits.places.length;
      if (code === 'Tab') show((ui.tab + 1) % MAP_TABS.length);
      else if ((code === 'ArrowUp' || code === 'ArrowDown') && n) {
        ui.cursor = (ui.cursor + (code === 'ArrowUp' ? -1 : 1) + n) % n;
        ui.clicked = null;
      } else return false;
      return true;
    },
    // 滑鼠指著哪裡（畫布像素）；null 是離開畫布
    mapHover(x, y) {
      ui.hover = x == null ? null : { x, y };
    },
    mapClick(x, y) {
      const tab = hits.tabs.find((r) => inside(r.rect, x, y));
      if (tab) return show(tab.i);
      const row = hits.rows.find((r) => inside(r.rect, x, y));
      if (row) {
        ui.cursor = row.i;
        ui.clicked = null;
        return;
      }
      const at = whatAt(x, y);
      if (!at) return;
      if (at.place != null) {
        ui.cursor = at.place;
        ui.clicked = null;
      } else ui.clicked = at.text;
    },
  };
}
