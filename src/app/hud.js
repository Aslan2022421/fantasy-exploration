// 最上面狀態列的內容（照 Caves of Qud）：冒險者是誰、時間、戰鬥數字、所在的地方，每段用「::」隔開

import { COLORS } from '../view/colors.js';
import { hungerFactor, hungerName, woundLoss } from '../world/body.js';
import { heroStats, raceIcon, raceName } from '../world/hero.js';
import { clockOf, dayOf, diceText } from '../world/rules.js';

const stat = (label, value) => [
  { text: `${label} `, color: COLORS.dim },
  { text: String(value), color: COLORS.bright },
];

export function statusParts(data, state, place) {
  const hero = state.hero;
  const h = heroStats(data, hero, hungerFactor(state.food)); // 餓的時候技能打折，畫面上的數字照實際的算
  const cls = data.classes[data.classIndex.get(hero.cls)];
  return [
    [{ text: `${raceIcon(data, hero)} ${raceName(data, hero)}${cls.name}`, color: COLORS.head }],
    [{ text: `第 ${dayOf(state.time) + 1} 天 ${clockOf(state.time)}`, color: COLORS.text }],
    [...stat('命中', h.acc), { text: ' ' }, ...stat('傷害', diceText(h.dice)), { text: ' ' }, ...stat('破甲', h.pv)],
    [...stat('閃避', h.ev), { text: ' ' }, ...stat('護甲', h.av)],
    [...stat('速度', h.qn), { text: ' ' }, ...stat('移動', h.ms)],
    [...stat('飽食', `${Math.round(state.food ?? 0)}%（${hungerName(state.food ?? 0)}）`)],
    ...(state.wounds?.length
      ? [
          [
            {
              text: `傷 ${state.wounds.length} 處（生命上限少 ${woundLoss(h.hpMax, state.wounds)}）`,
              color: COLORS.bad,
            },
          ],
        ]
      : []),
    [{ text: place, color: COLORS.good }],
  ];
}
