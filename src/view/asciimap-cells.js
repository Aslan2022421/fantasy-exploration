// 世界地圖（M）的奇幻 ASCII 畫法：每一格地圖字代表世界的一塊（附近：3×3 格；總覽：一區），這裡決定那一塊畫什麼字、什麼顏色。
// 只看世界（不碰畫布），可以在 Node 裡測。
// 路最後連成單線框字（joinRoads：─ │ ┌ ┼ …，接進聚落）
// 附近的一塊，照優先順序取：聚落（牆 # 、建築 ⌂、田 √、街道 ·）> 據點的建物（照物件的字）> 橋 > 路 >
//   水一半以上（深水 ≈、淺水與河 ~、沼澤 ~ 墨綠）> 樹（照樹種的字）> 山（▲，積雪白）> 生態覆蓋（照草地的字）> 地面（沙 ∙、其餘空白或淡淡的 .）
// 總覽的一區：水多是海 ≈，山多是山 ▲，否則照周圍九區投票的生態（照 DF 的 Map legend：針葉林 ↑ ↨、闊葉林 ♠ ♣、
//   熱帶林 Γ ♠、草原 . ⁿ、稀樹草原 "、濕地 " ⁿ、沙漠 ~ ≈、凍原 ∙），有大道經過畫路，
//   聚落照 DF：村莊 =、城鎮 +、城市 *、堡壘與要塞 ◙

import { GEO } from '../world/geography.js';
import { LAND } from '../world/landform.js';
import { hash01 } from '../world/noise.js';
import { MAIN } from '../world/roads.js';
import { GROUND } from './glyphs.js';

// 世界地圖的顏色照 DF 的 16 色（data/init/colors.txt）
export const INK = {
  bg: '#000000',
  wall: '#c0c0c0',
  building: '#d79b2d',
  crops: '#ffe117',
  road: '#d79b2d',
  deep: '#207df1',
  shallow: '#71bbb0',
  swamp: '#a2dc34',
  mountain: '#a0a0a0',
  snow: '#ffffff',
  ground: '#a0a0a0',
  sand: '#ffe117',
  village: '#ffe117',
  town: '#a73cd5',
  city: '#e811ff',
  fort: '#c0c0c0',
  nest: '#ff113a',
  forest: '#a2dc34',
  grass: '#13fd65',
  tundra: '#a0a0a0',
};

// 生態在地圖上的字（照 DF 的 Map legend，兩種字的照座標雜湊挑）與顏色
const BIOME_GLYPH = {
  taiga: { ch: ['↑', '↨'], fg: INK.forest },
  'moss-forest': { ch: ['↑', '↨'], fg: INK.forest },
  'temperate-forest': { ch: ['♠', '♣'], fg: INK.forest },
  'temperate-rainforest': { ch: ['"', 'ⁿ'], fg: INK.grass },
  rainforest: { ch: ['Γ', '♠'], fg: INK.forest },
  grassland: { ch: ['.', 'ⁿ'], fg: INK.grass },
  savanna: { ch: ['"'], fg: INK.grass },
  desert: { ch: ['~', '≈'], fg: INK.sand },
  tundra: { ch: ['∙'], fg: INK.tundra },
};

