// 地圖下面那一行（照 Caves of Qud）：狀態效果｜目標｜按鍵提示。回傳 panels.info 的欄

import { COLORS } from '../view/colors.js';
import { dayOf } from '../world/rules.js';
import { restsPerDay } from '../world/skill-effects.js';

const GATHER_VERBS = { mine: '挖礦', chop: '伐木', pick: '採集' };

// 對那一格按 Q 會做什麼；做不了什麼回傳 null
export function qVerb(cell) {
  if (cell.creature) return '攻擊';
  if (cell.npc) return '說話';
  const g = cell.object?.gather;
  if (g && !cell.picked && !cell.worked) return GATHER_VERBS[g.action] ?? null;
  return null;
}

// 今天已經休息過幾次（生存 8 級兩次、16 級三次）
export const restsUsed = (state) => (state.restDay === dayOf(state.time) ? (state.rests ?? 1) : 0);
export const canRest = (state) => restsUsed(state) < restsPerDay(state.hero?.skills?.survival ?? 0);

// state：game.state；examined：選定的那一格或 null；describe(cell)：查看那一格的文字；walking：正在自動走
export function footLines({ world, state, player, examined, describe, walking }) {
  const effects = [];
  if (state.combat) effects.push('戰鬥中');
  // 一天能休息不只一次時（生存 8 級起），休息過就寫出用掉幾次，不然看不出還剩幾次
  const max = restsPerDay(state.hero?.skills?.survival ?? 0);
  const used = restsUsed(state);
  if (!canRest(state)) effects.push('今天的休息用完了');
  else if (max > 1 && used > 0) effects.push(`今天已休息 ${used}/${max} 次`);

  let target = '無';
  if (examined) {
    const cell = world.cell(examined.x, examined.y);
    const what = (describe(examined) ?? '').split('。')[0];
    const d = Math.max(Math.abs(examined.x - player.x), Math.abs(examined.y - player.y));
    const verb = cell ? qVerb(cell) : null;
    target = [what, verb ? `Q ${verb}` : null, d > 1 ? `距離 ${d} 格` : '就在旁邊'].filter(Boolean).join('，');
  }
  const keys = walking
    ? '[空白] 停下'
    : examined
      ? '[Q] 動手  [空白] 出發  [Esc] 取消'
      : '[右鍵] 查看並選定  [左鍵] 走過去';
  return [
    { label: '狀態效果', text: effects.join('、') || '無', color: effects.length ? COLORS.bad : COLORS.dim, w: 0.3 },
    { label: '目標', text: target, color: examined ? COLORS.head : COLORS.dim, w: 0.45 },
    { label: '', text: keys, color: COLORS.key, w: 0.25 },
  ];
}
