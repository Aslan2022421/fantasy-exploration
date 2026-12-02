// 地圖下面的兩行（照舊版）：狀態效果、目前的目標。回傳 [{ label, text }]，panels.foot 畫

import { dayOf } from '../world/rules.js';

const GATHER_VERBS = { mine: '挖礦', chop: '伐木', pick: '採集' };

// 對那一格按 Q 會做什麼；做不了什麼回傳 null
export function qVerb(cell) {
  if (cell.creature) return '攻擊';
  if (cell.npc) return '說話';
  const g = cell.object?.gather;
  if (g && !cell.picked && !cell.worked) return GATHER_VERBS[g.action] ?? null;
  return null;
}

// state：game.state；examined：選定的那一格或 null；describe(cell)：查看那一格的文字
export function footLines({ world, state, player, examined, describe }) {
  const effects = [];
  if (state.combat) effects.push('戰鬥中');
  if (state.restDay === dayOf(state.time)) effects.push('今天休息過了（R 明天才能再用）');

  let target = '無';
  if (examined) {
    const cell = world.cell(examined.x, examined.y);
    const what = (describe(examined) ?? '').split('。')[0];
    const d = Math.max(Math.abs(examined.x - player.x), Math.abs(examined.y - player.y));
    const verb = cell ? qVerb(cell) : null;
    target = [what, verb ? `Q ${verb}` : null, d > 1 ? `距離 ${d} 格` : '就在旁邊'].filter(Boolean).join('｜');
  }
  return [
    { label: '狀態', text: effects.length ? effects.join('、') : '無' },
    { label: '目標', text: target },
  ];
}