// 附近：世界格 (x, y) 起、n×n 的一塊。回傳 { ch, fg }
export function regionCell(world, data, x, y, n) {
  let water = 0;
  let deep = 0;
  let swamp = 0;
  let mount = 0;
  let snow = 0;
  let tree = null;
  let road = false;
  let bridge = null;
  let site = null;
  let nestObj = null;
  const cover = new Map();
  let sand = 0;
  for (let j = 0; j < n; j++)
    for (let i = 0; i < n; i++) {
      const X = x + i;
      const Y = y + j;
      if (!world.inside(X, Y)) continue;
      const s = world.settleAt?.(X, Y);
      if (s?.inside) {
        const code = s.settle.layout.grid[Y - s.settle.y0][X - s.settle.x0];
        const rank = settleRank(code, data.settlements[s.settle.kind]);
        if (rank && (!site || rank.p > site.p)) site = rank;
      }
      const o = world.objectAt(X, Y);
      const def = o >= 0 ? data.objects[o] : null;
      if (def?.bridge) bridge = def;
      const nest = world.nestAt?.(X, Y);
      if (nest?.inside && def && !def.gather && !nestObj) nestObj = def;
      if (def?.trunk && !tree) tree = def;
      if (data.surfaces[world.surfaceAt(X, Y)]?.id === 'road') road = true;
      const w = world.waterAt(X, Y);
      if (w >= 0) {
        water++;
        const st = data.waters[w].style;
        if (st === 'deep') deep++;
        if (st === 'swamp') swamp++;
      }
      if (data.landforms[world.landformAt(X, Y)]?.style === 'mountain') mount++;
      const sf = data.surfaces[world.surfaceAt(X, Y)];
      if (sf?.id === 'snow' || sf?.style === 'ice') snow++;
      if (sf?.style === 'sand') sand++;
      const k = world.coverAt(X, Y);
      if (k >= 0) cover.set(k, (cover.get(k) ?? 0) + 1);
    }
  const half = (n * n) / 2;
  if (site) return { ch: site.ch, fg: site.fg, joint: true };
  if (nestObj) return { ch: nestObj.glyph, fg: INK.nest };
  if (bridge) return { ch: bridge.glyph, fg: INK.road, road: true, keep: true };
  if (road) return { ch: '·', fg: INK.road, road: true };
  if (water >= half) {
    if (swamp >= water / 2) return { ch: '~', fg: INK.swamp };
    return deep >= water / 2 ? { ch: '≈', fg: INK.deep } : { ch: '~', fg: INK.shallow };
  }
  if (tree) return { ch: tree.glyph, fg: tree.color };
  // 山都是 ▲：主地圖的山坡、山峰也用這個字，一幅圖只有一個意思
  if (mount >= half) return { ch: '▲', fg: snow >= half ? INK.snow : INK.mountain };
  if (cover.size) {
    const [k] = [...cover.entries()].sort((a, b) => b[1] - a[1])[0];
    const c = data.covers[k];
    // 草地的字跟主地圖一樣：DF 的四個草地字照座標挑一個，種類靠顏色分
    return { ch: GROUND[Math.floor(hash01(world.seed, x, y, 8810) * GROUND.length)], fg: c.color };
  }
  if (snow >= half) return { ch: '.', fg: INK.snow };
  // 沙地照 DF 一律 ≈ ~（棕或黃）
  if (sand >= half) return { ch: hash01(world.seed, x, y, 8802) < 0.5 ? '≈' : '~', fg: INK.sand };
  return { ch: hash01(world.seed, x, y, 8800) < 0.25 ? '.' : ' ', fg: INK.ground };
}

// 聚落裡一格的代碼 → 地圖字（p 是優先順序，一塊裡取最大的）
function settleRank(code, def) {
  if (code === 'keep') return null;
  if (code === def.wall || code.endsWith('-tower')) return { p: 5, ch: '#', fg: INK.wall };
  if (code === 'rampart-rock') return { p: 5, ch: '▓', fg: INK.mountain }; // 堡壘兩翼的山壁
  if (
    [
      'house',
      'house-timber',
      'house-plaster',
      'house-stone',
      'barn',
      'smithy',
      'hall',
      'temple',
      'barracks',
      'inn',
      'tavern',
      'market',
      'castle',
    ].includes(code)
  )
    return { p: 4, ch: '⌂', fg: INK.building };
  if (code === 'crops') return { p: 3, ch: '√', fg: INK.crops };
  if (['road', 'outroad', 'town-well', 'stall', 'fort-gate'].includes(code)) return { p: 2, ch: '·', fg: INK.road };
  return { p: 1, ch: ' ', fg: INK.ground };
}

// 路連成線：看上下左右哪幾格也是路（或聚落），換成單線框字（─ │ ┌ ┼ …）；橋保留自己的字。cells 是 n×n 的陣列
const LINES = ['·', '│', '─', '└', '│', '│', '┌', '├', '─', '┘', '─', '┴', '┐', '┤', '┬', '┼'];
export function joinRoads(cells, n) {
  const linked = (i, j) => i >= 0 && j >= 0 && i < n && j < n && (cells[j * n + i].road || cells[j * n + i].joint);
  for (let j = 0; j < n; j++)
    for (let i = 0; i < n; i++) {
      const c = cells[j * n + i];
      if (!c.road || c.keep) continue;
      const bits =
        (linked(i, j - 1) ? 1 : 0) |
        (linked(i + 1, j) ? 2 : 0) |
        (linked(i, j + 1) ? 4 : 0) |
        (linked(i - 1, j) ? 8 : 0);
      c.ch = LINES[bits];
    }
  return cells;
}

