// 雜貨鋪視窗的內容：錢與好感度、兩段清單（買：這座聚落賣的裝備與補給；賣：背包裡的材料，整疊賣）。
// 第二批：價格照好感度與談成的折扣算（regard.js），下面寫 H 談價、P 表演。只排文字，畫在 panels.windowBox 的 body 裡

import { materialPrice, shopStock } from '../world/prices.js';
import { buyPrice, priceOff, regardBonus, regardOf, sellPrice } from '../world/regard.js';
import { COLORS } from './colors.js';

function matName(data, id) {
  return data.materials[data.materialIndex.get(id)]?.name ?? id;
}
function itemName(data, id) {
  return (
    data.weapons[data.weaponIndex.get(id)]?.name ?? data.armors[data.armorIndex.get(id)]?.name ?? matName(data, id)
  );
}

// 這座聚落賣什麼 + 背包裡能賣的材料：回傳 [{ kind: 'buy'|'sell', ... }]。
// access 是 shopkeeper.js 的 shopAccess：不在聚落、打烊了、離店主太遠都只寫一行原因
export function shopLines(data, state, access) {
  const out = [];
  const settle = access?.settle;
  if (!settle) {
    out.push({ kind: 'info', text: '不在聚落裡，不能交易。' });
    return out;
  }
  if (!access.open) {
    out.push({ kind: 'info', text: `${settle.name}的店打烊了（營業時間 08:00～18:00）。` });
    return out;
  }
  if (!access.canTrade) {
    out.push({ kind: 'info', text: `店主${access.keeper.villager.name}在櫃檯旁，走近一點或走進店裡再交易。` });
    return out;
  }
  const regard = regardOf(state, settle.id);
  const off = Math.round(priceOff(state, settle.id) * 100);
  const bonus = Math.round(regardBonus(regard) * 100);
  out.push({ kind: 'info', text: `錢：${state.money ?? 0} 枚　好感度：${regard}` });
  out.push({ kind: 'info', text: `買價 -${off}%　賣價 +${bonus}%` });
  out.push({ kind: 'head', text: '買（Enter）' });
  for (const e of shopStock(data, settle.kind)) {
    const name = itemName(data, e.item);
    out.push({ kind: 'buy', entry: e, item: e.item, text: `　${name}　${buyPrice(e.price, state, settle.id)} 枚` });
  }
  out.push({ kind: 'head', text: '賣（Enter，整疊賣）' });
  const bag = state.bag ?? {};
  for (const m of data.materials) {
    const n = bag[m.id] ?? 0;
    if (!n) continue;
    const unit = sellPrice(materialPrice(m), state, settle.id);
    out.push({ kind: 'sell', item: m.id, text: `　${m.name} ×${n}　${unit * n} 枚` });
  }
  if (!Object.keys(bag).some((k) => bag[k] > 0)) out.push({ kind: 'info', text: '　（背包是空的）' });
  out.push({ kind: 'info', text: 'H 談價　P 表演　J 委託　Tab 切換買賣' });
  return out;
}

// 畫出清單，回傳 { rows, count }；rows 是可選的行（buy/sell），cursor 是 rows 裡的索引
export function drawShop(ctx, s, panels, data, state, access, body, ui) {
  const lines = shopLines(data, state, access);
  const rows = [];
  let y = body.y;
  const lh = s.lineHeight;
  for (const line of lines) {
    if (line.kind === 'head') {
      panels.text(ctx, s, line.text, body.x + s.pad, y, COLORS.head);
      y += lh * 1.2;
    } else if (line.kind === 'info') {
      panels.text(ctx, s, line.text, body.x + s.pad, y, COLORS.dim);
      y += lh;
    } else {
      const i = rows.length;
      const rect = { x: body.x, y, w: body.w, h: lh };
      const on = ui.cursor === i;
      if (on) panels.box(ctx, rect, COLORS.panel2, COLORS.head);
      panels.text(ctx, s, line.text, body.x + s.pad * 2, y + 2, on ? COLORS.head : COLORS.text);
      rows.push({ i, kind: line.kind, entry: line.entry, item: line.item, rect });
      y += lh;
    }
  }
  if (ui.message) panels.text(ctx, s, ui.message, body.x + s.pad, y + s.pad, COLORS.bad);
  return { rows, count: rows.length };
}
