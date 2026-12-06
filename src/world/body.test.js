// 食物與傷勢（body.js、craft.js 的 planEat 與 planTreat）
import { RNG } from 'rot-js';
import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { FOOD_MAX, foodRate, hpCap, tick, woundFrom, woundLoss } from './body.js';
import { planEat, planTreat } from './craft.js';
import { apply } from './game-state.js';
import { heroStats, presetHero } from './hero.js';
import { TICKS_PER_HOUR } from './rules.js';

const hero = presetHero(DATA, { race: 'human', cls: 'warrior' }, RNG.clone().setSeed(1));
const hpMax = heroStats(DATA, hero).hpMax;
const base = (patch = {}) => ({
  bag: {},
  stock: {},
  hero,
  hp: hpMax,
  combat: null,
  time: 0,
  food: 100,
  starve: 0,
  wounds: [],
  ...patch,
});
let id = 0;
const run = (state, verb, data) =>
  apply(state, { id: id++, time: state.time, actor: 'player', verb, target: null, data, cause: null });
const rng = (seed) => RNG.clone().setSeed(Math.imul(seed + 1, 2654435761) >>> 0);

test('飽食照時間掉，生存越高越耐餓；吃一份生肉回飽食、用掉一份', () => {
  expect(foodRate(0)).toBe(2);
  expect(foodRate(20)).toBe(1);
  const walked = run(base(), 'move', { to: { x: 1, y: 0 }, duration: TICKS_PER_HOUR * 2 });
  expect(walked.food).toBe(96);
  const meat = base({ bag: { 'meat-boar': 1 }, food: 50 });
  const plan = planEat(DATA, meat, 'meat-boar');
  expect(plan.food).toBeGreaterThan(50);
  const after = run(meat, 'eat', plan);
  expect(after.food).toBeCloseTo(plan.food, 0); // 吃的這一個動作也會掉一點飽食
  expect(after.bag['meat-boar']).toBe(0);
  expect(after.time).toBe(plan.duration);
  expect(planEat(DATA, base({ food: FOOD_MAX, bag: { 'meat-boar': 1 } }), 'meat-boar').refused).toBe('food-full');
  expect(planEat(DATA, base({ bag: { 'meat-boar': 1 }, combat: {} }), 'meat-boar').refused).toBe('busy');
  expect(planEat(DATA, base({ bag: {} }), 'meat-boar').refused).toBe('gone');
});

test('飽食 0 時每小時掉 1 點生命，不會餓死；吃東西把餓的刻數歸零', () => {
  const hungry = run(base({ food: 0, hp: 10 }), 'rest', { hp: 10, day: 0, rests: 1, duration: TICKS_PER_HOUR * 4 });
  expect(hungry.food).toBe(0);
  expect(hungry.hp).toBe(6);
  const near = run(base({ food: 0, hp: 2 }), 'move', { to: { x: 1, y: 0 }, duration: TICKS_PER_HOUR * 5 });
  expect(near.hp).toBe(1);
  const plan = planEat(DATA, base({ food: 0, bag: { 'meat-boar': 1 } }), 'meat-boar');
  expect(run(base({ food: 0, starve: 1800, bag: { 'meat-boar': 1 } }), 'eat', plan).starve).toBe(0);
});

test('傷勢壓低生命上限，最多四成；重擊才留下傷勢', () => {
  expect(woundLoss(hpMax, [])).toBe(0);
  expect(hpCap(hpMax, [{ sev: 1, part: '腿' }])).toBeLessThan(hpMax);
  expect(woundLoss(hpMax, Array(12).fill({ sev: 3, part: '頭' }))).toBe(Math.floor(hpMax * 0.4));
  const die = rng(5);
  expect(woundFrom(hpMax * 0.1, hpMax, [], die)).toBeNull();
  expect(woundFrom(hpMax * 0.2, hpMax, [], die).sev).toBe(1);
  expect(woundFrom(hpMax * 0.35, hpMax, [], die).sev).toBe(2);
  expect(woundFrom(hpMax * 0.6, hpMax, [], die).sev).toBe(3);
  expect(woundFrom(hpMax * 0.6, hpMax, Array(4).fill({ sev: 1, part: '腿' }), die)).toBeNull();
  // 加了一處傷，生命被壓到新的上限
  const s = tick({ ...base({ wounds: [{ sev: 2, part: '胸腹' }] }) }, base());
  expect(s.hp).toBe(hpCap(hpMax, s.wounds));
});

test('包紮：成功把最重的一處降一級、回生命；失敗白花一份、時間加倍；沒有傷不能包', () => {
  const wounded = base({
    bag: { bandage: 2 },
    stock: { bandage: 2 },
    hp: 5,
    wounds: [
      { sev: 3, part: '胸腹' },
      { sev: 1, part: '手臂' },
    ],
  });
  // 同一個種子的第一顆骰子跟種子連動，取一段找成功與失敗各一筆
  const plans = Array.from({ length: 80 }, (_, i) => planTreat(DATA, wounded, 'bandage', rng(i)));
  const ok = plans.find((p) => p.ok);
  expect(ok.sev).toBe(3);
  expect(ok.wounds).toEqual([
    { sev: 2, part: '胸腹' },
    { sev: 1, part: '手臂' },
  ]);
  expect(ok.hp).toBeGreaterThan(5);
  const after = run(wounded, 'treat', ok);
  expect(after.bag.bandage).toBe(1);
  expect(after.wounds[0].sev).toBe(2);
  expect(after.time).toBe(ok.duration);
  const bad = plans.find((p) => !p.ok);
  expect(bad.wounds).toEqual(wounded.wounds);
  expect(bad.heal).toBe(0);
  expect(run(wounded, 'treat', bad).wounds).toEqual(wounded.wounds);
  expect(bad.duration).toBeGreaterThan(ok.duration);
  expect(planTreat(DATA, base({ bag: { bandage: 1 } }), 'bandage', rng(1)).refused).toBe('nowound');
  expect(planTreat(DATA, base({ bag: {} }), 'bandage', rng(1)).refused).toBe('gone');
});
