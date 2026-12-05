// 開發與測試用的入口，不進遊戲邏輯：
// window.__fe 給 Playwright 讀現在的狀態（畫面、按鈕、走路中），window.fe 是測試控制台（console-url.js）
// 放在同一個檔是因為 main.js 已經滿了，而且這些都不該影響遊戲本身

import { bindConsole } from './console-url.js';

export function bindDebugGlobals({ game, data, mapView, actions, screen, buttonHits, windows, version, onRun }) {
  // 測試控制台：開發者工具打 fe('adv-xp 500')，或網址加 ?cmd=…
  const fe = bindConsole({ game, data, onResult: onRun });
  window.__fe = {
    game,
    mapView,
    actions,
    fe,
    get player() {
      return game.state.player;
    },
    get screen() {
      return screen();
    },
    get walking() {
      return actions.walking.length;
    },
    get window() {
      return windows.open;
    },
    get buttons() {
      return buttonHits();
    },
    version,
  };
  return fe;
}
