// K 技能視窗（只有技能；屬性在 C 角色頁，使用者定）：
// - 上面兩條：累積經驗（到下一級的進度）、可用經驗（還沒投出去的，條長照這一級到下一級的量比）
// - 每項技能一行：名稱、等級、緊貼著的 － ＋、一條投入條（這一級投了多少／升級要多少，條上寫「已投入 / 需要」）；滿了就升一級（使用者定）
//   ＋ 把可用經驗投進去，－ 把這一級投的拿回來
// - 右邊是選中那一項的說明
// 回傳點擊範圍 { rows: [{ rect, i, minus, plus }], count }

import { LEVEL_CAP, levelNeed, rankName, STAT_CAP, trainCost, xpText } from '../world/growth.js';
import { investedIn } from '../world/hero.js';
import { COLORS } from './colors.js';
import { ATTR_NAMES } from './names.js';
import { drawHelp, split } from './ui-kit.js';

const HELP = '↑↓ 選　＋ 或 → 投入可用經驗（可以只投一部分）　－ 或 ← 拿回這一級投的　K 或 Esc 關閉';

// 這一項現在影響什麼（照 hero.js 的公式寫；還沒有作用的照實寫）
const EFFECTS = {
  precision: '命中每級 +1（近戰、遠程都算）。',
  athletics: '閃避每級 +0.5（捨去）；涉水、穿越高草與蘆葦、上坡多花的時間每級少 3%，最低一半。',
  mobility: '走一格變快：移動速度每級 +1，最多 +20（攻擊速度不變）；脫離戰鬥的距離每 2 級少 1 格。',
  deftness: '手工動作每級少 2% 時間，最低 0.6 倍（製造、修理、熔煉、補給品、換裝備）。',
  thievery: '開寶箱的判定；墓室的石門上鎖（難度 16），撬不開會觸發門上的機關。',
  tracking: '打倒動物掉肉與皮：肉每級 +3%、皮每級 +2.5%；查看地面會寫出附近生物的足跡，每 5 級多一筆。',
  perception: '視野 9 格起，每 2 級 +1、再加感知修正，夾在 6～20 格。',
  stealth: '生物發現你的距離每級少 4%，最低 50%；伏擊時對方防護少 2，每 5 級再少 1，最多少 6。',
  survival: '野外休息回 25% 生命，每級再多 1%；8 級每天休息兩次、16 級三次；採集每級 2% 多 1 份。',
  lore: '探索經驗每級 +3%；查看生物時看得懂生命與戰鬥數字的機率 20% + 4%×等級。',
  insight: '查看生物時判斷牠比你強、差不多、弱的機率：共用檢定，體型大的更難看清。',
  'animal-handling': '掠食者撲上來的距離每 5 級少 1 格；4 級起草食動物不因為你靠近而逃。',
  intimidation: '戰鬥中大吼一次：過了那一群轉頭就跑（共用檢定 12，體型大的更難）。',
  religion: '每天祈禱一次，回 10% + 1%×等級生命，在聚落裡再 +5%。',
  influence: '在雜貨鋪按 H 談價：共用檢定 16，當天每多談一次難度 +2；談成買價便宜 10%，14 級起 25%。',
  performance:
    '在聚落按 P 表演，一天一次：收入 (3 + 等級 + 魅力修正) × 聚落係數（村 1、鎮 2、城 3），吟遊詩人 ×1.5；每 5 級好感度 +1。',
  craft: '製造判定基礎 45、每級 +5；修理材料每級少 0.5%（最低一成），熔煉回收每級多 1%（最多八成）。',
  medicine: '補給品回血基礎值 +8%／級，再加感知修正；包紮；休息回血每級再多 1%。',
};

// 一條橫的長條：底色、填滿的比例、字壓在左邊
function gauge(ctx, s, panels, rect, ratio, color, label, labelColor = COLORS.bright) {
  ctx.fillStyle = COLORS.dark;
  ctx.fillRect(rect.x, rect.y, rect.w, rect.h);
  ctx.fillStyle = color;
  ctx.fillRect(rect.x, rect.y, Math.round(rect.w * Math.max(0, Math.min(1, ratio))), rect.h);
  ctx.fillStyle = COLORS.line;
  ctx.fillRect(rect.x, rect.y + rect.h - 1, rect.w, 1);
  if (label)
    panels.text(
      ctx,
      s,
      label,
      rect.x + s.pad * 2,
      rect.y + Math.round((rect.h - s.lineHeight) / 2) + s.scale,
      labelColor,
    );
}

// 小方塊按鈕（－、＋）：能按的亮、不能按的暗
function button(ctx, s, panels, rect, label, on) {
  panels.box(ctx, rect, on ? COLORS.panel2 : COLORS.dark, on ? COLORS.line2 : COLORS.line);
  const w = panels.measure(label, s);
  panels.text(
    ctx,
    s,
    label,
    rect.x + Math.round((rect.w - w) / 2),
    rect.y + Math.round((rect.h - s.lineHeight) / 2) + s.scale,
    on ? COLORS.bright : COLORS.dim,
  );
}

