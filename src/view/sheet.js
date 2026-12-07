// C 角色頁（照舊版第三十七版的卡片）：最上面一張身分卡（種族、職業、等級、背景，有可用經驗時提示按 K）；
// 接著速度、生命、裝備三張卡；六張屬性卡（數值、修正值、用在哪些技能）；戰鬥數字的小格；
// 學過的技能卡（等級與階段）；種族與職業能力。屬性卡上點「投入」把經驗投進屬性；升技能在 K 技能視窗。
// 回傳點擊範圍 { hits: [{ rect, attr }] }

import { hpCap, hungerFactor } from '../world/body.js';
import { rankName, STAT_CAP, trainCost, xpText } from '../world/growth.js';
import { heroStats, investedIn, raceAbilities, raceIcon, raceName } from '../world/hero.js';
import { attrMod, diceText } from '../world/rules.js';
import { wearText } from '../world/wear.js';
import { COLORS } from './colors.js';
import { ATTR_NAMES, ATTR_ORDER, itemText, signed } from './names.js';
import { drawHelp, drawTile } from './ui-kit.js';

const GAP = 3; // 卡片間距（pad 的倍數）

// 一張卡：細框、左上角小標題；回傳內容的起點
function card(ctx, s, panels, rect, title) {
  panels.box(ctx, rect, COLORS.bg, COLORS.line2);
  panels.text(ctx, s, title, rect.x + s.pad * 2, rect.y + s.pad, COLORS.dim);
  return { x: rect.x + s.pad * 2, y: rect.y + s.pad + s.lineHeight * 1.2, w: rect.w - s.pad * 4 };
}

// 進度條（生命）
function bar(ctx, s, x, y, w, ratio, color) {
  const h = Math.max(4, Math.round(s.lineHeight * 0.4));
  ctx.fillStyle = COLORS.line;
  ctx.fillRect(x, y, w, h);
  ctx.fillStyle = color;
  ctx.fillRect(x, y, Math.round(w * Math.max(0, Math.min(1, ratio))), h);
  return h;
}

// 一排 n 張等寬的卡：回傳每張的 rect
const row = (s, x, y, w, n, h) => {
  const gap = s.pad * GAP;
  const cw = Math.floor((w - gap * (n - 1)) / n);
  return Array.from({ length: n }, (_, i) => ({ x: x + i * (cw + gap), y, w: cw, h }));
};

