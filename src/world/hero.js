// 冒險者：建角的選擇（choices）組成 sheet，寫進開局紀錄（只放 id 與數字）；各種數值由這裡從 sheet 算出來。
// 建角順序：種族 → 職業 → 職業的 2 點 → 背景 → 職業技能 → 裝備。
// 屬性由種族決定（總和 60），職業的 2 點只能加在職業的兩項主要屬性（使用者定）。
// 生命與速度不看身高體格，照種族的基礎值加職業（使用者定，v0.1.7）

import { START_SKILL, STAT_CAP, trainCost } from './growth.js';
import { actTicks, attrMod, stepTicks } from './rules.js';
import { mobilityMs, sightRange } from './skill-effects.js';
import { slotPenalty } from './wear.js';

export const CLASS_POINTS = 2;
// 主手空著（武器壞掉）：比匕首再弱一點（提議）
export const UNARMED = {
  id: null,
  name: '徒手',
  category: 'unarmed',
  dice: [1, 3],
  acc: 0,
  pv: 0,
  type: 'blunt',
  finesse: false,
  twoHanded: false,
  traits: [],
};
// 戰鬥數字的基本值（v0.1.7，雛形 tools/proto-combat.mjs 量過）
export const BASE = { acc: 20, ev: 10, pv: 4 };
const ACC_PER_MOD = 3; // 命中：每點屬性修正 +3
const ACC_PER_SKILL = 1; // 命中：武器戰鬥（遠程是遠程武器）每級 +1（技能 0～20 級，v0.1.7）
const EV_PER_MOD = 2; // 閃避：每點敏捷修正 +2
const EV_PER_SKILL = 0.5; // 閃避：運動每級 +0.5（捨去）
const TRAINING_ACC = 3; // 戰士的武器訓練
export const MAX_ATTR = STAT_CAP;

const get = (list, index, id) => list[index.get(id)];
export const raceOf = (data, id) => get(data.races, data.raceIndex, id) ?? data.races[0];
export const classOf = (data, id) => get(data.classes, data.classIndex, id) ?? data.classes[0];

// 種族帶來的生命、速度、移動速度、閃避加成
// 混血（使用者定：種族＋種族）：sheet.race2 是第二個種族，屬性、生命、速度、移動速度、閃避加成都取兩邊的平均（捨去）
const avg = (a, b) => Math.floor((a + b) / 2);
export function raceStats(data, sheet) {
  const r = raceOf(data, sheet.race);
  const one = { hp: r.hp, qn: r.qn, ms: r.ms, ev: r.ev ?? 0 };
  if (!sheet.race2) return one;
  const s = raceOf(data, sheet.race2);
  return { hp: avg(r.hp, s.hp), qn: avg(r.qn, s.qn), ms: avg(r.ms, s.ms), ev: avg(one.ev, s.ev ?? 0) };
}

export function raceAttrs(data, race, race2) {
  const a = raceOf(data, race).attrs;
  if (!race2) return { ...a };
  const b = raceOf(data, race2).attrs;
  return Object.fromEntries(Object.keys(a).map((k) => [k, avg(a[k], b[k])]));
}

// 「人類」或「人類與精靈的混血」
export function raceName(data, sheet) {
  const r = raceOf(data, sheet.race);
  return sheet.race2 ? `${r.name}與${raceOf(data, sheet.race2).name}的混血` : r.name;
}

// 代表字元：混血是兩個種族的字並排（「◇Ω」）
export function raceIcon(data, sheet) {
  const r = raceOf(data, sheet.race);
  return sheet.race2 ? `${r.icon}${raceOf(data, sheet.race2).icon}` : r.icon;
}

// 混血的種族能力：兩邊各取第一項
export function raceAbilities(data, sheet) {
  const r = raceOf(data, sheet.race);
  if (!sheet.race2) return r.abilities;
  return [r.abilities[0], raceOf(data, sheet.race2).abilities[0]].filter(Boolean);
}

// 這個職業的技能步驟要選幾項、從哪些選：背景已經有的不能再選；不夠選就開放其他還沒學的技能（規則草案第四章）
// 混血有一邊是人類也算多才（race2 是混血的第二個種族）
export function skillOptions(data, cls, background, race, race2 = null) {
  const c = classOf(data, cls);
  const bg = data.backgrounds[data.backgroundIndex.get(background)];
  const have = new Set(bg?.skills ?? []);
  const versatile = raceOf(data, race).extraSkill || (race2 && raceOf(data, race2).extraSkill);
  const need = 2 + (versatile ? 1 : 0);
  let options = c.skillChoices.filter((s) => !have.has(s));
  if (options.length < need)
    options = [...options, ...data.skills.map((s) => s.id).filter((s) => !have.has(s) && !options.includes(s))];
  return { need, options };
}

