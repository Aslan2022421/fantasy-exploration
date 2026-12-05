// 察覺、機動、靈巧接到現有行為（design/FREEBUFF.md 定稿第 3、4、6 題）
import { RNG } from 'rot-js';
import { describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { planCraft, planUse } from './craft.js';
import { heroStats, presetHero } from './hero.js';
import { deftnessFactor, handTicks, mobilityMs, sightRange } from './skill-effects.js';

const hero = presetHero(DATA, { race: 'human', cls: 'warrior' }, RNG.clone().setSeed(1));
const state = (skills = {}, bag = {}) => ({
  bag: { ...bag },
  stock: { ...bag },
  hero: { ...hero, skills: { ...hero.skills, ...skills } },
  hp: 5,
  combat: null,
  time: 0,
});
const rng = (seed) => RNG.clone().setSeed(Math.imul(seed + 7, 2654435761) >>> 0);

describe('察覺：視野半徑', () => {
  test('9 起、每 2 級 +1、再加感知修正', () => {
    expect(sightRange(0, 0)).toBe(9);
    expect(sightRange(4, -1)).toBe(10); // 建角後：察覺 4 級、人類感知 9
    expect(sightRange(10, 1)).toBe(15);
  });

  test('夾在 6～20 格', () => {
    expect(sightRange(0, -5)).toBe(6); // 9 − 5 = 4 → 夾到 6
    expect(sightRange(20, 5)).toBe(20);
  });

  test('冒險者的視野照察覺算；建角後跟原本的固定 10 格一樣', () => {
    expect(heroStats(DATA, hero).sight).toBe(10);
    // 察覺 20 級：9 + 10 − 1（人類感知 9）＝18
    const sharp = { ...hero, skills: { ...hero.skills, perception: 20 } };
    expect(heroStats(DATA, sharp).sight).toBe(18);
    const eagle = { ...sharp, attrs: { ...hero.attrs, per: 18 } };
    expect(heroStats(DATA, eagle).sight).toBe(20);
  });
});

describe('機動：只加移動速度 MS', () => {
  test('每級 +1，上限 +20，QN 不動', () => {
    expect(mobilityMs(0)).toBe(0);
    expect(mobilityMs(4)).toBe(4);
    expect(mobilityMs(25)).toBe(20);
  });

  test('走一格變快、攻擊不變（QN 沒動）', () => {
    const slow = heroStats(DATA, { ...hero, skills: { ...hero.skills, mobility: 0 } });
    const fast = heroStats(DATA, { ...hero, skills: { ...hero.skills, mobility: 10 } });
    expect(fast.ms).toBe(slow.ms + 10);
    expect(fast.moveTicks).toBeLessThan(slow.moveTicks);
    expect(fast.qn).toBe(slow.qn);
    expect(fast.ticks).toBe(slow.ticks);
  });
});

describe('靈巧：手工動作變快', () => {
  test('每級 −2%、最低 0.6', () => {
    expect(deftnessFactor(0)).toBe(1);
    expect(deftnessFactor(4)).toBeCloseTo(0.92);
    expect(deftnessFactor(20)).toBeCloseTo(0.6);
    expect(deftnessFactor(30)).toBeCloseTo(0.6);
  });

  test('刻數取整，最少 1 刻', () => {
    expect(handTicks(50, 4)).toBe(46);
    expect(handTicks(9, 0)).toBe(9);
    expect(handTicks(1, 20)).toBe(1);
  });

  test('製造、用補給品的時間跟著變短；成功率不變（省材料沒做）', () => {
    const s = state({ craft: 4 }, { 'iron-ore': 2, coal: 1, bandage: 1 });
    const plain = planCraft(DATA, s, 'iron-ingot', true, rng(1));
    const quick = planCraft(
      DATA,
      { ...s, hero: { ...s.hero, skills: { ...s.hero.skills, deftness: 20 } } },
      'iron-ingot',
      true,
      rng(1),
    );
    expect(quick.chance).toBe(plain.chance);
    expect(quick.duration).toBe(Math.max(1, Math.round(plain.duration * 0.6)));
    // 失敗的時間也是加倍後再縮短
    const use = planUse(DATA, s, 'bandage');
    const fastUse = planUse(DATA, { ...s, hero: { ...s.hero, skills: { ...s.hero.skills, deftness: 20 } } }, 'bandage');
    expect(fastUse.duration).toBeLessThan(use.duration);
  });
});
