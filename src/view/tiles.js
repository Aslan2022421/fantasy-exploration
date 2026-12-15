// 地圖字元表：白字透明底的整張圖（glyphset.js 做的），畫的時候先依顏色染一份，再整格複製
// 直接複製像素，所以 Windows 與 macOS 畫出來一樣

// set：glyphset.js 的一套字元（CP437_GLYPHS）
export function createTileset(set) {
  const sheet = set.buildSheet();
  const { dots } = set;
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

  // 在 (px, py) 畫一個字，size 是畫面上一格的實體像素
  function draw(ctx, ch, px, py, size, color, background) {
    if (background) {
      ctx.fillStyle = background;
      ctx.fillRect(px, py, size, size);
    }
    const index = set.indexOf(ch);
    if (index <= 0) return;
    const sx = (index % 16) * dots;
    const sy = Math.floor(index / 16) * dots;
    ctx.drawImage(sheetFor(color), sx, sy, dots, dots, px, py, size, size);
  }

  return { draw };
}