// choices：{ race, cls, bonus: { 屬性: 點數 }, background, skills: [職業技能], weapon, armor, shield }
export function buildSheet(data, choices) {
  const r = raceOf(data, choices.race);
  const race2 = choices.race2 && choices.race2 !== r.id ? raceOf(data, choices.race2).id : null;
  const c = classOf(data, choices.cls);
  const bg = data.backgrounds[data.backgroundIndex.get(choices.background)] ?? null;
  const attrs = raceAttrs(data, r.id, race2);
  for (const [k, n] of Object.entries(choices.bonus ?? {})) attrs[k] = Math.min(MAX_ATTR, attrs[k] + n);
  const skills = {};
  for (const s of [...(bg?.skills ?? []), ...(choices.skills ?? [])]) skills[s] = START_SKILL;
  // 起始裝備：拿在手上的是選的那把；pick all 的其他武器放背包；雙手武器配盾牌時盾牌放背包
  const weapon = choices.weapon ?? c.kit.weapons[0];
  const items = c.kit.pick === 'all' ? c.kit.weapons.filter((w) => w !== weapon) : [];
  const shieldId = c.kit.shield && choices.shield ? data.armors.find((a) => a.kind === 'shield')?.id : null;
  const twoHanded = get(data.weapons, data.weaponIndex, weapon)?.twoHanded;
  if (shieldId && twoHanded) items.push(shieldId);
  return {
    race: r.id,
    ...(race2 ? { race2 } : {}), // 混血的第二個種族
    cls: c.id,
    background: bg?.id ?? null,
    level: 1,
    attrs,
    skills, // 技能 → 等級（初學 1、專家 2、大師 3）
    gear: { weapon, armor: choices.armor ?? c.kit.armors[0], shield: twoHanded ? null : shieldId },
    items, // 背包裡的裝備（id）
  };
}

// 不走建角畫面時（網址 ?class=&race=、測試）的預設選擇：主要屬性各 +1、清單前面的技能、第一組裝備、能帶盾牌就帶
export function defaultChoices(data, { race, cls } = {}) {
  const r = raceOf(data, race);
  const c = classOf(data, cls);
  const background = data.backgrounds[0]?.id ?? null;
  const { need, options } = skillOptions(data, c.id, background, r.id);
  return {
    race: r.id,
    cls: c.id,
    bonus: Object.fromEntries(c.mainAttrs.map((k) => [k, 1])),
    background,
    skills: options.slice(0, need),
    weapon: c.kit.weapons[0],
    armor: c.kit.armors[0],
    shield: c.kit.shield,
  };
}

export const presetHero = (data, options) => buildSheet(data, defaultChoices(data, options));

// 換上背包裡的一件裝備：回傳新的 sheet；不能換回傳 { refused }。
// 武器換主手（雙手武器會把盾牌收進背包）；護甲換身上；盾牌換副手（拿雙手武器時不行）
// 耐久跟著那一件走：背包裡的記在 itemWear（跟 items 一一對應），身上的記在 wear（wear.js）
export function equip(data, sheet, id) {
  if (!sheet.items.includes(id)) return { refused: 'gone' };
  const items = [...sheet.items];
  const itemWear = items.map((_, i) => sheet.itemWear?.[i] ?? 0);
  const at = items.indexOf(id);
  const used = itemWear[at];
  items.splice(at, 1);
  itemWear.splice(at, 1);
  const gear = { ...sheet.gear };
  const wear = { ...(sheet.wear ?? {}) };
  const stow = (slot) => {
    items.push(gear[slot]);
    itemWear.push(wear[slot] ?? 0);
  };
  const put = (slot) => {
    gear[slot] = id;
    wear[slot] = used;
  };
  const weapon = get(data.weapons, data.weaponIndex, id);
  const armor = get(data.armors, data.armorIndex, id);
  if (weapon) {
    if (gear.weapon) stow('weapon');
    put('weapon');
    if (weapon.twoHanded && gear.shield) {
      stow('shield');
      gear.shield = null;
      wear.shield = 0;
    }
  } else if (armor?.kind === 'shield') {
    if (get(data.weapons, data.weaponIndex, gear.weapon)?.twoHanded) return { refused: 'twohand' };
    if (gear.shield) stow('shield');
    put('shield');
  } else if (armor) {
    if (gear.armor && gear.armor !== 'no-armor') stow('armor');
    put('armor');
  } else return { refused: 'gone' };
  return { ...sheet, gear, items, itemWear, wear };
}

// 脫下身上那一格（weapon、shield、armor）放回背包，耐久跟著走；空的格子回傳 { refused }
export function unequip(sheet, slot) {
  const id = sheet.gear[slot];
  if (!id || id === 'no-armor') return { refused: 'empty' };
  const items = [...sheet.items, id];
  const itemWear = [...sheet.items.map((_, i) => sheet.itemWear?.[i] ?? 0), sheet.wear?.[slot] ?? 0];
  return {
    ...sheet,
    gear: { ...sheet.gear, [slot]: null },
    items,
    itemWear,
    wear: { ...(sheet.wear ?? {}), [slot]: 0 },
  };
}

// 已經投進一項技能或屬性、還沒滿一級的經驗（sheet.xpIn 的鍵是「skill:precision」「attr:str」）
export const investedIn = (sheet, kind, id) => sheet.xpIn?.[`${kind}:${id}`] ?? 0;

