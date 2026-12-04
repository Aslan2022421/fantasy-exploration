// 最上面狀態列的內容（照 Caves of Qud）：冒險者是誰、時間、所在的地方，每段用「::」隔開；戰鬥數字在 C 角色頁

import { COLORS } from '../view/colors.js';
import { raceIcon, raceName } from '../world/hero.js';
import { clockOf, dayOf } from '../world/rules.js';

export function statusParts(data, state, place) {
  const hero = state.hero;
  const cls = data.classes[data.classIndex.get(hero.cls)];
  return [
    [{ text: `${raceIcon(data, hero)} ${raceName(data, hero)}${cls.name}`, color: COLORS.head }],
    [{ text: `第 ${dayOf(state.time) + 1} 天 ${clockOf(state.time)}`, color: COLORS.text }],
    [{ text: place, color: COLORS.good }],
  ];
}
