// 雜貨鋪視窗的內容：錢與兩段清單（買：這座聚落賣的裝備與補給；賣：背包裡的材料，整疊賣）。
// 只排文字，畫在 panels.windowBox 的 body 裡

import { materialPrice, shopStock } from '../world/prices.js';
import { COLORS } from './colors.js';

function matName(data, id) {
  return data.materials[data.materialIndex.get(id)]?.name ?? id;
}
function itemName(data, id) {
  return (
    data.weapons[data.weaponIndex.get(id)]?.name ?? data.armors[data.armorIndex.get(id)]?.name ?? matName(data, id)
  );
}

// 這座聚落賣什麼 + 背包裡能賣的材料：回傳 [{ kind: 'buy'|'sell', ... }]
export function shopLines(data, state, settle) {
  const out = [];
  if (!settle) {
    out.push({ kind: 'info', text: '不在聚落裡，不能交易。' });
    return out;
  }
  out.push({ kind: 'info', text: `錢：${state.money ?? 0} 枚` });
  out.push({ kind: 'head', text: '買（Enter）' });
  for (const e of shopStock(data, settle.kind)) {
    const name = itemName(data, e.item);
    out.push({ kind: 'buy', entry: e, item: e.item, text: `　${name}　${e.price} 枚` });
  }
  out.push({ kind: 'head', text: '賣（Enter，整疊賣）' });
  const bag = state.bag ?? {};
  for (const m of data.materials) {
    const n = bag[m.id] ?? 0;
    if (!n) continue;
    out.push({ kind: 'sell', item: m.id, text: `　${m.name} ×${n}　${materialPrice(m) * n} 枚` });
  }
  if (!Object.keys(bag).some((k) => bag[k] > 0)) out.push({ kind: 'info', text: '　（背包是空的）' });
  return out;
}

// 畫出清單，回傳 { rows, count }；rows 是可選的行（buy/sell），cursor 是 rows 裡的索引
export function drawShop(ctx, s, panels, data, state, settle, body, ui) {
  const lines = shopLines(data, state, settle);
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
  return { rows, count: rows.length };
}