export function drawSkills(ctx, s, panels, data, state, body, ui) {
  const hero = state.hero;
  const g = state.growth;
  const free = g.total - g.spent;
  const level = hero.level;
  const b = drawHelp(ctx, s, panels, body, HELP);
  const L = s.lineHeight;

  // 上面兩條：累積經驗、可用經驗
  const now = levelNeed(level);
  const next = level < LEVEL_CAP ? levelNeed(level + 1) : now;
  const span = Math.max(1, next - now);
  const half = Math.floor((b.w - s.pad * 4) / 2);
  const top = { x: b.x, y: b.y, w: half, h: L };
  const lvText =
    level < LEVEL_CAP ? `經驗 ${xpText(g.total)} / ${next}　→ ${level + 1} 級` : `經驗 ${xpText(g.total)}（最高等級）`;
  gauge(ctx, s, panels, top, (g.total - now) / span, COLORS.lv, lvText);
  gauge(
    ctx,
    s,
    panels,
    { ...top, x: b.x + half + s.pad * 4 },
    free / span,
    COLORS.good,
    `可用經驗 ${xpText(free)}`,
    COLORS.bright,
  );

  const area = { x: b.x, y: b.y + L * 1.8, w: b.w, h: b.h - L * 1.8 };
  const { left, right } = split(ctx, s, area, 0.62);
  const rowH = Math.round(L * 1.15);
  const nameW = panels.measure('技能名稱　20 級　', s);
  const btnW = rowH;
  const barW = left.w - nameW - btnW * 2 - s.pad * 6;
  const hits = [];
  let y = left.y;
  data.skills.forEach((sk, i) => {
    if (y + rowH > left.y + left.h) return;
    const lv = hero.skills[sk.id] ?? 0;
    const rect = { x: left.x, y, w: left.w, h: rowH };
    if (i === ui.cursor) panels.box(ctx, rect, COLORS.panel2, COLORS.line2);
    const tx = left.x + s.pad * 2;
    panels.text(ctx, s, sk.name, tx, y + s.scale, lv ? COLORS.text : COLORS.dim);
    panels.text(ctx, s, `${lv} 級`, tx + panels.measure('技能名稱　', s), y + s.scale, lv ? COLORS.head : COLORS.dim);
    const inner = { y: y + Math.round(rowH * 0.12), h: Math.round(rowH * 0.76) };
    const minus = { x: left.x + nameW, w: btnW, ...inner };
    const plus = { x: minus.x + btnW + s.pad, w: btnW, ...inner };
    const bar = { x: plus.x + btnW + s.pad * 3, w: barW, ...inner };
    const have = investedIn(hero, 'skill', sk.id);
    button(ctx, s, panels, minus, '－', have > 0);
    button(ctx, s, panels, plus, '＋', free > 0 && lv < STAT_CAP);
    if (lv >= STAT_CAP) gauge(ctx, s, panels, bar, 1, COLORS.line2, '已到上限 20', COLORS.dim);
    else {
      const need = trainCost(lv);
      gauge(
        ctx,
        s,
        panels,
        bar,
        have / need,
        COLORS.good,
        `${xpText(have)} / ${need}`,
        have ? COLORS.bright : COLORS.dim,
      );
    }
    hits.push({ rect, i, minus, plus });
    y += rowH;
  });

  // 右邊：選中那一項
  const sk = data.skills[ui.cursor];
  let ry = right.y;
  const line = (text, color = COLORS.text) => {
    ry += panels.para(ctx, s, text, right.x, ry, right.w, color);
  };
  if (sk) {
    const lv = hero.skills[sk.id] ?? 0;
    line(`${sk.name}　${lv} 級（${rankName(lv)}）`, COLORS.head);
    line(`相關屬性：${sk.attrs.map((a) => ATTR_NAMES[a]).join('、')}`, COLORS.dim);
    ry += L * 0.5;
    line(EFFECTS[sk.id] ?? '目前還沒有作用（技能的效果之後一項一項加）。');
    ry += L * 0.5;
    if (lv >= STAT_CAP) line('已經練到上限 20。', COLORS.dim);
    else {
      const left = trainCost(lv) - investedIn(hero, 'skill', sk.id);
      line(`升到 ${lv + 1} 級還差 ${xpText(left)} 經驗。`);
      if (free > 0) line(`按 ＋ 投入 ${xpText(Math.min(free, left))}。`, COLORS.good);
      const back = investedIn(hero, 'skill', sk.id);
      if (back > 0) line(`按 － 拿回這一級投的 ${xpText(back)}。`, COLORS.dim);
    }
  }
  if (ui.message) {
    ry += L * 0.5;
    line(ui.message, COLORS.bad);
  }
  return { rows: hits, count: data.skills.length };
}
