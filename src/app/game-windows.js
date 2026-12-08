// 遊戲裡的大視窗內容（windows.js 管開關，這裡管每個視窗畫什麼、按鍵與滑鼠做什麼）：
// H 紀錄與歷史（history-window.js）、B 裝備與背包（bag-window.js）、M 世界地圖（map-window.js）都是上方頁籤加內容；
// C 角色、K 技能（skill-window.js）、Esc 選單（匯出試玩紀錄、重新建角、操作說明）

import { drawSheet } from '../view/sheet.js';
import { createConsole } from '../world/console.js';
import { bagWindow } from './bag-window.js';
import { historyWindow } from './history-window.js';
import { mapWindow } from './map-window.js';
import { menuWindow } from './menu-window.js';
import { questWindow } from './quest-window.js';
import { shopWindow } from './shop-window.js';
import { skillWindow } from './skill-window.js';
import { testWindow } from './test-window.js';
import { createWindows } from './windows.js';

// actions() 回傳 actions.js 的物件（視窗先建、actions 後建，所以用函式取）；entries() 是紀錄視窗的內容；
// restart() 清掉存檔重新開始
// asciiMap：世界地圖（asciimap.js）；camera()：主畫面左上角的世界格與看得到幾×幾格
export function createGameWindows({
  panels,
  game,
  data,
  asciiMap,
  camera,
  actions,
  entries,
  version,
  debugInfo,
  restart,
}) {
  const world = game.world;
  let sheetHits = []; // 角色頁屬性卡的「投入」
  const env = { panels, game, world, data, entries, asciiMap, camera };

  return createWindows(panels, {
    ...historyWindow(env),
    ...bagWindow({ panels, game, data, actions }),
    ...mapWindow(env),
    ...skillWindow({ panels, game, data, actions }),
    ...shopWindow({ panels, game, data, actions }),
    ...questWindow({ panels, game, data }),
    ...testWindow({ panels, game, data, console: createConsole({ game, data }) }),
    sheet: (c, s, body) => {
      sheetHits = drawSheet(c, s, panels, data, game.state, body).hits;
    },
    // 點屬性卡的「投入」：把可用經驗投進那項屬性
    sheetClick(x, y) {
      const hit = sheetHits.find(
        (h) => x >= h.rect.x && y >= h.rect.y && x < h.rect.x + h.rect.w && y < h.rect.y + h.rect.h,
      );
      if (hit) actions().train('attr', hit.attr);
    },
    ...menuWindow({ panels, game, version, debugInfo, restart }),
  });
}
