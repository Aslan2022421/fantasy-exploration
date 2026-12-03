import { DATA } from '../data/load.js';

// 起點：起點村莊的廣場（world.js 建世界時把 geography.start 換成那裡）；沒有村莊時是最大那塊陸地上
// 離世界中央最近的地方（geography.js 算好的粗格）。往外一圈一圈找第一個能走的格子
export function startPosition(world) {
  const s = world.geography?.start;
  return passableNear(world, Math.floor(s?.x ?? world.width / 2), Math.floor(s?.y ?? world.height / 2));
}

// 測試模式（網址 ?goto=town 等）：從起點那一區往外一圈一圈找，第一座實際蓋成那一種的聚落（放不下會退一級，
// 所以要生出那一區看），回傳它廣場旁能走的格子；找不到回傳 null。只看排好的種類，排到的區才生
export function testStart(world, kind, maxRing = Math.max(world.zonesX, world.zonesY)) {
  const s = world.geography?.start ?? { x: world.width / 2, y: world.height / 2 };
  const z0 = { zx: Math.floor(s.x / world.zoneSize), zy: Math.floor(s.y / world.zoneSize) };
  for (let r = 0; r <= maxRing; r++)
    for (let dy = -r; dy <= r; dy++)
      for (let dx = -r; dx <= r; dx++) {
        if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
        const zx = z0.zx + dx;
        const zy = z0.zy + dy;
        if (zx < 0 || zy < 0 || zx >= world.zonesX || zy >= world.zonesY) continue;
        if (world.settlementKind(zx, zy) !== kind) continue;
        const settle = world.settleOf(zx, zy);
        if (settle && DATA.settlements[settle.kind]?.id === kind)
          return passableNear(world, settle.plaza.x, settle.plaza.y);
      }
  return null;
}

function passableNear(world, cx, cy) {
  for (let r = 0; r < Math.max(world.width, world.height); r++) {
    for (let dy = -r; dy <= r; dy++) {
      for (let dx = -r; dx <= r; dx++) {
        if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
        if (world.isPassable(cx + dx, cy + dy)) return { x: cx + dx, y: cy + dy };
      }
    }
  }
  return { x: cx, y: cy };
}
