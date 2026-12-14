// 畫地圖區：每一格長什麼樣子（字、字色、底色）在這裡決定，一格一字的畫法與相機交給 gridview.js。
// 字形看四層（glyphs.js），顏色查 shades.js 先算好的表；亮度是生成時算好的級數（陸地看高度層＋坡向，水看深度）

import { PART_DARK, PART_LIT, PART_MID, PART_TRUNK } from '../world/footprint.js';
import { footprintSize } from '../world/herds.js';
import { lookAt } from './glyphs.js';
import { createGridView } from './gridview.js';
import { mountainRingFactor } from './perspective.js';
import { averageColor, buildObjectShades, buildShadeTable, dimColor, mixColor } from './shades.js';

const PART_FACTOR = { [PART_MID]: 1, [PART_LIT]: 1.25, [PART_DARK]: 0.65 }; // 樹冠右上亮、左下暗
const MOUNTAIN_TINT = 0.5; // 山上的樹顏色往腳下材質靠幾成
const SOFTEN = 0.6; // 交界的底色往周圍平均靠幾成
const ROCK_INK = 0.65; // 山上岩石、碎石字元的亮度
// 山坡兩面：光從右上照，東坡（坡向 \，西邊高）是受光面、西坡（坡向 /，東邊高）是背光面；
// 兩種都畫 ▲，靠亮度分，一座山看得出亮暗兩面
const FACE = { '/': 0.6, '\\': 1.05 };
// 貼地資源（矮叢、草本）還能採時微微發亮、採過壓暗
const GLOW = 1.3;
const PICKED = 0.5;
const ACCENT = 0.7; // 礦坑圖樣裡的點綴字（accent）比主體暗多少
const MINE_BG = 0.12; // 礦坑佔的格子，底色往大類顏色靠幾成
// 雙線框：上 1、右 2、下 4、左 8 有牆時用哪個字（只有一邊有牆時畫成直線或橫線）
const BOX = ['■', '║', '═', '╚', '║', '║', '╔', '╠', '═', '╝', '═', '╩', '╗', '╣', '╦', '╬'];
const BOX1 = ['■', '│', '─', '└', '│', '│', '┌', '├', '─', '┘', '─', '┴', '┐', '┤', '┬', '┼']; // 單線

export function createWorldView(mapView, world, data) {
  const { objects, surfaces } = data;
  const shades = buildShadeTable(data.palette); // { fg, bg }：[顏色來源][明暗級數]
  const objectFg = buildObjectShades(objects); // [物件][明暗級數]
  const objectFgOn = surfaces.map((s) =>
    buildObjectShades(objects.map((o) => ({ ...o, color: mixColor(o.color, s.color, MOUNTAIN_TINT) }))),
  );
  const creatureFg = buildObjectShades(data.species); // [物種][明暗級數]
  const villagerRaces = data.races.filter((r) => r.villager);
  const villagerShades = buildObjectShades(villagerRaces.map((r) => ({ color: r.villager.color })));
  const villagerFg = new Map(villagerRaces.map((r, i) => [r.id, villagerShades[i]])); // 種族 → [明暗級數]
  const isGround = objects.map((o) => o.gather?.action === 'pick');
  // 物件本身的亮暗回饋（乘在字色上）
  function feedback(x, y, o) {
    if (isGround[o]) return world.changeAt?.(x, y)?.picked ? PICKED : GLOW;
    return 1;
  }
  const isMountain = data.landforms.map((l) => l.style === 'mountain');
  const isStone = surfaces.map((s) => s.style === 'rock' || s.style === 'gravel');

  const rawBg = (x, y) => shades.bg[world.groundAt(x, y)][world.shadeAt(x, y)];
  // 山地一圈一圈往上變亮，放在字色上；取到 0.05 一級，染色表才不會多出太多種顏色
  const ringInk = (x, y) => Math.round(mountainRingFactor(world.heightAt(x, y)) * 20) / 20;

  // 周圍八格的底色跟自己不一樣時往九格的平均靠，雪線、山的一圈一圈、湖岸才不會是一格一格的方塊
  function softBg(x, y) {
    const own = rawBg(x, y);
    const all = [own];
    let differs = false;
    for (let dy = -1; dy <= 1; dy++) {
      for (let dx = -1; dx <= 1; dx++) {
        if ((!dx && !dy) || !world.inside(x + dx, y + dy)) continue;
        const b = rawBg(x + dx, y + dy);
        if (b !== own) differs = true;
        all.push(b);
      }
    }
    return differs ? mixColor(own, averageColor(all), SOFTEN) : own;
  }

  function groundLook(x, y) {
    const level = world.shadeAt(x, y);
    const { glyph, ink, aspect } = lookAt(world, data, x, y);
    let fg = shades.fg[ink][level];
    if (isMountain[world.landformAt(x, y)]) {
      const face = (aspect && FACE[aspect]) ?? (isStone[world.surfaceAt(x, y)] ? ROCK_INK : 1);
      fg = dimColor(fg, ringInk(x, y) * face);
    }
    // 礦坑佔的格子：地形的底色往大類的顏色靠一點，九格看得出是一整處，亮暗還是跟著腳下的地形
    const o = world.objectAt(x, y);
    const bg = o >= 0 && objects[o].layers ? mixColor(softBg(x, y), objects[o].color, MINE_BG) : softBg(x, y);
    // 陰暗的據點（堡壘的範圍、沼澤）壓暗
    const t = world.tintAt?.(x, y) ?? 1;
    if (t !== 1) return { glyph, fg: dimColor(fg, t), bg: dimColor(bg, t) };
    return { glyph, fg, bg };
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
    const part = world.objectPartAt(x, y);
    const table = isMountain[world.landformAt(x, y)] ? objectFgOn[world.surfaceAt(x, y)] : objectFg;
    const base = table[o][world.shadeAt(x, y)];
    return {
      glyph: joins[o] ? wallGlyph(x, y, o) : objects[o].glyph,
      fg: dimColor(base, PART_FACTOR[part === PART_TRUNK ? PART_MID : part] * feedback(x, y, o)),
    };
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
      const color = villagerFg.get(race);
      return { glyph: `villager-${race}`, fg: color[world.shadeAt(cr.member.x, cr.member.y)], w: 1, h: 1, flip };
    }
    const sp = data.species[cr.species];
    const { w, h } = footprintSize(sp.footprint);
    const level = world.shadeAt(cr.member.x, cr.member.y);
    return { glyph: sp.icon, fg: creatureFg[cr.species][level], w, h, flip };
  }

  // 礦坑的一格：畫資料 pattern 裡這一格的字（accent 的字暗一點）；顏色分大類，不往腳下材質靠
  function mineLook(x, y, o) {
    const def = objects[o];
    const a = world.anchorAt(x, y);
    const glyph = [...(def.pattern[y - a.y] ?? '')][x - a.x] ?? ' ';
    const fg = objectFg[o][world.shadeAt(x, y)];
    return { glyph, fg: def.accent?.includes(glyph) ? dimColor(fg, ACCENT) : fg };
  }

  const view = createGridView(mapView, world, objects, {
    ground: groundLook,
    object: objectLook,
    creature: creatureLook,
  });
  return { ...view, face };
}
