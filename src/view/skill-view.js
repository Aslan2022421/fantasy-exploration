// K 技能視窗：上面一行經驗（可用多少、累積多少、等級與下一級）；左邊是 6 項屬性與 17 項技能，
// 每項一行：名稱、技能是 20 格的進度格（到幾級塗滿幾格）、屬性是數值與修正（使用者定）、升下一級的價格（經驗不夠變暗）；右邊是選中那一項的說明。
// 回傳點擊範圍 { rows: [{ rect, i }] }

import { LEVEL_CAP, levelNeed, rankName, STAT_CAP, trainCost } from '../world/growth.js';
import { attrMod } from '../world/rules.js';
import { COLORS } from './colors.js';
import { ATTR_NAMES, ATTR_ORDER, signed } from './names.js';
import { drawHelp, split } from './ui-kit.js';

const HELP = '↑↓ 或點一下選　Enter 或點兩下升 1 級（花經驗）　K 或 Esc 關閉';

// 這一項現在影響什麼（照 hero.js 的公式寫；還沒有作用的照實寫）
const EFFECTS = {
  str: '近戰命中每點修正 +3；近戰破甲加正的修正。修正＝（值-10）÷2 捨去。',
  dex: '閃避每點修正 +2；遠程命中每點修正 +3；靈巧武器近戰也可以用敏捷。',
  int: '製造的判定用智力或敏捷高的修正。',
  per: '目前還沒有作用（之後給察覺、追蹤、狩獵）。',
  wil: '目前還沒有作用。',
  cha: '目前還沒有作用（之後給交涉、買賣）。',
  melee: '近戰命中每級 +1。',
  ranged: '遠程命中每級 +1。',
  athletics: '閃避每級 +0.5（捨去）。',
  craft: '製造的判定：每 4 級 +1。',
  medicine: '用草藥膏、繃帶回的生命：每 4 級 +1。',
};

// 列出所有項目：[{ kind: 'attr' | 'skill', id, name, level }]
export function skillRows(data, hero) {
  return [
    ...ATTR_ORDER.map((id) => ({ kind: 'attr', id, name: ATTR_NAMES[id], level: hero.attrs[id] })),
    ...data.skills.map((sk) => ({ kind: 'skill', id: sk.id, name: sk.name, level: hero.skills[sk.id] ?? 0, def: sk })),
  ];
}

// ui：{ cursor, message }；state：遊戲狀態（hero、growth）
export function drawSkills(ctx, s, panels, data, state, body, ui) {
  const hero = state.hero;
  const g = state.growth;
  const free = g.total - g.spent;
  const level = hero.level;
  const b = drawHelp(ctx, s, panels, body, HELP);
  const L = s.lineHeight;
  const next = level < LEVEL_CAP ? `，下一級 ${levelNeed(level + 1)}` : '（最高等級）';
  panels.text(ctx, s, `可用經驗 ${free}`, b.x, b.y, COLORS.head);
  panels.text(
    ctx,
    s,
    `　累積 ${g.total}，等級 ${level}${next}`,
    b.x + panels.measure(`可用經驗 ${free}`, s),
    b.y,
    COLORS.dim,
  );
  const area = { x: b.x, y: b.y + L * 1.5, w: b.w, h: b.h - L * 1.5 };
  const { left, right } = split(ctx, s, area, 0.62);

  const rows = skillRows(data, hero);
  const rowH = Math.round(L * 1.05);
  const nameW = panels.measure('動物應對　', s);
  // 進度格：寬照欄寬分 20 格、中間留縫；高只用一行的一半，格子才看得出一格一格
  const cellW = Math.max(4, Math.floor((left.w - nameW - panels.measure('　升級 1,600', s)) / STAT_CAP) - 3);
  const cellH = Math.max(4, Math.round(rowH * 0.45));
  const hits = [];
  let y = left.y;
  rows.forEach((r, i) => {
    if (i === ATTR_ORDER.length) {
      y += Math.round(L * 0.4); // 屬性與技能中間空一點
    }
    if (y + rowH > left.y + left.h) return;
    const rect = { x: left.x, y, w: left.w, h: rowH };
    if (i === ui.cursor) panels.box(ctx, rect, COLORS.panel2, COLORS.line2);
    const max = r.level >= STAT_CAP;
    const cost = max ? null : trainCost(r.level);
    const afford = cost != null && cost <= free;
    panels.text(ctx, s, r.name, left.x + s.pad * 2, y, r.level ? COLORS.text : COLORS.dim);
    const cx = left.x + nameW;
    if (r.kind === 'attr') {
      // 屬性維持數值（使用者定）：「16（修正 +3）」
      panels.text(ctx, s, `${r.level}`, cx, y, COLORS.head);
      panels.text(ctx, s, `（修正 ${signed(attrMod(r.level))}）`, cx + panels.measure('00 ', s), y, COLORS.dim);
    } else {
      // 技能的進度格：20 格，到幾級塗滿幾格
      const cy = y + Math.round((rowH - cellH) / 2);
      for (let k = 0; k < STAT_CAP; k++) {
        ctx.fillStyle = k < r.level ? COLORS.good : COLORS.line;
        ctx.fillRect(cx + k * (cellW + 3), cy, cellW, cellH);
      }
    }
    const tail = max ? '已到上限' : `升級 ${cost.toLocaleString()}`;
    const tw = panels.measure(tail, s);
    panels.text(ctx, s, tail, left.x + left.w - tw - s.pad * 2, y, afford ? COLORS.good : COLORS.dim);
    hits.push({ rect, i });
    y += rowH;
  });

  // 右邊：選中那一項
  const r = rows[ui.cursor];
  let ry = right.y;
  const line = (text, color = COLORS.text) => {
    ry += panels.para(ctx, s, text, right.x, ry, right.w, color);
  };
  if (r) {
    line(`${r.name}　${r.level} 級${r.kind === 'skill' ? `（${rankName(r.level)}）` : ''}`, COLORS.head);
    if (r.kind === 'skill') line(`相關屬性：${r.def.attrs.map((a) => ATTR_NAMES[a]).join('、')}`, COLORS.dim);
    ry += L * 0.5;
    line(EFFECTS[r.id] ?? '目前還沒有作用（技能的效果之後一項一項加）。');
    ry += L * 0.5;
    if (r.level >= STAT_CAP) line('已經練到上限 20。', COLORS.dim);
    else line(`升到 ${r.level + 1} 級要 ${trainCost(r.level)} 經驗${trainCost(r.level) > free ? '（不夠）' : ''}。`);
  }
  if (ui.message) {
    ry += L * 0.5;
    line(ui.message, COLORS.bad);
  }
  return { rows: hits, count: rows.length };
}
