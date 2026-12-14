// 地面的字形與顏色。字元原則照 DF：一個字元只代表一件事，同語意、不同種類靠顏色分。
// 一格四層都有東西時只畫最上面那層的字元，顏色跟著那一層：
//   水文 > 物件 > 生態覆蓋 > 地貌（山地的山坡、山峰 ▲）> 地表材質 > 粗糙地面
// 物件由 stackview.js 疊上去；這裡管其餘幾層。背景永遠是地面（水或材質）的顏色。
// - 草地與粗糙地面：都從 GROUND 四個字裡照座標雜湊挑，種類靠顏色分（DF 的 GRASS_TILES、
//   CLASSIC_VARIED_GROUND_TILES）；平地空著，坡度 RELIEF_MIN 以上才畫
// - 水文：深水大多空白、偶爾 ≈；淺水與沼澤是 - 與 ~（沼澤墨綠色）；結冰的淺水是冰面 ═
// - 材質：沙地平坦處空白、-、~，坡陡是沙丘 ~；岩石 ■、碎石 °
// - 地貌：山峰（山地裡附近最高的一格）是 ▲；山坡也是 ▲（DF 的坡道），受光面與背光面靠顏色分，
//   朝南北的坡與山頂附近露出材質（雪是粗糙地面、陡坡岩石 ■、緩坡碎石 °）
// - 覆蓋：資料裡一種一律是 .，畫面上從 GROUND 挑（見 cellGlyph）
// 去噪（QUIET）：平原的覆蓋、淺水與沼澤的水紋只畫一部分；山坡的 ▲ 上下至少接著一格才畫（零星的一格不畫）
// 同一種樣子裡挑哪個字，用座標的雜湊決定，畫面不會閃。這裡只算字形，不碰畫布，可以在 Node 裡測

import { hash01 } from '../world/noise.js';
import { mountainRing } from './perspective.js';

// DF 的草地與粗糙地面字：41 種草裡 35 種是 . , ` ' 四個字輪流，裸地也從這四個字挑
export const GROUND = ['.', ',', '`', "'"];
export const RELIEF_MIN = 69; // 坡度到這裡以上才畫粗糙地面，平地空著
// 去噪：覆蓋、淺水與沼澤的水紋各畫幾成；碎石格畫 ° 的比例
export const QUIET = { cover: 0.75, shallow: 0.7, gravel: 0.4 };
export const ROCK_MARK = 0.25; // 岩石格畫 ■ 的比例
export const DUNE_STEEP = 55; // 沙地坡度到這裡以上是沙丘 ~

// 一座山上的草、裸地、覆蓋共用這四個字；a 是這格的雜湊（0～1）
export function groundGlyph(a) {
  return GROUND[Math.min(GROUND.length - 1, Math.floor(a * GROUND.length))];
}

export function reliefGlyph(slope, a) {
  return slope >= RELIEF_MIN ? groundGlyph(a) : ' ';
}

// 水文的字形：style 是水文資料的 style，a 是這格的雜湊（0～1）
export function waterGlyph(style, a) {
  if (style === 'deep') return a < 0.12 ? '≈' : ' ';
  return a < 0.5 ? '-' : '~';
}

// 地表材質的字形
export function surfaceGlyph(style, slope, a) {
  switch (style) {
    case 'sand':
      if (slope >= DUNE_STEEP) return '~'; // 沙丘
      return a < 0.6 ? ' ' : a < 0.85 ? '-' : '~';
    case 'rock':
      return a < ROCK_MARK ? '■' : reliefGlyph(slope, a);
    case 'gravel':
      return a < QUIET.gravel ? '°' : reliefGlyph(slope, a);
    case 'ice':
      return a < 0.4 ? '═' : ' ';
    case 'road':
      return '·';
    case 'floor':
      return '+';
    case 'yard':
      return ' ';
    default:
      return reliefGlyph(slope, a);
  }
}

