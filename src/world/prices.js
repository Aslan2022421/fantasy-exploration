// 價錢（聚落經濟第一批，數字暫定）：材料照資料的 value 收購；裝備與補給沒有 value，用戰鬥數值換算，
// 免得在 JSON 再補一欄；同一件東西買價固定、賣材料也是固定價（第一批不做談價，交涉下一批才接）。
// 貨源照聚落大小：村莊只賣基本的，城鎮多一點，城市全賣；堡壘、要塞照城鎮（軍需）

// 收購價：一個材料換幾枚錢
export const materialPrice = (m) => Math.max(1, m?.value ?? 1);

// 售價：補給品看回血基礎，武器看傷害骰與命中、破甲，防具看護甲與閃避
export const supplyPrice = (m) => Math.max(2, Math.round(((m?.healBase ?? 6) * 2) / 2) * 2);
export const weaponPrice = (w) =>
  4 + 3 * Math.round((w.dice[0] * (w.dice[1] + 1)) / 2) + 2 * (w.pv ?? 0) + 2 * (w.acc ?? 0);
export const armorPrice = (a) => 6 + 5 * (a.av ?? 0) + 3 * Math.max(0, a.ev ?? 0);

// 各聚落賣什麼（id 見 data/weapon、data/armor、data/material）
const STOCK = {
  village: {
    weapon: ['dagger', 'spear', 'staff', 'shortsword'],
    armor: ['cloth', 'leather', 'shield'],
    supply: ['bandage'],
  },
  town: {
    weapon: ['dagger', 'spear', 'shortsword', 'longsword', 'longbow', 'staff'],
    armor: ['cloth', 'leather', 'scale', 'shield'],
    supply: ['bandage', 'herb-salve'],
  },
  city: {
    weapon: [
      'dagger',
      'spear',
      'shortsword',
      'longsword',
      'battleaxe',
      'greatsword',
      'longbow',
      'heavy-crossbow',
      'staff',
    ],
    armor: ['cloth', 'leather', 'scale', 'chain', 'plate', 'shield'],
    supply: ['bandage', 'herb-salve'],
  },
};
STOCK.fort = STOCK.town;
STOCK.fortress = STOCK.town;

// 這座聚落賣什麼：[{ type: 'weapon'|'armor'|'supply', item, price }]（順序：武器、防具、補給）
export function shopStock(data, kind) {
  const s = STOCK[kind] ?? STOCK.town;
  const out = [];
  for (const id of s.weapon) {
    const w = data.weapons[data.weaponIndex.get(id)];
    if (w) out.push({ type: 'weapon', item: id, price: weaponPrice(w) });
  }
  for (const id of s.armor) {
    const a = data.armors[data.armorIndex.get(id)];
    if (a) out.push({ type: 'armor', item: id, price: armorPrice(a) });
  }
  for (const id of s.supply) {
    const m = data.materials[data.materialIndex.get(id)];
    if (m) out.push({ type: 'supply', item: id, price: supplyPrice(m) });
  }
  return out;
}
