// 地圖上的地名（照舊版）：看得到的聚落與據點，名字寫在範圍上緣正中間；上緣捲出畫面時貼著地圖上緣，
// 整個範圍都捲出去才不寫。地圖縮到最小（每格 12 點）時不寫

// 附近的聚落與據點：[{ name, x0, y0, w, h, nest }]
export function nearbyPlaces(world, data, center, radius) {
  const out = [];
  for (const s of world.settlesNear(center.x, center.y, radius)) out.push({ ...box(s), name: s.name, nest: false });
  for (const n of world.nestsNear(center.x, center.y, radius)) {
    out.push({ ...box(n), name: data.nests[n.kind].name, nest: true });
  }
  return out;
}
const box = (p) => ({ x0: p.x0, y0: p.y0, w: p.w, h: p.h });

export function drawPlaceNames({ ctx, screen, panels, world, data, worldView, cam, player }) {
  const { map, tile, lineHeight, pad } = screen;
  if (tile / screen.scale <= 12) return;
  const radius = Math.ceil(Math.max(map.w, map.h) / tile / 2) + 4;
  for (const pl of nearbyPlaces(world, data, player, radius)) {
    const a = worldView.screenOf(cam, pl.x0, pl.y0);
    const left = map.x + a.vx * tile;
    const top = map.y + a.vy * tile;
    const right = left + pl.w * tile;
    const bottom = top + pl.h * tile;
    if (right < map.x || left > map.x + map.w || bottom < map.y || top > map.y + map.h) continue;
    const cx = Math.max(map.x, left) / 2 + Math.min(map.x + map.w, right) / 2;
    const y = Math.max(map.y + pad, Math.min(top - lineHeight, map.y + map.h - lineHeight));
    panels.mapName(ctx, screen, cx, y, pl.name, pl.nest);
  }
}
