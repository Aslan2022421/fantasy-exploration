import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { DOTS } from './cell.js';
import { GLYPHS, glyphIndex, isOwnGlyph, ORDER, parseGlyphs } from './glyphset.js';

test('字元檔的格式：第一行是字與說明，下面 12 行 # 與 .；行數或字元不對就丟錯', () => {
  const ok = `♣ 闊葉樹\n${'............\n'.repeat(DOTS)}`;
  expect(parseGlyphs(ok)[0]).toMatchObject({ ch: '♣', note: '闊葉樹' });
  expect(() => parseGlyphs(`♣ 少一行\n${'............\n'.repeat(DOTS - 1)}`)).toThrow(/要 12 行/);
  expect(() => parseGlyphs(`♣ 寫錯\n${'.....x......\n'.repeat(DOTS)}`)).toThrow(/不是 12 個/);
});

test('字元表照 CP437 的順序，新字接在後面；畫不出的字回傳 -1', () => {
  expect(glyphIndex('@')).toBe(0x40);
  expect(glyphIndex('♣')).toBe(5);
  expect(glyphIndex('國')).toBe(-1);
  expect(ORDER.length).toBeGreaterThanOrEqual(256);
});

test('物件層的字（物件與它們的圖樣）都是我們自己畫的', () => {
  const missing = new Set();
  for (const o of DATA.objects)
    for (const ch of [o.glyph, ...(o.pattern ?? []).flatMap((r) => [...r])])
      if (ch !== ' ' && !isOwnGlyph(ch)) missing.add(ch);
  expect([...missing].join('')).toBe('');
});

test('地形層的字（四層用到的字、山坡與山峰剪影）都是我們自己畫的', () => {
  const missing = new Set();
  for (const t of DATA.terrains)
    for (const ch of [t.glyph, ...(t.glyphs ?? [])]) if (ch !== ' ' && !isOwnGlyph(ch)) missing.add(ch);
  for (const ch of '/\\^▲') if (!isOwnGlyph(ch)) missing.add(ch);
  expect([...missing].join('')).toBe('');
});

test('山坡的 / \\ 從角到角：山峰剪影一列往左下錯一格，稜線接得起來', () => {
  const s = GLYPHS.get('/').rows;
  expect(s[0].slice(-2)).toBe('##'); // 右上角
  expect(s[DOTS - 1][0]).toBe('#'); // 左下角
  const b = GLYPHS.get('\\').rows;
  expect(b[0].slice(0, 2)).toBe('##');
  expect(b[DOTS - 1][DOTS - 1]).toBe('#');
});

test('框線字的四邊只會在固定的位置有線，相鄰兩格接得起來', () => {
  const box = '─│┌┐└┘├┤┬┴┼═║╔╗╚╝╠╣╦╩╬╪╫╤╥';
  const allowedRows = ['', '5', '3,7']; // 左右兩邊：沒有、單線、雙線
  const allowedCols = ['', '5,6', '3,4,7,8']; // 上下兩邊
  const on = (rows, pick) => [...Array(DOTS).keys()].filter((i) => pick(rows, i) === '#').join(',');
  for (const ch of box) {
    const { rows } = GLYPHS.get(ch);
    expect(allowedRows, `${ch} 左邊`).toContain(on(rows, (r, i) => r[i][0]));
    expect(allowedRows, `${ch} 右邊`).toContain(on(rows, (r, i) => r[i][DOTS - 1]));
    expect(allowedCols, `${ch} 上邊`).toContain(on(rows, (r, i) => r[0][i]));
    expect(allowedCols, `${ch} 下邊`).toContain(on(rows, (r, i) => r[DOTS - 1][i]));
  }
});
