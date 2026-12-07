// 階段 9：製造、修理、熔煉、補給品、耐久與上限的帳（守恆）
import { RNG } from 'rot-js';
import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { planBreak, planCraft, planRepair, planSmelt, planUse, rawOf, repairShare, smeltShare } from './craft.js';
import { apply } from './game-state.js';
import { equip, heroStats, presetHero, unequip } from './hero.js';
import { addWear, brokenSlots, DURABILITY } from './wear.js';

const hero = presetHero(DATA, { race: 'human', cls: 'warrior' }, RNG.clone().setSeed(1));
const base = (bag, stock = bag) => ({ bag: { ...bag }, stock: { ...stock }, hero, hp: 5, combat: null, time: 0 });
let id = 0;
const run = (state, verb, data) =>
  apply(state, { id: id++, time: state.time, actor: 'player', verb, target: null, data, cause: null });
const rng = (seed) => RNG.clone().setSeed(Math.imul(seed + 1, 2654435761) >>> 0); // 小的種子打散開來

test('長劍回推成原料：3 個鐵錠＝6 塊鐵礦，加 1 段木頭（扣現存最多的那種）', () => {
  expect(rawOf(DATA, { item: 'longsword' }, 1, { 'oak-wood': 3, 'pine-wood': 1 })).toEqual({
    'iron-ore': 6,
    'oak-wood': 1,
  });
});

test('鐵錠要鐵砧與材料；燒掉的煤讓出上限，做進鐵錠的鐵礦還算著', () => {
  const s = base({ 'iron-ore': 2, coal: 1 });
  expect(planCraft(DATA, s, 'iron-ingot', false, rng(1)).refused).toBe('anvil');
  expect(planCraft(DATA, base({ 'iron-ore': 1, coal: 1 }), 'iron-ingot', true, rng(1)).refused).toBe('materials');
  const plan = planCraft(DATA, s, 'iron-ingot', true, rng(1));
  expect(plan.chance).toBe(65); // 45 + 5×工藝 4 級，難度 8 再加 20
  const ok = plan.ok ? plan : planCraft(DATA, s, 'iron-ingot', true, rng(99));
  expect(ok.ok).toBe(true);
  const after = run(s, 'craft', ok);
  expect(after.bag).toMatchObject({ 'iron-ore': 0, coal: 0, 'iron-ingot': 1 });
  expect(after.stock).toMatchObject({ 'iron-ore': 2, coal: 0 });
  expect(after.time).toBe(ok.duration);
});

test('難度高的會失敗：沒做成材料不扣、時間加倍；擲 1 失敗損失一半材料', () => {
  const s = base({ 'iron-ingot': 3, 'oak-wood': 1 });
  const plans = Array.from({ length: 60 }, (_, i) => planCraft(DATA, s, 'longsword', true, rng(i)));
  const fail = plans.find((p) => !p.ok && !p.lost);
  expect(fail.spent).toEqual({});
  expect(fail.duration).toBe(DATA.recipes[DATA.recipeIndex.get('longsword')].ticks * 2);
  const lost = plans.find((p) => p.lost);
  if (lost) expect(lost.spent).toEqual({ 'iron-ingot': 2, 'oak-wood': 1 });
  expect(plans.some((p) => p.ok)).toBe(true);
});

test('守恆：採到的鐵礦做成長劍還算著上限，長劍壞掉才讓出；煤做鐵錠時就讓出', () => {
  let s = base({ 'iron-ore': 6, coal: 3, 'oak-wood': 1 });
  // 製造有成功率了，失敗會重試：一直做到背包裡有 3 個鐵錠
  for (let k = 0; (s.bag['iron-ingot'] ?? 0) < 3; k++) {
    const p = planCraft(DATA, s, 'iron-ingot', true, rng(k));
    if (p.refused) throw new Error(`鐵錠做不了：${p.refused}`);
    s = run(s, 'craft', p);
  }
  let p = planCraft(DATA, s, 'longsword', true, rng(7));
  for (let k = 8; !p.ok; k++) p = planCraft(DATA, s, 'longsword', true, rng(k));
  s = run(s, 'craft', p);
  expect(s.stock).toMatchObject({ 'iron-ore': 6, coal: 0, 'oak-wood': 1 });
  expect(s.hero.items.at(-1)).toBe('longsword');
  s = { ...s, hero: equip(DATA, s.hero, 'longsword') };
  s = addWear(s, { weapon: DURABILITY.weapon });
  expect(brokenSlots(s.hero)).toEqual(['weapon']);
  s = run(s, 'break', planBreak(DATA, s, 'weapon'));
  expect(s.hero.gear.weapon).toBe(null);
  expect(s.stock).toMatchObject({ 'iron-ore': 0, 'oak-wood': 0 });
  expect(heroStats(DATA, s.hero).weapon.name).toBe('徒手');
});

