// 畫地圖區：每一格長什麼樣子（字、字色、底色）在這裡決定，一格一字的畫法與相機交給 gridview.js。
// 字形看四層（glyphs.js），顏色查 shades.js 先算好的表：一種材質一個 DF 顏色，地面底色一律黑

import { PART_DARK, PART_LIT, PART_MID, PART_TRUNK } from '../world/footprint.js';
import { footprintSize } from '../world/herds.js';
import { hash01 } from '../world/noise.js';
import { lookAt } from './glyphs.js';
import { createGridView } from './gridview.js';
import { BG, buildObjectShades, buildShadeTable, DF, dimColor, mixColor } from './shades.js';

const PART_FACTOR = { [PART_MID]: 1, [PART_LIT]: 1.25, [PART_DARK]: 0.65 }; // 樹冠右上亮、左下暗
const MOUNTAIN_TINT = 0.5; // 山上的樹顏色往腳下材質靠幾成
// 山坡兩面：光從右上照，東坡（坡向 \，西邊高）是受光面、西坡（坡向 /，東邊高）是背光面；
// 兩種都畫 ▲，靠亮度分，一座山看得出亮暗兩面
const FACE = { '/': 0.6, '\\': 1.05 };
// 採過的矮叢、草本照 DF 畫成棕色（活的綠、枯的或採過的棕）
const PICKED_INK = '#d79b2d';
// 草地四階顏色照 DF：亮綠、綠、黃、棕，由濕到乾（照那一格的濕度，沒有就照雜湊）
const GRASS = [DF.lightgreen, DF.green, DF.yellow, DF.brown];
// 只有草類的覆蓋照濕度換色；苔蘚、花叢、枯木、蘆葦照資料自己的顏色
const GRASS_COVERS = new Set(['fine-grass', 'sparse-grass', 'tall-grass', 'mixed', 'reeds']);
const ACCENT = 0.7; // 礦坑圖樣裡的點綴字（accent）比主體暗多少
// 雙線框：上 1、右 2、下 4、左 8 有牆時用哪個字（只有一邊有牆時畫成直線或橫線）
const BOX = ['■', '║', '═', '╚', '║', '║', '╔', '╠', '═', '╝', '═', '╩', '╗', '╣', '╦', '╬'];
const BOX1 = ['■', '│', '─', '└', '│', '│', '┌', '├', '─', '┘', '─', '┴', '┐', '┤', '┬', '┼']; // 單線

