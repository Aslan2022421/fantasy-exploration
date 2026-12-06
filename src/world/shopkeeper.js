// 店主（聚落 NPC）：每座聚落一個，站在自己店裡櫃檯（桌子）旁邊。名字、位置只由種子與圖樣算出來，
// 不寫紀錄、不進存檔；id 是「聚落#shop」，人口怎麼變都還是同一個人。
// 營業時間 08:00～18:00（暫定）：時間之外不交易，店主照樣站在店裡。
// T 只在店主旁邊或店裡才開得了；一般村民不能交易

import { hash01 } from './noise.js';
import { minuteOfDay } from './rules.js';

export const SHOP = { open: 8 * 60, close: 18 * 60 };

// 店現在開著嗎：早上八點到傍晚六點
export function shopOpen(time) {
  const m = minuteOfDay(time);
  return m >= SHOP.open && m < SHOP.close;
}

const cache = new WeakMap(); // 圖樣 → 店主（同一個圖樣算一次）

// 這座聚落的店主（npc 物件）；沒有店（堡壘、要塞、舊存檔）回 null
export function shopkeeperOf(seed, data, s) {
  const shop = s.layout.shops?.[0];
  if (!shop) return null;
  let keeper = cache.get(s.layout);
  if (keeper) return keeper;
  const parts = data.races[data.raceIndex.get('human')]?.villager?.names ?? [['無'], ['名']];
  const pick = (list, salt) => list[Math.floor(hash01(seed, s.x0, s.y0, salt) * list.length)];
  const at = { x: s.x0 + shop.keeper.i, y: s.y0 + shop.keeper.j };
  keeper = {
    npc: true,
    id: `npc:${s.id}#shop`,
    villager: {
      id: `${s.id}:shop`,
      name: `${pick(parts[0], 9450)}${pick(parts[1], 9451)}`,
      race: 'human',
      role: 'merchant',
      roleName: data.settlements[s.kind]?.id === 'village' ? '雜貨商' : '商人',
      home: -1,
      bed: 0,
      i: -1,
    },
    settle: s,
    member: at,
    cells: [at],
  };
  cache.set(s.layout, keeper);
  return keeper;
}

// 冒險者現在能不能跟店主交易：要在一座聚落裡、貼著店主或在店內、而且店開著
// 回傳 { settle, keeper, inside, near, open, canTrade, reason: 'settle'|'shop'|'closed'|'far'|null }
export function shopAccess(world, data, state) {
  const p = state.player;
  const at = world.settleAt?.(p.x, p.y);
  const settle = at?.inside ? at.settle : null;
  if (!settle) return { reason: 'settle' };
  const keeper = shopkeeperOf(world.seed, data, settle);
  if (!keeper) return { settle, reason: 'shop' };
  const shop = settle.layout.shops[0];
  const inside = shop.cells.some((c) => settle.x0 + c.i === p.x && settle.y0 + c.j === p.y);
  const near = Math.max(Math.abs(keeper.member.x - p.x), Math.abs(keeper.member.y - p.y)) <= 1;
  const open = shopOpen(state.time);
  const canTrade = open && (inside || near);
  return { settle, keeper, inside, near, open, canTrade, reason: open ? (canTrade ? null : 'far') : 'closed' };
}
