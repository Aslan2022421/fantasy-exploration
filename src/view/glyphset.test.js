import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { LEGEND } from './asciimap.js';
import { SETTLE_GLYPH } from './asciimap-cells.js';
import { CP437_GLYPHS, isMapGlyph, parseGlyphs } from './glyphset.js';

test('字元檔的格式：第一行是字與說明，下面 8 行 # 與 .；行數或字元不對就丟錯', () => {
  const ok = `♣ 闊葉樹\n${'........\n'.repeat(8)}`;
  expect(parseGlyphs(ok)[0]).toMatchObject({ ch: '♣', note: '闊葉樹' });
  expect(() => parseGlyphs(`♣ 少一行\n${'........\n'.repeat(7)}`)).toThrow(/要 8 行/);
  expect(() => parseGlyphs(`♣ 寫錯\n${'.....x..\n'.repeat(8)}`)).toThrow(/不是 8 個/);
});

test('字元表第 0 格是空格（不畫）；沒畫的字回傳 -1', () => {
  expect(CP437_GLYPHS.indexOf(' ')).toBe(0);
  expect(CP437_GLYPHS.indexOf('@')).toBeGreaterThan(0);
  expect(CP437_GLYPHS.indexOf('國')).toBe(-1);
});

test('世界地圖的字都在 CP437 裡：生態、水、山、路、聚落、據點的物件、樹、覆蓋、橋、混食性的字母、@、?', () => {
  const chars = new Set([...'↑↨♣♠Γ"ⁿ∙.,~≈▲·│─└┌├┘┴┐┤┬┼#▓⌂√=+*◙•@?']);
  for (const { ch } of Object.values(SETTLE_GLYPH)) chars.add(ch);
  for (const [ch] of LEGEND) chars.add(ch);
  for (const o of DATA.objects) if (o.trunk || o.bridge || !o.gather) chars.add(o.glyph);
  for (const c of DATA.covers) chars.add(c.glyph);
  for (const sp of DATA.species) if (sp.diet === 'omnivore') chars.add(sp.glyph);
  chars.delete(' ');
  const missing = [...chars].filter((ch) => !CP437_GLYPHS.has(ch));
  expect(missing.join('')).toBe('');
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

test('生物、村民、冒險者照 DF 一隻一個字，都在 CP437 裡', () => {
  for (const sp of DATA.species) expect(isMapGlyph(sp.glyph), `${sp.id} 的 ${sp.glyph}`).toBe(true);
  for (const r of DATA.races.filter((x) => x.villager))
    expect(isMapGlyph(r.villager.glyph), `${r.id} 的村民 ${r.villager.glyph}`).toBe(true);
  expect(isMapGlyph('@')).toBe(true);
});

test('CP437 那套：253 個字、每個 8×8', () => {
  expect(CP437_GLYPHS.glyphs.size).toBe(253);
  for (const g of CP437_GLYPHS.glyphs.values()) expect(g.rows).toHaveLength(8);
  expect(isMapGlyph('♣')).toBe(true);
  expect(isMapGlyph('國')).toBe(false);
});
