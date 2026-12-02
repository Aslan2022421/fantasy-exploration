// 最上面狀態列的內容（照 Caves of Qud）：冒險者是誰、時間、戰鬥數字、所在的地方，每段用「::」隔開

import { COLORS } from '../view/colors.js';
import { signed } from '../view/names.js';
import { heroStats } from '../world/hero.js';
import { clockOf, dayOf } from '../world/rules.js';

const stat = (label, value) => [
  { text: `${label} `, color: COLORS.dim },
  { text: String(value), color: COLORS.bright },
];

export function statusParts(data, state, place) {
  const hero = state.hero;
  const h = heroStats(data, hero);
  const race = data.races[data.raceIndex.get(hero.race)];
  const cls = data.classes[data.classIndex.get(hero.cls)];
  return [
    [{ text: `${race.icon} ${race.name}${cls.name}`, color: COLORS.head }],
    [{ text: `第 ${dayOf(state.time) + 1} 天 ${clockOf(state.time)}`, color: COLORS.text }],
    [...stat('攻擊', signed(h.attack)), { text: ' ' }, ...stat('傷害', signed(h.damage))],
    [...stat('閃避', h.dodge), { text: ' ' }, ...stat('格擋', h.parry), { text: ' ' }, ...stat('減免', h.reduction)],
    stat('每動作', `${h.ticks} 刻`),
    [{ text: place, color: COLORS.good }],
  ];
}
