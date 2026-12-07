// 雜貨鋪視窗（T）：要貼著店主或在店裡、而且店開著才能交易；買賣都走 actions().extra('trade', ...)（花一個動作，紀錄套用）。
// 第二批：H 談價（交涉）、P 表演（一天一次換錢與好感度），價格照好感度與談成的折扣算。
// 第二輪 B1：談價成敗都不再動好感度，所以談價的提示只寫折扣，不寫對方高不高興。
// 左邊是錢與清單（買／賣），上下選、Tab 切換買賣、Enter 或點兩下成交、Esc／T 關閉

import { drawShop } from '../view/shop.js';
import { shopAccess } from '../world/shopkeeper.js';

export function shopWindow({ panels, game, data, actions }) {
  const ui = { cursor: 0, mode: 'buy', message: null };
  let hits = { rows: [], count: 0, modes: [] };
  const accessOf = () => shopAccess(game.world, data, game.state);
  const tradeAt = (i) => {
    const row = hits.rows.find((r) => r.i === i);
    if (!row) return;
    const act = actions();
    if (row.kind === 'buy') {
      const r = act.extra('trade', 'buy', row.entry);
      ui.message = r.refused ? REFUSE[r.refused] : null;
    } else if (row.kind === 'sell') {
      const r = act.extra('trade', 'sell', row.item);
      ui.message = r.refused ? REFUSE[r.refused] : null;
    }
  };
  return {
    shop(c, s, body) {
      hits = drawShop(c, s, panels, data, game.state, accessOf(), body, ui);
    },
    shopOpen() {
      ui.cursor = 0;
      ui.mode = 'buy';
      ui.message = null;
    },
    shopKey(code) {
      const n = hits.count;
      if (code === 'KeyH' || code === 'KeyP') {
        const act = actions();
        const r = code === 'KeyH' ? act.extra('haggle') : act.extra('perform');
        if (!r) return true;
        if (r.refused) ui.message = REFUSE[r.refused] ?? REFUSE.none;
        else if (code === 'KeyH')
          ui.message = r.data.ok ? `談成，買價便宜 ${Math.round(r.data.off * 100)}%。` : '沒談成，改天再試。';
        else ui.message = `表演賺了 ${r.data.income} 枚錢。`;
        return true;
      }
      if (code === 'Tab') {
        ui.mode = ui.mode === 'buy' ? 'sell' : 'buy';
        ui.cursor = 0;
        ui.message = null;
        return true;
      }
      if (n > 0 && (code === 'ArrowUp' || code === 'ArrowDown')) {
        ui.cursor = (ui.cursor + (code === 'ArrowUp' ? -1 : 1) + n) % n;
        ui.message = null;
        return true;
      }
      if (code === 'Enter' || code === 'NumpadEnter' || code === 'Space') {
        tradeAt(ui.cursor);
        return true;
      }
      return false;
    },
    shopClick(x, y, double) {
      const row = hits.rows.find(
        (r) => r.rect && x >= r.rect.x && y >= r.rect.y && x < r.rect.x + r.rect.w && y < r.rect.y + r.rect.h,
      );
      if (!row) return;
      ui.cursor = row.i;
      if (double) tradeAt(row.i);
    },
  };
}

const REFUSE = {
  money: '錢不夠。',
  materials: '背包裡沒有這個材料。',
  gone: '這個東西沒了。',
  settle: '要在聚落裡才能交易。',
  shop: '這裡沒有店。',
  closed: '店打烊了（營業時間 08:00～18:00）。',
  far: '要貼著店主或走進店裡才能交易。',
  performed: '今天已經在這座聚落表演過了。',
  none: '做不到。',
};
