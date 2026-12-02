// 畫面配置：固定 1920×1080 的畫布，整張照整數倍放大到視窗裝得下的最大，置中、四周補黑邊；
// 視窗比畫布小時整張縮小塞進去。1080p 剛好 1 倍、4K 剛好 2 倍。
// 格子預設 24 像素＝12×12 字元表放大 2 倍，介面字 24 像素（Fusion Pixel 12 像素放大 2 倍）。
// 版面（照 Caves of Qud）：
// - 最上面 28 像素一行狀態列（整寬；介面字一行連上下留白是 28 像素）
// - 下面兩條長條（生命、等級與經驗）各 28 像素，跟地圖一樣寬；右邊同高的地方是視窗按鈕列（toolbar）
// - 中間左邊是地圖區 1520×908（每格 24 時約 63×37 格），右邊 400 像素的訊息欄
// - 最下面整寬：28 像素一行（狀態效果｜目標｜按鍵提示），再下面 60 像素的動作列

import { DOTS } from './cell.js';

export const CANVAS = { w: 1920, h: 1080 };
const CELL = 24; // 預設一格（畫布像素）
const TILE_BASE = DOTS; // 字元表一格幾像素
const TEXT_BASE = 12; // Fusion Pixel 的設計格 12 像素
const TEXT = 2; // 介面字放大幾倍
const TOP = 28; // 狀態列高（介面字一行 28 像素）
const BAR = 28; // 一條長條高（生命、等級）
const INFO = 28; // 地圖下面那一行（狀態效果｜目標｜按鍵）
const ACTS = 60; // 最下面的動作列
const SIDE = 400; // 右邊訊息欄寬
export const MAP_AREA = { w: CANVAS.w - SIDE, h: CANVAS.h - TOP - BAR * 2 - INFO - ACTS };

// 地圖縮放：一格是字元表的幾倍，預設 2 倍（24 像素），一次加減 12 像素（12、24、36、48）。
// 地圖區的大小固定，放大時看到的格數變少；文字欄不跟著變
export const MAP_ZOOM = { min: -1, max: 2 };

// 視窗（CSS 像素）與縮放比例 → 畫布放大幾倍（至少 1 倍）
export function canvasScale(cssWidth, cssHeight, dpr) {
  const w = Math.floor(cssWidth * dpr);
  const h = Math.floor(cssHeight * dpr);
  return Math.max(1, Math.floor(Math.min(w / CANVAS.w, h / CANVAS.h)));
}

export function layout(cssWidth, cssHeight, dpr, zoom = 0) {
  const k = canvasScale(cssWidth, cssHeight, dpr);
  const width = CANVAS.w * k;
  const height = CANVAS.h * k;
  const tile = TILE_BASE * k * Math.max(1, CELL / TILE_BASE + zoom);
  const textScale = TEXT * k;
  const pad = 4 * k;
  const lineHeight = (TEXT_BASE + 2) * textScale;
  const mapW = MAP_AREA.w * k;
  const mapH = MAP_AREA.h * k;
  const top = { x: 0, y: 0, w: width, h: TOP * k };
  const hpBar = { x: 0, y: top.h, w: mapW, h: BAR * k };
  const lvBar = { x: 0, y: top.h + BAR * k, w: mapW, h: BAR * k };
  const toolbar = { x: mapW, y: top.h, w: width - mapW, h: BAR * 2 * k };
  const below = top.h + BAR * 2 * k;
  const cols = Math.ceil(mapW / tile);
  const rows = Math.ceil(mapH / tile);
  const map = { x: 0, y: below, w: mapW, h: mapH };
  const side = { x: mapW, y: below, w: width - mapW, h: mapH };
  const info = { x: 0, y: below + mapH, w: width, h: INFO * k };
  const acts = { x: 0, y: info.y + info.h, w: width, h: ACTS * k };
  return {
    dpr,
    scale: k,
    width,
    height,
    tile,
    textScale,
    lineHeight,
    pad,
    cols,
    rows,
    top,
    hpBar,
    lvBar,
    toolbar,
    map,
    side,
    info,
    acts,
  };
}

// 狀態列上直接顯示：地圖區看得到幾×幾整格、一格是畫布的幾像素
export function gridLabel(s) {
  const full = (len) => Math.floor(len / s.tile);
  return `可視 ${full(s.map.w)}×${full(s.map.h)} 格、每格 ${s.tile / s.scale} 像素`;
}

// 畫布在網頁上的大小（CSS 像素）：通常就是實體像素除以縮放比例；
// 視窗比畫布還小時，整張縮小塞進去（這時不是整數倍，會有點糊）
export function cssSize(s, cssWidth, cssHeight) {
  const w = s.width / s.dpr;
  const h = s.height / s.dpr;
  const fit = Math.min(1, cssWidth / w, cssHeight / h);
  return { w: w * fit, h: h * fit };
}