// 一格（不含物件）的字形與字元顏色。c：{ water（水文 style 或 null）, surface（材質 style）,
// mountain（是不是山地）, peak（是不是山峰）, cover（有沒有覆蓋）, slope,
// a（挑材質字元的雜湊）, aspect（山坡朝向 / 或 \，沒有山坡是 null）,
// d（去噪用的雜湊，沒給當 0：全畫）, e（挑覆蓋字元的雜湊，跟 a 分開）}。
// 回傳 'water' | 'cover' | 'surface' 告訴呼叫的人字元顏色取哪一層；aspect 給顏色分受光、背光面
export function cellGlyph(c) {
  const d = c.d ?? 0;
  if (c.water && c.surface !== 'ice') {
    const quiet = c.water !== 'deep' && d >= QUIET.shallow;
    return { glyph: quiet ? ' ' : waterGlyph(c.water, c.a), ink: 'water' };
  }
  if (c.surface === 'ice') return { glyph: surfaceGlyph('ice', 0, c.a), ink: 'surface' };
  if (c.cover && d < QUIET.cover) return { glyph: groundGlyph(c.e ?? c.a), ink: 'cover' };
  if (c.peak) return { glyph: '▲', ink: 'surface' };
  // DF 的坡道是同一個字，靠亮度分受光的東坡與背光的西坡
  if (c.mountain && c.aspect) return { glyph: '▲', ink: 'surface', aspect: c.aspect };
  return { glyph: surfaceGlyph(c.surface, c.slope, c.a), ink: 'surface' };
}

// 山坡朝哪邊：東邊比西邊高（山的西坡）是 /，西邊比東邊高（東坡）是 \；
// 東西向的高低差不夠明顯（朝南北的坡、山頂附近的平處）回傳 null，照原本的材質。
// 回傳的只是方向，畫出來都是 ▲；高度是 0～255 的整數，隔 span 格量才不會被取整吃掉
export const ASPECT = { span: 2, min: 2, ratio: 0.6 };

export function slopeGlyph(gx, gy) {
  if (Math.abs(gx) < ASPECT.min || Math.abs(gx) < Math.abs(gy) * ASPECT.ratio) return null;
  return gx > 0 ? '/' : '\\';
}

// 只有台階邊（東或西鄰格跟自己不在同一圈）才畫坡；同一圈裡的平處是平台，照原本的材質。
// 一大片同方向的坡因此切成一條條台階線，中間夾著平台
function rawAspect(world, x, y) {
  const ring = mountainRing(world.heightAt(x, y));
  if (mountainRing(world.heightAt(x + 1, y)) === ring && mountainRing(world.heightAt(x - 1, y)) === ring) return null;
  const d = ASPECT.span;
  const gx = world.heightAt(x + d, y) - world.heightAt(x - d, y);
  const gy = world.heightAt(x, y + d) - world.heightAt(x, y - d);
  return slopeGlyph(gx, gy);
}

// 去噪：台階線上下（北或南）至少接著一格坡才畫，零星的一格不畫
function aspectAt(world, x, y) {
  const g = rawAspect(world, x, y);
  if (!g) return null;
  return rawAspect(world, x, y - 1) || rawAspect(world, x, y + 1) ? g : null;
}

// 世界上 (x, y) 那格地面的樣子：{ glyph, ink（字元色，data.palette 的索引）, aspect }
export function lookAt(world, data, x, y) {
  const w = world.waterAt(x, y);
  const s = world.surfaceAt(x, y);
  const k = world.coverAt(x, y);
  const mountain = data.landforms[world.landformAt(x, y)].style === 'mountain';
  const aspect = mountain ? aspectAt(world, x, y) : null;
  const r = cellGlyph({
    water: w >= 0 ? data.waters[w].style : null,
    surface: data.surfaces[s].style,
    mountain,
    aspect,
    peak: world.peakAt(x, y),
    cover: k >= 0,
    slope: world.slopeAt(x, y),
    a: hash01(world.seed, x, y, 103),
    d: hash01(world.seed, x, y, 105),
    e: hash01(world.seed, x, y, 106),
  });
  const base = data.paletteBase;
  const ink = r.ink === 'water' ? base.water + w : r.ink === 'cover' ? base.cover + k : base.surface + s;
  return { glyph: r.glyph, ink, aspect: r.aspect ?? null };
}
