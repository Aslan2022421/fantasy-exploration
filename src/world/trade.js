// 雜貨鋪的買賣（聚落經濟第一批）：賣背包裡的材料（整疊一起賣，照 prices.js 的單價）、
// 買裝備與補給（一次一件）。貨源無限；錢記在狀態的 money，不放 bag（bag 是採來的材料、要跟 stock 對帳）。
// 第二批：價格照聚落的 id 算好感度與談成的折扣（regard.js）；沒給 id 就照原價（測試、舊呼叫）。
// 純函式：回傳要寫進 trade 紀錄的 data 或 { refused }；apply 只照抄結果（game-state.js）

import { materialPrice, shopStock } from './prices.js';
import { buyPrice, sellPrice } from './regard.js';

// 這座聚落現在賣什麼（視窗與買東西共用）
export const stockOf = (data, kind) => shopStock(data, kind);

// 賣：item 是材料 id，整疊賣掉
export function planSell(data, state, item, settleId = null) {
  const n = state.bag?.[item] ?? 0;
  const m = data.materials[data.materialIndex.get(item)];
  if (!n || !m) return { refused: 'materials' };
  const base = materialPrice(m);
  const price = settleId ? sellPrice(base, state, settleId) : base;
  return {
    kind: 'sell',
    item,
    qty: n,
    price,
    money: (state.money ?? 0) + price * n,
    bag: { ...state.bag, [item]: 0 },
    // 賣掉的也算消耗：現存數量跟著扣，採集的上限才不會被賣掉的東西佔著
    stock: { ...state.stock, [item]: Math.max(0, (state.stock?.[item] ?? 0) - n) },
  };
}

// 買：entry 是 stockOf 的一項（price 是原價）；錢不夠回 refused: money
export function planBuy(_data, state, entry, settleId = null) {
  if (!entry) return { refused: 'gone' };
  const price = settleId ? buyPrice(entry.price, state, settleId) : entry.price;
  const money = state.money ?? 0;
  if (money < price) return { refused: 'money' };
  const out = { kind: 'buy', item: entry.item, qty: 1, price, money: money - price };
  if (entry.type === 'supply') {
    return {
      ...out,
      bag: { ...state.bag, [entry.item]: (state.bag?.[entry.item] ?? 0) + 1 },
      stock: { ...state.stock, [entry.item]: (state.stock?.[entry.item] ?? 0) + 1 },
    };
  }
  // 裝備進背包（耐久的格子跟著加一格 0）
  const items = [...(state.hero.items ?? []), entry.item];
  const itemWear = [...(state.hero.items ?? []).map((_, i) => state.hero.itemWear?.[i] ?? 0), 0];
  return { ...out, items, itemWear };
}
