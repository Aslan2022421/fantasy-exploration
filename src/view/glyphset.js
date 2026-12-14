// 地圖字元，三套：
// - 主地圖的地形與物件：CP437（assets/glyphs/cp437/cp437.txt），8×8，從 PxPlus IBM BIOS 轉出（tools/cp437/make.mjs）
// - 主地圖的冒險者、生物、村民：自己畫的 assets/glyphs/*.txt，每個字 12×12（cell.js 的 DOTS），用名字當鍵
// - 世界地圖（M）：自己畫的 assets/glyphs/world/*.txt，每個字 8×8（一頁 96×96 個字，用 12×12 會比畫面高）
// 每個字一段，第一行是「字 說明」，下面一列一行 # 與 .（# 是筆畫）。
// 鍵盤打不出來的字（生物的獸形、冒險者）用名字當鍵：第一行寫「[wolf] 說明」，資料裡用 "wolf" 引用。
// 寬字：每行點數是兩倍，佔字元表相鄰兩格，給佔 2×1 格的生物用，放大蓋滿佔地時不會被橫向拉長。

import { DOTS } from './cell.js';

// 世界地圖一個字幾點
export const WORLD_DOTS = 8;

// 解析一個字元檔：回傳 [{ ch, note, rows, cols 寬幾格 }]；格式不對直接丟錯（檔名與第幾段寫在訊息裡）
export function parseGlyphs(text, file = '', dots = DOTS) {
  const out = [];
  const blocks = text
    .replace(/\r/g, '')
    .split(/\n\s*\n/)
    .map((b) => b.split('\n').filter((l) => l.trim() && !l.startsWith('//')))
    .filter((b) => b.length);
  blocks.forEach((lines, i) => {
    const [head, ...rows] = lines;
    const named = head.match(/^\[([a-z0-9-]+)\]/);
    const ch = named ? named[1] : [...head][0];
    const where = `${file} 第 ${i + 1} 段（${ch}）`;
    if (rows.length !== dots) throw new Error(`${where}：要 ${dots} 行，有 ${rows.length} 行`);
    const cols = rows[0].length / dots;
    if (cols !== 1 && cols !== 2) throw new Error(`${where}：每行要 ${dots} 或 ${dots * 2} 點`);
    for (const r of rows)
      if (!new RegExp(`^[#.]{${dots * cols}}$`).test(r))
        throw new Error(`${where}：「${r}」不是 ${dots * cols} 個 # 或 .`);
    out.push({ ch, note: head.slice(named ? named[0].length : ch.length).trim(), rows, cols });
  });
  return out;
}

// 一套字元：files 是 { 路徑: 內容 }，dots 是一個字幾點
function makeSet(files, dots) {
  const glyphs = new Map();
  for (const [path, text] of Object.entries(files)) {
    for (const g of parseGlyphs(text, path.split('/').pop(), dots)) {
      if (glyphs.has(g.ch)) throw new Error(`字元 ${g.ch} 畫了兩次（${path}）`);
      glyphs.set(g.ch, g);
    }
  }
  // 字元表的順序：第 0 格是空格，接著照檔案裡的順序；寬字佔相鄰兩格（不跨列，第二格留 null）
  const order = [' '];
  for (const [ch, g] of glyphs) {
    if (g.cols === 2 && order.length % 16 === 15) order.push(null);
    order.push(ch);
    if (g.cols === 2) order.push(null);
  }
  const index = new Map();
  order.forEach((c, i) => {
    if (c !== null && !index.has(c)) index.set(c, i);
  });
  return {
    dots,
    glyphs,
    order,
    // 字 → 字元表的格號；沒畫的字回傳 -1，空格是 0（不畫）
    indexOf: (ch) => index.get(ch) ?? -1,
    // 這個字寬幾格（寬字 2，其他 1）
    colsOf: (ch) => glyphs.get(ch)?.cols ?? 1,
    has: (ch) => glyphs.has(ch),
    // 做出整張白字透明底的字元表（瀏覽器）：16 格一列，每格 dots×dots
    buildSheet() {
      const sheet = document.createElement('canvas');
      sheet.width = 16 * dots;
      sheet.height = Math.ceil(order.length / 16) * dots;
      const g = sheet.getContext('2d');
      const img = g.createImageData(sheet.width, sheet.height);
      order.forEach((ch, i) => {
        const own = ch === null ? null : glyphs.get(ch);
        if (!own) return;
        const x0 = (i % 16) * dots;
        const y0 = Math.floor(i / 16) * dots;
        own.rows.forEach((row, y) => {
          [...row].forEach((c, x) => {
            if (c !== '#') return;
            const p = ((y0 + y) * sheet.width + x0 + x) * 4;
            img.data[p] = img.data[p + 1] = img.data[p + 2] = img.data[p + 3] = 255;
          });
        });
      });
      g.putImageData(img, 0, 0);
      return sheet;
    },
  };
}

export const MAP_GLYPHS = makeSet(
  import.meta.glob('../../assets/glyphs/*.txt', { query: '?raw', import: 'default', eager: true }),
  DOTS,
);
export const WORLD_GLYPHS = makeSet(
  import.meta.glob('../../assets/glyphs/world/*.txt', { query: '?raw', import: 'default', eager: true }),
  WORLD_DOTS,
);
export const CP437_GLYPHS = makeSet(
  import.meta.glob('../../assets/glyphs/cp437/cp437.txt', { query: '?raw', import: 'default', eager: true }),
  WORLD_DOTS,
);

// 主地圖畫得出這個字嗎：生物的名字查自己畫的那套，其他（地形、物件、標記）查 CP437
export const isMapGlyph = (ch) => MAP_GLYPHS.has(ch) || CP437_GLYPHS.has(ch);

// 主地圖那套的捷徑
export const GLYPHS = MAP_GLYPHS.glyphs;
export const glyphIndex = MAP_GLYPHS.indexOf;
export const glyphCols = MAP_GLYPHS.colsOf;
export const isOwnGlyph = MAP_GLYPHS.has;
