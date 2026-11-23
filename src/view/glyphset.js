// 我們自己畫的地圖字元：assets/glyphs/*.txt，每個字一段，第一行是「字 說明」，下面 12 行 # 與 .（# 是筆畫）。
// 鍵盤打不出來的字（生物的獸形、冒險者）用名字當鍵：第一行寫「[wolf] 說明」，資料裡用 "wolf" 引用。
// 寬字：每行 24 點，佔字元表相鄰兩格，給佔 2×1 格的生物用，放大蓋滿佔地時不會被橫向拉長。
// 字元表照 CP437 的順序排（0～255），CP437 沒有的字接在後面；還沒重畫的 CP437 字暫時用舊的 8×8 放大頂著（buildSheet）

import { DOTS } from './cell.js';
import { CP437 } from './cp437.js';

// 解析一個字元檔：回傳 [{ ch, note, rows, cols 寬幾格 }]；格式不對直接丟錯（檔名與第幾段寫在訊息裡）
export function parseGlyphs(text, file = '') {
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
    if (rows.length !== DOTS) throw new Error(`${where}：要 ${DOTS} 行，有 ${rows.length} 行`);
    const cols = rows[0].length / DOTS;
    if (cols !== 1 && cols !== 2) throw new Error(`${where}：每行要 ${DOTS} 或 ${DOTS * 2} 點`);
    for (const r of rows)
      if (!new RegExp(`^[#.]{${DOTS * cols}}$`).test(r))
        throw new Error(`${where}：「${r}」不是 ${DOTS * cols} 個 # 或 .`);
    out.push({ ch, note: head.slice(named ? named[0].length : ch.length).trim(), rows, cols });
  });
  return out;
}

const files = import.meta.glob('../../assets/glyphs/*.txt', { query: '?raw', import: 'default', eager: true });

// 字 → { note, rows, cols }；同一個字畫兩次直接丟錯
export const GLYPHS = new Map();
for (const [path, text] of Object.entries(files)) {
  for (const g of parseGlyphs(text, path.split('/').pop())) {
    if (GLYPHS.has(g.ch)) throw new Error(`字元 ${g.ch} 畫了兩次（${path}）`);
    GLYPHS.set(g.ch, g);
  }
}

// 字元表的順序：CP437 的 256 格，再接 CP437 沒有的新字；寬字佔相鄰兩格（不跨列，第二格留 null）
export const ORDER = [...CP437];
for (const [ch, g] of GLYPHS) {
  if (CP437.includes(ch)) continue;
  if (g.cols === 2 && ORDER.length % 16 === 15) ORDER.push(null);
  ORDER.push(ch);
  if (g.cols === 2) ORDER.push(null);
}
const INDEX = new Map();
ORDER.forEach((c, i) => {
  if (c !== null && !INDEX.has(c)) INDEX.set(c, i);
});

// 字 → 字元表的格號；畫不出來（不在表裡）回傳 -1。0 與空白是空格
export function glyphIndex(ch) {
  return INDEX.has(ch) ? INDEX.get(ch) : -1;
}

// 這個字寬幾格（寬字 2，其他 1）
export const glyphCols = (ch) => GLYPHS.get(ch)?.cols ?? 1;

// 這個字是不是我們自己畫的（還沒重畫的回傳 false）
export const isOwnGlyph = (ch) => GLYPHS.has(ch);

// 舊的 8×8 放大成 12 點：第 i 點取原圖第 floor(i×8÷12) 點（筆畫粗細會有 1、2 點的差，過渡用）
const fromOld = (i) => Math.floor((i * 8) / DOTS);

// 做出整張白字透明底的字元表（瀏覽器）：16 格一列，每格 DOTS×DOTS。old 是舊的 CP437 字元表圖片
export function buildSheet(old) {
  const rows = Math.ceil(ORDER.length / 16);
  const sheet = document.createElement('canvas');
  sheet.width = 16 * DOTS;
  sheet.height = rows * DOTS;
  const g = sheet.getContext('2d');
  const img = g.createImageData(sheet.width, sheet.height);
  const src = document.createElement('canvas');
  src.width = old.width;
  src.height = old.height;
  const sg = src.getContext('2d', { willReadFrequently: true });
  sg.drawImage(old, 0, 0);
  const oldData = sg.getImageData(0, 0, old.width, old.height).data;
  const set = (x, y) => {
    const p = (y * sheet.width + x) * 4;
    img.data[p] = img.data[p + 1] = img.data[p + 2] = img.data[p + 3] = 255;
  };
  ORDER.forEach((ch, i) => {
    if (ch === null) return;
    const x0 = (i % 16) * DOTS;
    const y0 = Math.floor(i / 16) * DOTS;
    const own = GLYPHS.get(ch);
    const w = DOTS * (own?.cols ?? 1);
    for (let y = 0; y < DOTS; y++) {
      for (let x = 0; x < w; x++) {
        let on = false;
        if (own) on = own.rows[y][x] === '#';
        else if (i < 256) {
          const ox = (i % 16) * 8 + fromOld(x);
          const oy = Math.floor(i / 16) * 8 + fromOld(y);
          on = oldData[(oy * old.width + ox) * 4 + 3] >= 128;
        }
        if (on) set(x0 + x, y0 + y);
      }
    }
  });
  g.putImageData(img, 0, 0);
  return sheet;
}