test('只有皮能混著湊：3 張皮可以 2 張鹿皮＋1 張狼皮；木頭要同一種', () => {
  const ok = (s, id) => {
    for (let k = 0; k < 40; k++) {
      const p = planCraft(DATA, s, id, false, rng(k));
      if (p.ok) return p;
    }
    throw new Error(`${id} 一直沒做成`);
  };
  const s = base({ 'pelt-deer': 2, 'pelt-wolf': 1 });
  expect(ok(s, 'cure-leather').spent).toEqual({ 'pelt-deer': 2, 'pelt-wolf': 1 });
  const mixed = base({ 'oak-wood': 1, 'pine-wood': 1 });
  expect(planCraft(DATA, mixed, 'staff', false, rng(1)).refused).toBe('materials');
  const one = base({ 'oak-wood': 2 });
  expect(ok(one, 'staff').spent).toEqual({ 'oak-wood': 2 });
});

test('耐久：剩一半破甲 −1、四分之一 −2；換裝時耐久跟著那一件走', () => {
  const h0 = heroStats(DATA, hero).pv;
  const worn = (n) => heroStats(DATA, { ...hero, wear: { weapon: n } }).pv;
  expect(worn(99)).toBe(h0);
  expect(worn(100)).toBe(h0 - 1);
  expect(worn(150)).toBe(h0 - 2);
  const sheet = { ...hero, items: ['dagger'], itemWear: [30], wear: { weapon: 120 } };
  const next = equip(DATA, sheet, 'dagger');
  expect(next.wear.weapon).toBe(30);
  expect(next.itemWear).toEqual([120]);
  // 脫下：放回背包、耐久跟著走，主手變徒手
  const off = unequip(next, 'weapon');
  expect(off.gear.weapon).toBe(null);
  expect(off.items.at(-1)).toBe('dagger');
  expect(off.itemWear.at(-1)).toBe(30);
  expect(heroStats(DATA, off).weapon.name).toBe('徒手');
  expect(unequip(off, 'weapon').refused).toBe('empty');
});

test('工藝讓修理省料（最低一成）、熔煉多回收（最多八成）', () => {
  expect(repairShare(0)).toBe(0.25);
  expect(repairShare(10)).toBe(0.2);
  expect(repairShare(20)).toBe(0.15);
  expect(repairShare(60)).toBe(0.1);
  expect(smeltShare(0)).toBe(0.5);
  expect(smeltShare(10)).toBe(0.6);
  expect(smeltShare(20)).toBe(0.7);
  expect(smeltShare(60)).toBe(0.8);
  const s = {
    ...base({ 'iron-ingot': 9, flax: 2 }),
    hero: {
      ...hero,
      skills: { ...hero.skills, craft: 20 },
      gear: { ...hero.gear, weapon: 'longsword' },
      wear: { weapon: 50 },
      items: ['longsword'],
    },
    stock: { 'iron-ore': 6, 'oak-wood': 1 },
  };
  expect(planRepair(DATA, s, 'weapon', true).spent).toEqual({ 'iron-ingot': 1 }); // 3 × 0.15 → 進位 1
  expect(planSmelt(DATA, s, 0, true).got).toEqual({ 'iron-ingot': 2 }); // 3 × 0.7 → 捨去 2
});

test('修理花主料的兩成五、修回滿；熔煉拿回一半金屬錠；繃帶回生命、用掉的亞麻讓出上限', () => {
  const s = {
    ...base({ 'iron-ingot': 1, flax: 2 }),
    hero: { ...hero, gear: { ...hero.gear, weapon: 'longsword' }, wear: { weapon: 50 } },
  };
  const r = planRepair(DATA, s, 'weapon', true);
  expect(r.spent).toEqual({ 'iron-ingot': 1 });
  expect(run(s, 'repair', r).hero.wear.weapon).toBe(0);
  expect(planRepair(DATA, s, 'weapon', false).refused).toBe('anvil');
  const withSword = { ...s, hero: { ...s.hero, items: ['longsword'] }, stock: { 'iron-ore': 6, 'oak-wood': 1 } };
  const m = planSmelt(DATA, withSword, 0, true);
  expect(m.got).toEqual({ 'iron-ingot': 1 });
  expect(m.released).toEqual({ 'iron-ore': 4, 'oak-wood': 1 });
  const b = run(
    base({ bandage: 1 }, { flax: 2 }),
    'use',
    planUse(DATA, base({ bandage: 1 }, { flax: 2 }), 'bandage', rng(3)),
  );
  expect(b.hp).toBeGreaterThan(5);
  expect(b.stock.flax).toBe(0);
  expect(b.bag.bandage).toBe(0);
});
