// 每種地形與物件在畫面上的顏色：照 DF 的 16 色（使用者電腦上 DF 的 data/init/colors.txt），先算好表，畫的時候直接查。
// DF 沒有明暗級數、也沒有交界柔化：一種材質一個顏色，地面底色一律黑。
// 顏色種類有上限（地形數＋物件數），字元表的染色快取（tiles.js 一種顏色一張，用到才染）不會無限長大

import { Color } from 'rot-js';

// DF 的 16 色
export const DF = {
  black: '#000000',
  blue: '#207df1',
  green: '#a2dc34',
  cyan: '#71bbb0',
  red: '#ff113a',
  magenta: '#a73cd5',
  brown: '#d79b2d',
  darkgray: '#a0a0a0',
  gray: '#c0c0c0',
  lightblue: '#8c66ff',
  lightgreen: '#13fd65',
  lightcyan: '#12fecf',
  lightred: '#ff7111',
  lightmagenta: '#e811ff',
  yellow: '#ffe117',
  white: '#ffffff',
};
const DF_LIST = Object.values(DF);
export const BG = DF.black; // 地面底色一律黑

// 最接近的 DF 顏色（RGB 距離）：資料的顏色都已經換成這 16 色，這裡給沒換到的資料用
export function nearestDf(hex) {
  const c = Color.fromString(hex);
  let best = DF_LIST[0];
  let bd = Number.POSITIVE_INFINITY;
  for (const v of DF_LIST) {
    const d = Color.fromString(v);
    const s = (c[0] - d[0]) ** 2 + (c[1] - d[1]) ** 2 + (c[2] - d[2]) ** 2;
    if (s < bd) {
      bd = s;
      best = v;
    }
  }
  return best;
}

function scale(rgb, f) {
  return Color.toHex(rgb.map((c) => Math.max(0, Math.min(255, Math.round(c * f)))));
}

// 把顏色調暗 f 倍；結果快取起來
const dimCache = new Map();
export function dimColor(hex, f) {
  const key = `${hex}:${f}`;
  let out = dimCache.get(key);
  if (!out) {
    out = scale(Color.fromString(hex), f);
    dimCache.set(key, out);
  }
  return out;
}

// 兩個顏色混合：f 是 b 佔幾成
export function mixColor(a, b, f) {
  return Color.toHex(Color.interpolate(Color.fromString(a), Color.fromString(b), f));
}

// 回傳 { fg }：fg 是 [地形編號] → 顏色。底色一律黑（shades.js 的 BG）
export function buildShadeTable(terrains) {
  return { fg: terrains.map((t) => nearestDf(t.color)) };
}

// 物件的字元色：[物件編號] → 顏色
export function buildObjectShades(objects) {
  return objects.map((o) => nearestDf(o.color));
}