// 把可用經驗投進一項技能或屬性（kind 是 'skill' 或 'attr'；可以只投一部分，使用者定）：
// 最多投到這一級滿（價格見 growth.js 的 trainCost），滿了就升 1 級、投入歸零。
// 回傳 { sheet, cost 這次投了多少, leveled }；到上限、沒有可用經驗回傳 { refused }
export function train(sheet, kind, id, free) {
  const now = kind === 'attr' ? sheet.attrs[id] : (sheet.skills[id] ?? 0);
  if (now == null) return { refused: 'gone' };
  if (now >= STAT_CAP) return { refused: 'max' };
  if (!(free > 0)) return { refused: 'xp' };
  const key = `${kind}:${id}`;
  const have = investedIn(sheet, kind, id);
  const need = trainCost(now);
  const cost = Math.min(free, need - have);
  const leveled = have + cost >= need;
  const xpIn = { ...(sheet.xpIn ?? {}), [key]: leveled ? 0 : have + cost };
  const level = leveled ? now + 1 : now;
  const next =
    kind === 'attr'
      ? { ...sheet, xpIn, attrs: { ...sheet.attrs, [id]: level } }
      : { ...sheet, xpIn, skills: { ...sheet.skills, [id]: level } };
  return { sheet: next, cost, leveled };
}

// 把這一級已經投進去、還沒滿的經驗拿回來（K 視窗的「－」）；練滿的級數不退。沒投過回傳 { refused }
export function untrain(sheet, kind, id) {
  const refund = investedIn(sheet, kind, id);
  if (!refund) return { refused: 'none' };
  return { sheet: { ...sheet, xpIn: { ...sheet.xpIn, [`${kind}:${id}`]: 0 } }, refund };
}

// 從 sheet 算出戰鬥要用的數字。hunger 是飢餓的係數（body.js 的 hungerFactor）：技能等級打折，
// 屬性與裝備的修正不打折（極餓 ⋯×0.5，暫定）
export function heroStats(data, sheet, hunger = 1) {
  const c = classOf(data, sheet.cls);
  const m = Object.fromEntries(Object.entries(sheet.attrs).map(([k, v]) => [k, attrMod(v)]));
  const weapon = get(data.weapons, data.weaponIndex, sheet.gear.weapon) ?? UNARMED;
  const armor = get(data.armors, data.armorIndex, sheet.gear.armor) ?? get(data.armors, data.armorIndex, 'no-armor');
  // 雙手武器佔兩手，盾牌不能用
  const shield = sheet.gear.shield && !weapon.twoHanded ? get(data.armors, data.armorIndex, sheet.gear.shield) : null;
  const skill = (id) => Math.round((sheet.skills[id] ?? 0) * hunger) + (armor.penalties[id] ?? 0);
  const ranged = weapon.range != null;
  // 近戰用力量（靈巧武器取力量、敏捷高的），遠程用敏捷；遠程的破甲不加屬性
  const hitMod = ranged ? m.dex : weapon.finesse ? Math.max(m.str, m.dex) : m.str;
  const training = c.training && c.training === weapon.category ? TRAINING_ACC : 0;
  // 磨損、破損：武器破甲、護甲 AV、盾牌的 AV 與閃避各減 1、2（wear.js），最少 0
  const shieldWear = shield ? slotPenalty(sheet, 'shield') : 0;
  const shieldAv = shield ? Math.max(0, shield.av - shieldWear) : 0;
  const shieldEv = shield ? Math.max(0, shield.ev - shieldWear) : 0;
  const race = raceStats(data, sheet);
  const qn = race.qn + (c.qn ?? 0);
  const ms = race.ms + (c.ms ?? 0) + mobilityMs(skill('mobility'));
  return {
    mods: m,
    weapon,
    armor,
    shield,
    ranged,
    range: weapon.range ?? 1,
    acc: BASE.acc + ACC_PER_MOD * hitMod + ACC_PER_SKILL * skill('precision') + weapon.acc + training,
    ev: Math.max(
      1,
      BASE.ev + EV_PER_MOD * m.dex + Math.floor(EV_PER_SKILL * skill('athletics')) + armor.ev + shieldEv + race.ev,
    ),
    av: Math.max(0, armor.av - slotPenalty(sheet, 'armor')) + shieldAv,
    pv: Math.max(0, BASE.pv + (ranged ? 0 : Math.max(0, hitMod)) + weapon.pv - slotPenalty(sheet, 'weapon')),
    dice: weapon.dice,
    sneak: c.sneak ?? 0,
    hpMax: race.hp + c.hp + c.hpPerLevel * (sheet.level - 1),
    qn,
    ms,
    sight: sightRange(skill('perception'), m.per), // 視野半徑（格），spot、掠食撲上來都用這一把尺
    ticks: actTicks(qn), // 一個動作（攻擊、換裝備）的基本刻數，實際照 rules.js 的 paced 浮動
    moveTicks: stepTicks(qn, ms), // 走一格
  };
}
