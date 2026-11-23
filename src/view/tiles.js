// 地圖字元表：白字透明底的整張圖（glyphset.js 做的），畫的時候先依顏色染一份，再整格複製
// 直接複製像素，所以 Windows 與 macOS 畫出來一樣

import { DOTS } from './cell.js';
import { glyphCols, glyphIndex } from './glyphset.js';

// 載入一張圖（舊的 CP437 字元表 PNG），載好才 resolve
export function loadImage(url) {
  return new Promise((resolve, reject) => {
    const img = new Image();
    img.onload = () => resolve(img);
    img.onerror = reject;
    img.src = url;
  });
}

// sheet：glyphset.js 的 buildSheet 做出來的畫布。世界地圖（M）還用舊的 8×8 CP437 字元表：
// 傳 { dots: 8, indexOf: cp437Index, colsOf: () => 1 } 與舊的圖
export function createTileset(sheet, { dots = DOTS, indexOf = glyphIndex, colsOf = glyphCols } = {}) {
  const tinted = new Map();

  function sheetFor(color) {
    let out = tinted.get(color);
    if (!out) {
      out = document.createElement('canvas');
      out.width = sheet.width;
      out.height = sheet.height;
      const g = out.getContext('2d');
      g.drawImage(sheet, 0, 0);
      g.globalCompositeOperation = 'source-in';
      g.fillStyle = color;
      g.fillRect(0, 0, out.width, out.height);
      tinted.set(color, out);
    }
    return out;
  }

  // 在 (px, py) 畫一個字，size 是畫面上一格的實體像素（DOTS 的倍數）；放大的字寬 size、高 h（大生物蓋滿好幾格，h 省略就是正方形）
  function draw(ctx, ch, px, py, size, color, background, h = size) {
    if (background) {
      ctx.fillStyle = background;
      ctx.fillRect(px, py, size, h);
    }
    const index = indexOf(ch);
    if (index <= 0 || ch === ' ') return;
    const sx = (index % 16) * dots;
    const sy = Math.floor(index / 16) * dots;
    ctx.drawImage(sheetFor(color), sx, sy, dots * colsOf(ch), dots, px, py, size, h); // 寬字佔字元表兩格
  }

  return { draw };
}
