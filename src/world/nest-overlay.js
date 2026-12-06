// 世界加上「據點現在的樣子」：中心圖樣在生成時就蓋進物件層（terrain.js），不會變；
// 會變的是周圍換色的範圍（跟著狀態裡的隱藏人口）與寶箱開了沒，記在遊戲狀態的 nests，這裡疊上去。
// nests：{ 據點 id: { pop 人口, size 外面那群出來幾隻, rolledAt 上次擲對抗, clearedAt 清光的時間, opened 寶箱開了 } }，
// 還沒動過的據點不在裡面，照種子算開局的人口（nests.js 的 startPop）。
// 範圍內只換顏色與覆蓋（堡壘是碎石、墓地是光禿的泥土、沼澤是泥土長蘆葦），不改能不能走

import { gapToNest, NEST, rangeOf, tagOf } from './nests.js';
import { hash01 } from './noise.js';

const SPILL = NEST.rangeBase + NEST.rangeSpan; // 範圍最多伸出圖樣這麼多格
const DARK = 0.6; // dark 的據點範圍裡，顏色壓暗成幾成
const DARK_INSIDE = 0.7; // 陰暗的沼澤圖樣裡

export function withNests(world, data, getNests, getDoors = () => ({})) {
  const GRAVEL = data.surfaceIndex.get('gravel');
  const DIRT = data.surfaceIndex.get('dirt');
  const REEDS = data.coverIndex.get('reeds');
  const ROAD = data.surfaceIndex.get('road');
  const CHEST = data.objectIndex.get('nest-chest');
  const CHEST_OPEN = data.objectIndex.get('nest-chest-open');
  const STONE_DOOR = data.objectIndex.get('stone-door');

  // 據點現在的狀態（沒動過的照開局）
  function nestState(id) {
    const n = world.nestById(id);
    const s = getNests()[id] ?? {};
    return {
      pop: s.pop ?? n.pop0,
      size: s.size ?? null,
      rolledAt: s.rolledAt ?? null,
      clearedAt: s.clearedAt ?? null,
      opened: !!s.opened,
    };
  }
  const defOf = (n) => data.nests[n.kind];
  const rangeNow = (n) => rangeOf(nestState(n.id).pop, defOf(n).popMax);

  // 這格屬於哪個據點：{ nest, inside（在圖樣裡）, d（離圖樣外緣幾格）} 或 null。
  // 圖樣一定在自己那一區裡，範圍最多伸出 SPILL 格，所以只有靠近區界的格子要看隔壁區
  function nestAt(x, y) {
    if (!world.inside(x, y)) return null;
    const zs = world.zoneSize;
    const zx = Math.floor(x / zs);
    const zy = Math.floor(y / zs);
    const lx = x - zx * zs;
    const ly = y - zy * zs;
    const xs = [zx, ...(lx < SPILL ? [zx - 1] : []), ...(lx >= zs - SPILL ? [zx + 1] : [])];
    const ys = [zy, ...(ly < SPILL ? [zy - 1] : []), ...(ly >= zs - SPILL ? [zy + 1] : [])];
    for (const ny of ys)
      for (const nx of xs) {
        const n = world.nestOf(nx, ny);
        if (!n) continue;
        const d = gapToNest(n, x, y);
        if (d === 0) return { nest: n, inside: true, d };
        if (d <= rangeNow(n)) return { nest: n, inside: false, d };
      }
    return null;
  }

  // 範圍裡（圖樣外、沒有水）的格子換成什麼：{ s 材質, k 覆蓋（-1 沒有）} 或 null（dark 的據點保留原本的地形）
  function ringLook(x, y) {
    const at = nestAt(x, y);
    // 路照舊是路；採集改過地表的格子（礦坑挖空的碎石地）照改過的
    if (!at || at.inside || world.waterAt(x, y) >= 0 || world.surfaceAt(x, y) === ROAD) return null;
    if (world.changeAt?.(x, y)?.s != null) return null;
    const ground = defOf(at.nest).ground;
    if (ground === 'dark') return null;
    if (ground === 'gravel') return { s: GRAVEL, k: -1 };
    if (ground === 'bare') return { s: DIRT, k: -1 };
    return { s: DIRT, k: hash01(world.seed, x, y, 9101) < 0.3 ? REEDS : -1 };
  }

  const surfaceAt = (x, y) => ringLook(x, y)?.s ?? world.surfaceAt(x, y);
  const opened = (x, y) => {
    const at = nestAt(x, y);
    return at?.inside && at.nest.chest.x === x && at.nest.chest.y === y && nestState(at.nest.id).opened;
  };
  const objectAt = (x, y) => {
    const o = world.objectAt(x, y);
    return o === CHEST && opened(x, y) ? CHEST_OPEN : o;
  };
  // 墓室的石門：{ x, y, nest, key, open } 或 null；開過的記在狀態的 doors（doors.js）
  function doorAt(x, y) {
    if (world.objectAt(x, y) !== STONE_DOOR) return null; // 先看字，免得每格都去翻附近的區
    const at = nestAt(x, y);
    if (!at?.inside) return null;
    const key = `${x},${y}`;
    return { x, y, nest: at.nest.id, key, open: !!getDoors()[key]?.open };
  }

  return {
    ...world,
    nestAt,
    nestState,
    // 據點的範圍半徑（從圖樣外緣量）與標籤
    nestRange: rangeNow,
    nestTag: (n) => tagOf(nestState(n.id).pop, defOf(n).popMax),
    // (x, y) 在不在某個據點的圖樣或範圍裡（動物遊蕩時避開）
    inNestArea: (x, y) => !!nestAt(x, y),
    // 這格的顏色壓暗成幾成（1 是不壓）：dark 的據點範圍裡壓暗；陰暗的沼澤連圖樣裡也壓暗
    tintAt(x, y) {
      const at = nestAt(x, y);
      if (!at || defOf(at.nest).ground !== 'dark') return 1;
      if (!at.inside) return DARK;
      return defOf(at.nest).layout === 'swamp' ? DARK_INSIDE : 1;
    },
    surfaceAt,
    objectAt,
    doorAt,
    // 上鎖的門擋路（走路、尋路都看這個）
    groundPassable(x, y) {
      const d = doorAt(x, y);
      return d && !d.open ? false : world.groundPassable(x, y);
    },
    groundAt: (x, y) => ringLook(x, y)?.s ?? world.groundAt(x, y),
    coverAt(x, y) {
      const r = ringLook(x, y);
      return r ? r.k : world.coverAt(x, y);
    },
    cell(x, y) {
      const c = world.cell(x, y);
      if (!c) return c;
      const at = nestAt(x, y);
      if (!at) return c;
      const r = at.inside ? null : ringLook(x, y);
      const o = objectAt(x, y);
      return {
        ...c,
        ...(r ? { surface: data.surfaces[r.s], cover: r.k < 0 ? null : data.covers[r.k] } : {}),
        object: o < 0 ? null : data.objects[o],
        door: doorAt(x, y),
        nest: at,
      };
    },
  };
}
