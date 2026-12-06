// 追蹤足跡（design/FREEBUFF.md 第 8 題）：查看地面時，追蹤 1 級起寫出附近有幾群生物與方向，每 5 級多一筆。
// 只借現在的生物位置（不另外記腳印）：離得最近的一群先寫，同一群只寫一次。數字都是暫定。

import { DATA } from '../data/load.js';

export const TRACK_RANGE = 20; // 只看這麼遠以內的生物
const DIRS = ['東', '東北', '北', '西北', '西', '西南', '南', '東南'];

// 這條技能能寫幾筆：沒練就是 0，1～4 級一筆，之後每 5 級多一筆
export const trackCount = (level = 0) => (level > 0 ? 1 + Math.floor(level / 5) : 0);

// 八方向：東是 0、往北每 45 度一格
export function direction(dx, dy) {
  const i = Math.round(Math.atan2(-dy, dx) / (Math.PI / 4));
  return DIRS[(i + 8) % 8];
}

// 地上看得到什麼：{ text, count } 或 null。只看活著的群，離太遠不寫
export function tracksAt(world, x, y, level = 0) {
  const count = trackCount(level);
  if (!count || !world.herdsNear) return null;
  const seen = new Set();
  const found = [];
  for (const { herd, near } of world.herdsNear(x, y, TRACK_RANGE)) {
    if (seen.has(herd.id) || near.d <= 0) continue;
    const alive = world.liveMembers ? world.liveMembers(herd).length : herd.members.length;
    if (!alive) continue;
    seen.add(herd.id);
    found.push({ d: near.d, herd, near, alive });
  }
  if (!found.length) return null;
  found.sort((a, b) => a.d - b.d);
  const lines = found.slice(0, count).map(({ d, herd, near, alive }) => {
    const name = DATA.species[herd.species]?.name ?? '生物';
    return `往${direction(near.x - x, near.y - y)} ${d} 格有${name}（一群 ${alive} 隻）`;
  });
  return { text: `地上的足跡：${lines.join('；')}。`, count: lines.length };
}
