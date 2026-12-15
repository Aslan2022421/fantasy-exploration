import { expect, test } from 'vitest';
import { BG, buildObjectShades, buildShadeTable, DF, dimColor, mixColor, nearestDf } from './shades.js';

const terrains = [
  { id: 'grass', color: '#a2dc34' },
  { id: 'water', color: '#207df1' },
];

test('顏色都落在 DF 的 16 色裡，地面底色一律黑', () => {
  const { fg } = buildShadeTable(terrains);
  const df = new Set(Object.values(DF));
  for (const c of fg) expect(df.has(c)).toBe(true);
  expect(fg[0]).toBe(DF.green);
  expect(fg[1]).toBe(DF.blue);
  expect(BG).toBe('#000000');
});

test('資料的顏色換成最接近的 DF 顏色', () => {
  expect(nearestDf('#a35a3c')).toBe(DF.brown);
  expect(nearestDf('#ffffff')).toBe(DF.white);
  expect(nearestDf('#000000')).toBe(DF.black);
});

test('物件與生物的字色也照 DF 的 16 色', () => {
  const shades = buildObjectShades([{ color: '#d79b2d' }, { color: '#c0c0c0' }]);
  expect(shades).toEqual([DF.brown, DF.gray]);
});

test('混色與調暗：兩端是原色，中間介於兩者', () => {
  expect(mixColor('#000000', '#ffffff', 0)).toBe('#000000');
  expect(mixColor('#000000', '#ffffff', 1)).toBe('#ffffff');
  expect(dimColor('#ffffff', 0.5)).toBe('#808080');
});