export function drawSheet(ctx, s, panels, data, state, body) {
  const hero = state.hero;
  const h = heroStats(data, hero, hungerFactor(state.food));
  const cls = data.classes[data.classIndex.get(hero.cls)];
  const bg = hero.background ? data.backgrounds[data.backgroundIndex.get(hero.background)] : null;
  const b = drawHelp(
    ctx,
    s,
    panels,
    body,
    '點屬性卡的「投入」把可用經驗投進屬性（可以只投一部分）　升技能按 K　C 或 Esc 關閉',
  );
  const hits = [];
  const L = s.lineHeight;
  const gap = s.pad * GAP;
  let y = b.y;

  // 身分
  const idRect = { x: b.x, y, w: b.w, h: L * 2.4 };
  const id = card(ctx, s, panels, idRect, '冒險者');
  panels.text(
    ctx,
    s,
    `${raceIcon(data, hero)} ${raceName(data, hero)}　${cls.icon} ${cls.name}　${hero.level} 級${bg ? `　背景：${bg.name}（${bg.feature}）` : ''}`,
    id.x,
    id.y,
    COLORS.head,
  );
  const free = state.growth.total - state.growth.spent;
  if (free > 0) {
    const t = `可用經驗 ${xpText(free)}（按 K 升級）`;
    panels.text(ctx, s, t, idRect.x + idRect.w - panels.measure(t, s) - s.pad * 3, id.y - L * 1.2, COLORS.good);
  }
  y += idRect.h + gap;

  // 速度、生命、裝備
  const [bodyR, lifeR, gearR] = row(s, b.x, y, b.w, 3, L * 4.6);
  let c = card(ctx, s, panels, bodyR, '速度');
  panels.text(ctx, s, `速度 ${h.qn}　移動 ${h.ms}`, c.x, c.y);
  panels.text(ctx, s, `一個動作約 ${h.ticks.toFixed(1)} 刻`, c.x, c.y + L, COLORS.dim);
  panels.text(ctx, s, `走一格約 ${h.moveTicks.toFixed(1)} 刻`, c.x, c.y + L * 2, COLORS.dim);
  c = card(ctx, s, panels, lifeR, '生命');
  const cap = hpCap(h.hpMax, state.wounds);
  panels.text(
    ctx,
    s,
    `${state.hp}／${cap}${state.wounds?.length ? `（傷 ${state.wounds.length} 處）` : ''}`,
    c.x,
    c.y,
    COLORS.head,
  );
  const ratio = state.hp / cap;
  bar(ctx, s, c.x, c.y + L * 1.3, c.w, ratio, ratio > 0.5 ? COLORS.good : COLORS.bad);
  c = card(ctx, s, panels, gearR, '裝備（B 換）');
  ['weapon', 'shield', 'armor'].forEach((slot, i) => {
    const gid = hero.gear[slot];
    const name = gid && gid !== 'no-armor' ? itemText(data, gid).name : slot === 'weapon' ? '徒手' : '（空）';
    const wt = gid ? (wearText(slot, gid, hero.wear?.[slot] ?? 0) ?? '') : '';
    panels.text(ctx, s, `${['主手', '副手', '身上'][i]}　${name}`, c.x, c.y + L * i, gid ? COLORS.text : COLORS.line2);
    if (wt) panels.text(ctx, s, wt, c.x + c.w - panels.measure(wt, s), c.y + L * i, COLORS.dim);
  });
  y += bodyR.h + gap;

  // 屬性卡
  const attrRects = row(s, b.x, y, b.w, 6, L * 4.5);
  ATTR_ORDER.forEach((k, i) => {
    const r = attrRects[i];
    const v = hero.attrs[k];
    const cc = card(ctx, s, panels, r, ATTR_NAMES[k]);
    panels.text(ctx, s, `${v}`, cc.x, cc.y, COLORS.head);
    panels.text(ctx, s, `修正 ${signed(attrMod(v))}`, cc.x + panels.measure('00　', s), cc.y, COLORS.text);
    // 用在哪些技能：放得下幾個寫幾個
    let uses = '';
    for (const sk of data.skills.filter((x) => x.attrs.includes(k))) {
      const next = uses ? `${uses}、${sk.name}` : sk.name;
      if (panels.measure(next, s) > cc.w) break;
      uses = next;
    }
    panels.text(ctx, s, uses, cc.x, cc.y + L, COLORS.dim);
    // 投入經驗（屬性維持數值顯示，使用者定）：「投入 40 / 576」，有可用經驗時可以點
    if (v < STAT_CAP) {
      const t = `投入 ${xpText(investedIn(hero, 'attr', k))} / ${trainCost(v)}`;
      const rect = { x: cc.x, y: cc.y + L * 2, w: cc.w, h: L };
      panels.text(ctx, s, t, rect.x, rect.y, free > 0 ? COLORS.good : COLORS.dim);
      hits.push({ rect, attr: k });
    } else panels.text(ctx, s, '已到上限 20', cc.x, cc.y + L * 2, COLORS.dim);
  });
  y += attrRects[0].h + gap;

  // 戰鬥數字
  const fights = [
    ['命中', h.acc],
    ['傷害', diceText(h.dice)],
    ['破甲', h.pv],
    ['閃避', h.ev],
    ['護甲', h.av],
    ['射程', `${h.range} 格`],
    ['速度', h.qn],
  ];
  const tiles = row(s, b.x, y, b.w, fights.length, L * 2 + s.pad * 2);
  fights.forEach(([label, v], i) => {
    drawTile(ctx, s, panels, tiles[i], label, v);
  });
  y += tiles[0].h + gap;

  // 技能：只列學過的（照 Qud，沒學的不佔版面），一排最多 8 張；沒學的寫一行有幾項
  const learned = data.skills.filter((sk) => (hero.skills[sk.id] ?? 0) > 0);
  const per = 8;
  const skH = L * 2 + s.pad * 2;
  panels.text(
    ctx,
    s,
    `技能（學過 ${learned.length} 項，其餘 ${data.skills.length - learned.length} 項還沒學）`,
    b.x,
    y,
    COLORS.dim,
  );
  y += L + s.pad;
  learned.forEach((sk, i) => {
    const r = row(s, b.x, y + Math.floor(i / per) * (skH + s.pad * 2), b.w, per, skH)[i % per];
    const rank = hero.skills[sk.id];
    panels.box(ctx, r, COLORS.panel2, COLORS.line2);
    panels.text(ctx, s, sk.name, r.x + s.pad * 2, r.y + s.pad, COLORS.head);
    panels.text(ctx, s, `${rank} 級　${rankName(rank)}`, r.x + s.pad * 2, r.y + s.pad + L, COLORS.text);
  });
  y += Math.max(1, Math.ceil(learned.length / per)) * (skH + s.pad * 2) + gap;

  // 能力：種族、職業、背景三張卡；資料寫成「名稱：說明」，名稱一行、說明換行排在下面
  const split2 = (a) => {
    const k = a.indexOf('：');
    return k < 0 ? [a, ''] : [a.slice(0, k), a.slice(k + 1)];
  };
  const groups = [
    ['種族能力', raceAbilities(data, hero).map(split2)],
    ['職業能力', cls.abilities.map(split2)],
    [
      '背景',
      bg
        ? [
            [bg.name, bg.feature],
            ['背景裝備', bg.gear.join('、')],
          ]
        : [],
    ],
  ];
  const abRects = row(s, b.x, y, b.w, 3, b.y + b.h - y);
  groups.forEach(([title, items], i) => {
    const cc = card(ctx, s, panels, abRects[i], title);
    let ay = cc.y;
    const bottom = abRects[i].y + abRects[i].h - s.pad * 2;
    for (const [name, desc] of items) {
      // 名稱加一行說明放不下就不畫（不畫出框）
      if (ay + L * (desc ? 2 : 1) > bottom) break;
      panels.text(ctx, s, name, cc.x, ay, COLORS.head);
      ay += L;
      if (desc) ay += panels.para(ctx, s, desc, cc.x, ay, cc.w, COLORS.text);
      ay += s.pad * 2;
    }
  });
  return { hits };
}
