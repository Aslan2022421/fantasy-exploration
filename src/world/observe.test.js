// 查看生物：學識看得懂數字（20% + 4%×L）、洞察判斷強弱（design/FREEBUFF.md 定稿第 10、18 題）
import { RNG } from 'rot-js';
import { describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { emptyGrowth } from './growth.js';
import { heroStats, presetHero } from './hero.js';
import { planObserve } from './observe.js';
import { checkChance } from './rules.js';

const hero = heroStats(DATA, presetHero(DATA, { race: 'human', cls: 'warrior' }, RNG.clone().setSeed(1)));
const state = (skills = {}, know = {}) => ({ know, hero: { skills }, growth: emptyGrowth() });
const wolf = { species: DATA.speciesIndex.get('wolf'), hp: 15 };
const troll = { species: DATA.speciesIndex.get('troll'), hp: 60 };
// 假的骰子：getUniform 給學識那一擲、getUniformInt 給洞察那一擲
const rng = (u, roll = 99) => ({ getUniform: () => u, getUniformInt: () => roll });

describe('查看：學識看得懂數字', () => {
  test('機率 20% + 4%×等級，20 級一定看得懂', () => {
    expect(planObserve(DATA, hero, state({ lore: 0 }), wolf, rng(0.5)).lore).toBe(false);
    expect(planObserve(DATA, hero, state({ lore: 0 }), wolf, rng(0.1)).lore).toBe(true);
    expect(planObserve(DATA, hero, state({ lore: 20 }), wolf, rng(0.99)).lore).toBe(true);
  });

  test('看懂數字就不用再花時間（強弱只判第一次）', () => {
    expect(planObserve(DATA, hero, state({}, { wolf: { lore: true, judge: 'even' } }), wolf, rng(0.5))).toEqual({
      refused: 'known',
    });
    expect(planObserve(DATA, hero, state({}, { wolf: { lore: true, judge: null } }), wolf, rng(0.5))).toEqual({
      refused: 'known',
    });
  });
});

describe('查看：洞察判斷強弱', () => {
  test('共用檢定，體型越大越難看清', () => {
    const small = planObserve(DATA, hero, state({}), wolf, rng(0.99));
    const big = planObserve(DATA, hero, state({}), troll, rng(0.99));
    expect(small.chance).toBe(checkChance(50, 3, 0, hero.mods.per, 12));
    expect(big.chance).toBeLessThan(small.chance);
    expect(small.judge).toBeNull(); // 擲 99 沒過，看不出來
  });

  test('過了才寫強弱：生命高的是強、差一倍以上是弱', () => {
    const judge = (hp) => planObserve(DATA, hero, state({}), { ...wolf, hp }, rng(0.99, 1)).judge;
    expect(judge(hero.hpMax + 1)).toBe('strong');
    expect(judge(hero.hpMax)).toBe('even');
    expect(judge(Math.floor(hero.hpMax / 2) - 1)).toBe('weak');
  });
});
