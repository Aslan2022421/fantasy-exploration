// 畫布上的滑鼠輸入：滾輪（大視窗捲動或訊息欄捲動）、點按鈕列、大視窗開著時的點擊與懸停

import { buttonAt } from './button-bar.js';

// env：{ canvas, windows, actions, screen()（現在的版面）, buttonHits()（按鈕列的點擊範圍）,
//   scrollLog(lines)（訊息欄捲動，正數往上）, render }
export function bindCanvasInput({ canvas, windows, actions, screen, buttonHits, scrollLog, render }) {
  // 畫布置中、可能被縮小，用實際位置與大小換算成畫布像素
  const toCanvas = (e) => {
    const rect = canvas.getBoundingClientRect();
    const k = canvas.width / rect.width;
    return { x: (e.clientX - rect.left) * k, y: (e.clientY - rect.top) * k };
  };

  window.addEventListener(
    'wheel',
    (e) => {
      const lines = Math.sign(e.deltaY) * 3;
      if (windows.open) {
        windows.scroll(lines);
        return render();
      }
      if (toCanvas(e).x >= screen().side.x) {
        scrollLog(lines);
        render();
      }
    },
    { passive: true },
  );

  // 點按鈕列：當成按那個鍵（keys.js 照同一套規則處理，Esc 一樣依情境）；
  // 大視窗開著時，其他地方點的是視窗（頁籤、B 頁選裝備、C 頁點 +）
  canvas.addEventListener('click', (e) => {
    if (actions.busy) actions.skipPlayback();
    const { x, y } = toCanvas(e);
    const code = buttonAt(buttonHits(), x, y);
    if (code) {
      window.dispatchEvent(new KeyboardEvent('keydown', { code }));
      window.dispatchEvent(new KeyboardEvent('keyup', { code }));
      return;
    }
    if (!windows.open) return;
    windows.click(x, y, e.detail >= 2);
    render();
  });
  // 大視窗開著時，滑鼠移動交給視窗（M 世界地圖的懸停提示）
  canvas.addEventListener('mousemove', (e) => {
    if (!windows.open) return;
    const { x, y } = toCanvas(e);
    if (windows.hover(x, y)) render();
  });
  canvas.addEventListener('mouseleave', () => {
    if (windows.open && windows.hover(null, null)) render();
  });
}
