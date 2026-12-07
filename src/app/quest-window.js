// 委託視窗（J）：店主給「清掉附近據點」或「送口信到某座聚落」，限期內回同一間店領錢與好感。
// 在任何地方按 J 都看得到手上的委託；接與領都要貼著店主（或在店裡）而且店開著

import { COLORS } from '../view/colors.js';
import { questMet } from '../world/quest.js';
import { clockOf, dayOf } from '../world/rules.js';
import { shopAccess } from '../world/shopkeeper.js';

const REFUSE = {
  active: '手上已經有一筆委託了。',
  none: '店主現在沒有委託。',
  giver: '要回原本那間店，貼著店主才能回報。',
  closed: '店打烊了（營業時間 08:00～18:00）。',
  unmet: '還沒完成，不能領。',
  expired: '期限過了，這次的委託不算。',
  errand: '這筆小委託直接找收件人就好。',
};

const when = (ticks) => `第 ${dayOf(ticks)} 天 ${clockOf(ticks).slice(0, 5)}`;

// 一筆委託在做什麼
export function questWhat(q) {
  if (q.kind === 'deliver') return `把口信送到${q.targetName}`;
  if (q.kind === 'errand') return `把${q.what}帶給${q.targetName}`;
  return `清掉${q.targetName}的怪物`;
}

// 視窗裡要寫的字（抽出來給測試看）：access 是 shopAccess 的結果
export function questLines(world, access, q, offer) {
  const out = [];
  const push = (text, color) => out.push({ time: null, text, color });
  if (q) {
    push(`委託：${questWhat(q)}`, COLORS.head);
    push(`　期限　${when(q.due)}`);
    push(`　報酬　${q.reward} 枚錢、${q.settleName}好感度 +${q.regard}`);
    if (q.kind === 'errand') {
      push(`　去跟${q.targetName}說一聲，謝禮當場給。`, COLORS.dim);
      return out;
    }
    const met = questMet(world, q);
    if (q.kind === 'deliver') push(met ? '　口信已經送到了。' : `　還沒到${q.targetName}。`);
    else push(met ? '　怪物已經清掉了。' : '　那一處還在。');
    if (access.settle?.id === q.settle && access.canTrade)
      push(met ? '　Enter 領取。' : '　先完成才能領取。', met ? COLORS.good : COLORS.dim);
    else push(`　完成後回${q.settleName}的店裡領取。`, COLORS.dim);
    return out;
  }
  if (offer?.kind === 'errand') {
    push(`委託：把${offer.what}帶給${offer.targetName}`, COLORS.head);
    push(`　${offer.giverName}在${offer.giverAt}，把東西帶到就好。`, COLORS.dim);
    push(`　期限　${when(offer.due)}`);
    push(`　報酬　${offer.reward} 枚錢、${offer.settleName}好感度 +${offer.regard}`);
    push('　Enter 接下。', COLORS.good);
    return out;
  }
  if (!access.settle) {
    push('不在聚落裡。');
    return out;
  }
  if (!access.open) {
    push(`${access.settle.name}的店打烊了（營業時間 08:00～18:00）。`);
    return out;
  }
  if (!access.canTrade) {
    push(`店主${access.keeper.villager.name}在櫃檯旁，走近一點或走進店裡。`);
    return out;
  }
  if (!offer) {
    push('店主說：附近暫時沒有要跑一趟的事。');
    return out;
  }
  push(`委託：${questWhat(offer)}`, COLORS.head);
  push(`　期限　${when(offer.due)}`);
  push(`　報酬　${offer.reward} 枚錢、${access.settle.name}好感度 +${offer.regard}`);
  push('　Enter 接下。', COLORS.good);
  return out;
}

export function questWindow({ panels, game, data }) {
  const ui = { message: null };
  const snap = () => {
    const state = game.state;
    const access = shopAccess(game.world, data, state);
    const q = state.quest;
    return { state, access, q, offer: q ? null : game.quest.offer() };
  };
  const lines = (s) => questLines(game.world, s.access, s.q, s.offer);
  return {
    quest(c, s, body) {
      panels.lines(c, s, body, lines(snap()), 0);
      const msg = ui.message;
      if (msg) panels.text(c, s, msg, body.x, body.y + body.h - s.lineHeight, COLORS.bad);
    },
    questOpen() {
      ui.message = null;
      if (game.quest.check()) ui.message = REFUSE.expired;
    },
    questKey(code) {
      if (code !== 'Enter' && code !== 'NumpadEnter') return false;
      const q = game.state.quest;
      if (q?.kind === 'errand') {
        ui.message = `去跟${q.targetName}說一聲。`;
        return true;
      }
      const r = q ? game.quest.claim() : game.quest.take();
      if (r.refused) ui.message = REFUSE[r.refused] ?? '做不到。';
      else ui.message = r.rec?.verb === 'questclaim' ? '領到了，謝謝。' : '接下委託了。';
      return true;
    },
  };
}
