// 最上面狀態列的內容（照 Caves of Qud）：冒險者是誰、時間、戰鬥數字、所在的地方，每段用「::」隔開

import { COLORS } from '../view/colors.js';
import { hungerFactor, hungerName, woundLoss } from '../world/body.js';
import { GAIT_NAMES, STAMINA } from '../world/gait.js';
import { LEVEL_CAP, levelNeed, xpText } from '../world/growth.js';
import { heroStats, raceIcon, raceName } from '../world/hero.js';
import { clockOf, dayOf, diceText } from '../world/rules.js';

const stat = (label, value) => [
  { text: `${label} `, color: COLORS.dim },
  { text: String(value), color: COLORS.bright },
];

// 等級長條：這一級到下一級的進度；可用經驗（還沒花的）寫在後面。回傳 { text, value, max }
export function levelBar(state) {
  const { level } = state.hero;
  const now = levelNeed(level);
  const next = level < LEVEL_CAP ? levelNeed(level + 1) : now;
  const free = xpText(state.growth.total - state.growth.spent);
  const total = xpText(state.growth.total);
  const text =
    level < LEVEL_CAP
      ? `等級 ${level}　經驗 ${total} / ${next}　可用 ${free}（K 升級）`
      : `等級 ${level}（最高）　經驗 ${total}　可用 ${free}（K 升級）`;
  return { text, value: state.growth.total - now, max: Math.max(1, next - now) };
}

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
    [
      ...stat('步態', GAIT_NAMES[state.gait] ?? '走'),
      { text: ' ' },
      ...stat('體力', `${Math.round(state.run?.stamina ?? STAMINA.max)}/${STAMINA.max}`),
      ...(state.run?.tired ? [{ text: ' 累了', color: COLORS.bad }] : []),
    ],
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