// 總覽上聚落的字（照 DF 的 Map legend）
export const SETTLE_GLYPH = {
  village: { ch: '=', fg: INK.village },
  town: { ch: '+', fg: INK.town },
  city: { ch: '*', fg: INK.city },
  fort: { ch: '◙', fg: INK.fort },
  fortress: { ch: '◙', fg: INK.fort },
};

// 總覽：每一區一個字。回傳 (zx, zy) → { ch, fg }（第一次呼叫時整個算好）
export function zoneCells(world, data) {
  const geo = world.geography;
  const Zc = world.zoneSize / GEO.cell; // 一區幾個粗格
  const S = 4; // 每區取 S×S 個粗格
  const ZW = world.zonesX;
  const ZH = world.zonesY;
  const nb = data.biomes.length;
  const count = new Int32Array(ZW * ZH * nb);
  const stats = [];
  for (let zy = 0; zy < ZH; zy++)
    for (let zx = 0; zx < ZW; zx++) {
      let water = 0;
      let deep = 0;
      let mount = 0;
      let high = 0;
      for (let sy = 0; sy < S; sy++)
        for (let sx = 0; sx < S; sx++) {
          const gx = Math.floor(zx * Zc + ((sx + 0.5) * Zc) / S);
          const gy = Math.floor(zy * Zc + ((sy + 0.5) * Zc) / S);
          const i = gy * geo.W + gx;
          const h = geo.elev[i];
          if (h < LAND.water) {
            water++;
            if (h < LAND.water - LAND.deepDepth) deep++;
            continue;
          }
          if (h > LAND.mountain) {
            mount++;
            if (h > LAND.mountain + 0.15) high++;
            continue;
          }
          const { t, w } = world.climateAt(gx * GEO.cell + 4, gy * GEO.cell + 4, h);
          count[(zy * ZW + zx) * nb + world.biomeIndexOf(t, w)]++;
        }
      stats.push({ water, deep, mount, high });
    }
  const mainRoad = new Set();
  for (const s of world.roads?.segments ?? [])
    if (s.kind === MAIN) mainRoad.add(Math.floor(s.ay / world.zoneSize) * ZW + Math.floor(s.ax / world.zoneSize));
  const n = S * S;
  const out = [];
  for (let zy = 0; zy < ZH; zy++)
    for (let zx = 0; zx < ZW; zx++) {
      const z = zy * ZW + zx;
      const st = stats[z];
      const kind = world.settlementKind?.(zx, zy);
      let cell;
      if (SETTLE_GLYPH[kind]) cell = { ...SETTLE_GLYPH[kind], joint: true };
      else if (st.water >= n * 0.6)
        cell = st.deep >= st.water / 2 ? { ch: '≈', fg: INK.deep } : { ch: '~', fg: INK.shallow };
      else if (st.mount >= (n - st.water) * 0.35) cell = { ch: '▲', fg: st.high > 3 ? INK.snow : INK.mountain };
      else if (mainRoad.has(z)) cell = { ch: '·', fg: INK.road, road: true };
      else {
        // 生態：周圍九區投票（自己兩票），一區一區交錯的棋盤收成一大片
        const votes = new Float64Array(nb);
        for (let dy = -1; dy <= 1; dy++)
          for (let dx = -1; dx <= 1; dx++) {
            const nx = zx + dx;
            const ny = zy + dy;
            if (nx < 0 || ny < 0 || nx >= ZW || ny >= ZH) continue;
            for (let b = 0; b < nb; b++) votes[b] += count[(ny * ZW + nx) * nb + b] * (dx || dy ? 1 : 2);
          }
        let best = 0;
        for (let b = 1; b < nb; b++) if (votes[b] > votes[best]) best = b;
        const g = BIOME_GLYPH[data.biomes[best].id] ?? { ch: ['.'], fg: INK.ground };
        cell = { ch: g.ch[Math.floor(hash01(world.seed, zx, zy, 8811) * g.ch.length)], fg: g.fg };
      }
      out.push(cell);
    }
  return (zx, zy) => out[zy * ZW + zx];
}