export function createWorldView(mapView, world, data) {
  const { objects, surfaces } = data;
  const shades = buildShadeTable(data.palette); // { fg }：[顏色來源] → DF 顏色
  const objectFg = buildObjectShades(objects); // [物件] → DF 顏色
  const objectFgOn = surfaces.map((s) =>
    buildObjectShades(objects.map((o) => ({ ...o, color: mixColor(o.color, s.color, MOUNTAIN_TINT) }))),
  );
  const creatureFg = buildObjectShades(data.species); // [物種][明暗級數]
  const villagerRaces = data.races.filter((r) => r.villager);
  const villagerShades = buildObjectShades(villagerRaces.map((r) => ({ color: r.villager.color })));
  const villagerFg = new Map(villagerRaces.map((r, i) => [r.id, villagerShades[i]])); // 種族 → [明暗級數]
  const isGround = objects.map((o) => o.gather?.action === 'pick');
  const isMountain = data.landforms.map((l) => l.style === 'mountain');

  // 這一格草的顏色：濕度高是亮綠，越乾越往黃、棕走
  function grassInk(x, y) {
    const w = world.climateAt(x, y, world.heightAt(x, y) / 127.5 - 1).w;
    if (!Number.isFinite(w)) return GRASS[Math.floor(hash01(world.seed, x, y, 107) * GRASS.length)];
    return w >= 0.15 ? GRASS[0] : w >= 0 ? GRASS[1] : w >= -0.15 ? GRASS[2] : GRASS[3];
  }

  function groundLook(x, y) {
    const { glyph, ink, aspect } = lookAt(world, data, x, y);
    const k = world.coverAt(x, y);
    const grass = k >= 0 && ink === data.paletteBase.cover + k && GRASS_COVERS.has(data.covers[k].id);
    let fg = grass ? grassInk(x, y) : shades.fg[ink];
    // 山坡兩面靠亮度分（DF 沒有明暗級數，只有坡向這一項還留著）
    if (isMountain[world.landformAt(x, y)] && aspect) fg = dimColor(fg, FACE[aspect]);
    // 陰暗的據點（堡壘的範圍、沼澤）壓暗
    const t = world.tintAt?.(x, y) ?? 1;
    return { glyph, fg: t === 1 ? fg : dimColor(fg, t), bg: BG };
  }

  // 牆（資料 join）：照上下左右相鄰的牆接成框。雙線（據點的石牆、城鎮的石牆，斷牆、崩牆也算接得上）；
  // 單線（村莊的木牆）只接同樣是單線的牆
  const joins = objects.map((o) => !!o.join);
  const wallish = objects.map((o) => o.join === true || o.id.endsWith('-wall'));
  const single = objects.map((o) => o.join === 'single');
  const isWall = (x, y, kind) => {
    const o = world.objectAt(x, y);
    return o >= 0 && kind[o];
  };
  function wallGlyph(x, y, o) {
    const kind = single[o] ? single : wallish;
    const k =
      (isWall(x, y - 1, kind) ? 1 : 0) |
      (isWall(x + 1, y, kind) ? 2 : 0) |
      (isWall(x, y + 1, kind) ? 4 : 0) |
      (isWall(x - 1, y, kind) ? 8 : 0);
    return (single[o] ? BOX1 : BOX)[k];
  }

  // 物件那格的字與顏色；山上的樹顏色往腳下材質靠
  function objectLook(x, y, o) {
    if (objects[o].layers) return mineLook(x, y, o);
    const glyph = joins[o] ? wallGlyph(x, y, o) : objects[o].glyph;
    if (isGround[o] && world.changeAt?.(x, y)?.picked) return { glyph, fg: PICKED_INK };
    const part = world.objectPartAt(x, y);
    const table = isMountain[world.landformAt(x, y)] ? objectFgOn[world.surfaceAt(x, y)] : objectFg;
    return { glyph, fg: dimColor(table[o], PART_FACTOR[part === PART_TRUNK ? PART_MID : part]) };
  }

  // 朝向：字都面朝右畫，最近一次往左移的生物、村民左右翻過來畫（只是畫面，不進存檔；movers.js 比對動作前後的位置時記）。
  // moves 是附近每一隻 id → 這次左右移了幾格；不在附近的忘掉，集合不會一直長
  const facingLeft = new Set();
  function face(moves) {
    for (const id of facingLeft) if (!moves.has(id)) facingLeft.delete(id);
    for (const [id, dx] of moves) {
      if (dx < 0) facingLeft.add(id);
      else if (dx > 0) facingLeft.delete(id);
    }
  }

  // 生物（一隻）：物種的獸形（資料的 icon）與顏色，放大成佔地的寬 w、高 h 格；亮暗照錨點那格的地形；flip 是面朝左
  function creatureLook(cr) {
    const flip = facingLeft.has(cr.id);
    // 村民（villagers.js）：照種族畫人形（creatures.txt 的 villager-種族），顏色照種族
    if (cr.npc) {
      const race = villagerFg.has(cr.villager.race) ? cr.villager.race : 'human';
      return { glyph: `villager-${race}`, fg: villagerFg.get(race), w: 1, h: 1, flip };
    }
    const sp = data.species[cr.species];
    const { w, h } = footprintSize(sp.footprint);
    return { glyph: sp.icon, fg: creatureFg[cr.species], w, h, flip };
  }

  // 礦坑的一格：畫資料 pattern 裡這一格的字（accent 的字暗一點）；顏色分大類，不往腳下材質靠
  function mineLook(x, y, o) {
    const def = objects[o];
    const a = world.anchorAt(x, y);
    const glyph = [...(def.pattern[y - a.y] ?? '')][x - a.x] ?? ' ';
    const fg = objectFg[o];
    return { glyph, fg: def.accent?.includes(glyph) ? dimColor(fg, ACCENT) : fg };
  }

  const view = createGridView(mapView, world, objects, {
    ground: groundLook,
    object: objectLook,
    creature: creatureLook,
  });
  return { ...view, face };
}
