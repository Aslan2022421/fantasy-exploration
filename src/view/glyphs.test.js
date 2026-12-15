import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { ASPECT, cellGlyph, DUNE_STEEP, GROUND, groundGlyph, RELIEF_MIN, reliefGlyph, slopeGlyph } from './glyphs.js';
import { isMapGlyph } from './glyphset.js';

const base = { water: null, surface: 'relief', mountain: false, peak: false, cover: false, slope: 0, a: 0.5 };
const glyphs = (over = {}) => {
  const seen = new Set();
  for (let i = 0; i < 100; i++) seen.add(cellGlyph({ ...base, a: i / 100, ...over }).glyph);
  return seen;
};

test('粗糙地面：平地空著，有起伏的地方從 DF 的四個字裡挑', () => {
  expect(GROUND).toEqual(['.', ',', '`', "'"]);
  expect(reliefGlyph(0, 0.5)).toBe(' ');
  expect(reliefGlyph(RELIEF_MIN - 1, 0.5)).toBe(' ');
  expect(reliefGlyph(RELIEF_MIN, 0)).toBe('.');
  expect(groundGlyph(0)).toBe('.');
  expect(groundGlyph(0.99)).toBe("'");
  expect(glyphs({ slope: 255 })).toEqual(new Set(GROUND));
});

test('山地：山峰是 ▲；其餘照材質，一部分畫 ■、剩下露出粗糙地面', () => {
  const m = { mountain: true, slope: 255 };
  expect(cellGlyph({ ...base, ...m, peak: true })).toEqual({ glyph: '▲', ink: 'surface' });
  expect(glyphs({ ...m, surface: 'rock' })).toEqual(new Set(['■', ',', '`', "'"]));
  expect(glyphs({ ...m, surface: 'gravel' })).toEqual(new Set(['°', ',', '`', "'"]));
});

test('山坡：兩面都畫 ▲，方向另外給（東高西低是 /、西高東低是 \\）；太平、朝南北不畫山坡', () => {
  expect(slopeGlyph(5, 1)).toBe('/');
  expect(slopeGlyph(-5, 1)).toBe('\\');
  expect(slopeGlyph(1, 1)).toBeNull(); // 太平
  expect(slopeGlyph(2, 8)).toBeNull(); // 朝南北
  expect(ASPECT.span).toBe(2);
  const rock = { surface: 'rock', mountain: true, slope: 80, a: 0.9 };
  expect(cellGlyph({ ...rock, aspect: '/' })).toEqual({ glyph: '▲', ink: 'surface', aspect: '/' });
  expect(cellGlyph({ ...rock, aspect: '\\', peak: true })).toEqual({ glyph: '▲', ink: 'surface' });
  expect(cellGlyph({ ...rock, aspect: null }).glyph).not.toBe('▲');
  expect(isMapGlyph('▲')).toBe(true);
});

test('材質：沙地平坦處空白與波紋、坡陡是沙丘 ~；岩石 ■、碎石 °', () => {
  expect(glyphs({ surface: 'sand' })).toEqual(new Set([' ', '-', '~']));
  expect(cellGlyph({ ...base, surface: 'sand', slope: DUNE_STEEP }).glyph).toBe('~');
  expect(glyphs({ surface: 'rock' })).toContain('■');
  expect(glyphs({ surface: 'gravel' })).toContain('°');
});

test('水文：深水每格都畫 ≈；淺水與溪 ~ ≈ 混用；沼澤是 " 與 ⌠；結冰的水是 ∞', () => {
  expect(glyphs({ water: 'deep' })).toEqual(new Set(['≈']));
  expect(glyphs({ water: 'shallow' })).toEqual(new Set(['~', '≈']));
  expect(glyphs({ water: 'swamp' })).toEqual(new Set(['"', '⌠']));
  expect(cellGlyph({ ...base, water: 'swamp' }).ink).toBe('water');
  expect(glyphs({ water: 'shallow', surface: 'ice' })).toEqual(new Set(['∞']));
});

test('去噪：覆蓋只畫一部分，字從四個字挑、顏色取覆蓋那層；水每格都畫', () => {
  expect(cellGlyph({ ...base, cover: true, d: 0, e: 0 })).toEqual({ glyph: '.', ink: 'cover' });
  expect(cellGlyph({ ...base, cover: true, d: 0, e: 0.9 })).toEqual({ glyph: "'", ink: 'cover' });
  expect(cellGlyph({ ...base, cover: true, d: 0.99 }).ink).toBe('surface');
  expect(cellGlyph({ ...base, water: 'shallow', a: 0.2 }).glyph).toBe('~');
  expect(cellGlyph({ ...base, water: 'shallow', a: 0.8 }).glyph).toBe('≈');
  expect(cellGlyph({ ...base, water: 'swamp', a: 0.2 }).glyph).toBe('"');
});

test('疊放順序：水文 > 生態覆蓋 > 山地 > 材質', () => {
  expect(cellGlyph({ ...base, water: 'shallow', cover: true }).ink).toBe('water');
  expect(cellGlyph({ ...base, cover: true, mountain: true, aspect: '/', d: 0, e: 0 })).toEqual({
    glyph: '.',
    ink: 'cover',
  });
  expect(cellGlyph({ ...base, mountain: true, surface: 'gravel', a: 0 }).glyph).toBe('°');
  expect(cellGlyph({ ...base, cover: true, peak: true, mountain: true, d: 0 }).ink).toBe('cover');
});

test('實際資料：四層用到的字元都是我們畫過的，覆蓋的字都是 DF 的四個字', () => {
  for (const t of DATA.terrains) {
    for (const ch of [t.glyph, ...(t.glyphs ?? [])]) if (ch !== ' ') expect(isMapGlyph(ch), `${t.id} ${ch}`).toBe(true);
  }
  for (const c of DATA.covers) expect(GROUND).toContain(c.glyph);
});
