import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { LEGEND } from './asciimap.js';
import { SETTLE_GLYPH } from './asciimap-cells.js';
import { DOTS } from './cell.js';
import {
  CP437_GLYPHS,
  GLYPHS,
  glyphCols,
  glyphIndex,
  isMapGlyph,
  isOwnGlyph,
  MAP_GLYPHS,
  parseGlyphs,
  WORLD_GLYPHS,
} from './glyphset.js';

test('字元檔的格式：第一行是字與說明，下面 12 行 # 與 .；行數或字元不對就丟錯', () => {
  const ok = `♣ 闊葉樹\n${'............\n'.repeat(DOTS)}`;
  expect(parseGlyphs(ok)[0]).toMatchObject({ ch: '♣', note: '闊葉樹' });
  expect(() => parseGlyphs(`♣ 少一行\n${'............\n'.repeat(DOTS - 1)}`)).toThrow(/要 12 行/);
  expect(() => parseGlyphs(`♣ 寫錯\n${'.....x......\n'.repeat(DOTS)}`)).toThrow(/不是 12 個/);
  expect(parseGlyphs(`[dire-wolf] 恐狼\n${'............\n'.repeat(DOTS)}`)[0]).toMatchObject({
    ch: 'dire-wolf',
    note: '恐狼',
  });
});

test('字元表第 0 格是空格（不畫），其他照檔案順序；沒畫的字回傳 -1；寬字佔兩格、不跨列', () => {
  expect(glyphIndex(' ')).toBe(0);
  expect(glyphIndex('hero')).toBeGreaterThan(0);
  expect(glyphIndex('國')).toBe(-1);
  for (const [ch, g] of GLYPHS)
    if (g.cols === 2) {
      const i = glyphIndex(ch);
      expect(i % 16, `${ch} 不跨列`).toBeLessThan(15);
      expect(MAP_GLYPHS.order[i + 1]).toBeNull();
    }
});

test('世界地圖的字都在 8×8 那套裡：生態、水、山、路、聚落、據點的物件、樹、覆蓋、橋、混食性的字母、@、?', () => {
  const chars = new Set([...'↑♣♠"∙.,~≈▲^·│─└┌├┘┴┐┤┬┼#▓⌂√@?']);
  for (const { ch } of Object.values(SETTLE_GLYPH)) chars.add(ch);
  for (const [ch] of LEGEND) chars.add(ch);
  for (const o of DATA.objects) if (o.trunk || o.bridge || !o.gather) chars.add(o.glyph);
  for (const c of DATA.covers) chars.add(c.glyph);
  for (const sp of DATA.species) if (sp.diet === 'omnivore') chars.add(sp.glyph);
  chars.delete(' ');
  const missing = [...chars].filter((ch) => !WORLD_GLYPHS.has(ch));
  expect(missing.join('')).toBe('');
  for (const g of WORLD_GLYPHS.glyphs.values()) expect(g.rows).toHaveLength(WORLD_GLYPHS.dots);
});

test('物件層的字（物件與它們的圖樣）都在 CP437 裡', () => {
  const missing = new Set();
  for (const o of DATA.objects)
    for (const ch of [o.glyph, ...(o.pattern ?? []).flatMap((r) => [...r])])
      if (ch !== ' ' && !CP437_GLYPHS.has(ch)) missing.add(ch);
  expect([...missing].join('')).toBe('');
});

test('地形層的字（四層用到的字、山坡與山峰）都在 CP437 裡', () => {
  const missing = new Set();
  for (const t of DATA.terrains)
    for (const ch of [t.glyph, ...(t.glyphs ?? [])]) if (ch !== ' ' && !CP437_GLYPHS.has(ch)) missing.add(ch);
  for (const ch of '/\\^▲') if (!CP437_GLYPHS.has(ch)) missing.add(ch);
  expect([...missing].join('')).toBe('');
});

test('每個物種的獸形與冒險者的人形都畫了；介面與世界地圖用的字母照舊留在資料裡', () => {
  for (const sp of DATA.species) {
    expect(isOwnGlyph(sp.icon), `${sp.id} 的 ${sp.icon}`).toBe(true);
    expect(sp.glyph).toMatch(/^[A-Za-z]$/);
    // 佔 2×1 格的用寬字，其他用一格的字（放大時才不會被拉長）
    const [w, h] = sp.footprint.split('x').map(Number);
    expect(glyphCols(sp.icon), `${sp.id} 佔 ${sp.footprint}`).toBe(w === 2 * h ? 2 : 1);
  }
  expect(isOwnGlyph('hero')).toBe(true);
  for (const r of DATA.races.filter((x) => x.villager))
    expect(isOwnGlyph(`villager-${r.id}`), `${r.id} 的村民`).toBe(true);
});

test('CP437 那套：253 個字、每個 8×8；主地圖畫得出地形、物件與生物的字', () => {
  expect(CP437_GLYPHS.glyphs.size).toBe(253);
  for (const g of CP437_GLYPHS.glyphs.values()) expect(g.rows).toHaveLength(8);
  expect(isMapGlyph('♣')).toBe(true);
  expect(isMapGlyph('hero')).toBe(true);
  expect(isMapGlyph('國')).toBe(false);
  expect(isOwnGlyph('♣')).toBe(false); // 地形、物件不再用自己畫的字
});
