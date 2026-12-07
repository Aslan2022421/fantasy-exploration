import { describe, expect, it } from 'vitest';
import { DATA } from '../data/load.js';
import { newGame } from './game.js';
import { apply, emptyState } from './game-state.js';
import { presetHero } from './hero.js';
import {
  applyRegard,
  buyPrice,
  haggleChance,
  haggleDc,
  performIncome,
  performRegard,
  priceOff,
  regardAt,
  sellPrice,
} from './regard.js';
import { shopkeeperOf } from './shopkeeper.js';

const hero = (over = {}) => ({
  cls: 'warrior',
  attrs: { cha: 10 },
  skills: { influence: 0, performance: 0 },
  ...over,
});

describe('好感度與價格', () => {
  it('買價每點好感度便宜 2%，最多 20%', () => {
    for (const [regard, want] of [
      [0, 100],
      [5, 90],
      [10, 80],
      [20, 80],
    ]) {
      const state = { regard: { v: regard }, hero: hero() };
      expect(buyPrice(100, state, 'v')).toBe(want);
    }
  });

  it('賣價每點好感度多 1%，最多 10%', () => {
    const state = { regard: { v: 10 }, hero: hero() };
    expect(sellPrice(20, state, 'v')).toBe(22);
    expect(sellPrice(20, { regard: { v: 40 }, hero: hero() }, 'v')).toBe(22);
  });

  it('談成的折扣只算那一座聚落，跟好感度取高的那一項', () => {
    const state = { regard: { v: 3 }, haggle: { v: { day: 0, n: 1, off: 0.25 } }, hero: hero() };
    expect(priceOff(state, 'v')).toBe(0.25);
    expect(buyPrice(100, state, 'v')).toBe(75);
    expect(priceOff(state, 'w')).toBe(0);
  });
});

describe('談價與表演', () => {
  it('談價難度 16，同一天每多一次 +2；等級與魅力加成功率', () => {
    const state = { time: 0, hero: hero({ skills: { influence: 4, performance: 0 } }) };
    expect(haggleDc(state, 'v', 0)).toBe(16);
    const again = { ...state, haggle: { v: { day: 0, n: 2 } } };
    expect(haggleDc(again, 'v', 0)).toBe(20);
    // 4 級、魅力 10（修正 0）、難度 16：50 + 12 − 20 = 42
    expect(haggleChance(state, 'v', 0)).toBe(42);
    const charming = { time: 0, hero: hero({ attrs: { cha: 16 }, skills: { influence: 4, performance: 0 } }) };
    expect(haggleChance(charming, 'v', 0)).toBe(51);
  });

  it('表演收入照聚落大小、吟遊詩人 ×1.5；每 5 級好感度 +1', () => {
    const state = { hero: hero({ skills: { influence: 0, performance: 6 } }) };
    expect(performIncome(state, 'village')).toBe(9); // 3 + 6 + 0
    expect(performIncome(state, 'town')).toBe(18);
    expect(performIncome(state, 'city')).toBe(27);
    const bard = { hero: hero({ cls: 'bard', skills: { influence: 0, performance: 6 } }) };
    expect(performIncome(bard, 'village')).toBe(14); // 9 × 1.5 = 13.5
    expect(performRegard(4)).toBe(0);
    expect(performRegard(6)).toBe(1);
    expect(performRegard(14)).toBe(2);
  });
});

describe('好感度從紀錄來（第二輪 B1）', () => {
  const world = { settlesNear: () => [{ id: 'v', name: '野莓村', plaza: { x: 2, y: 3 } }] };

  it('清據點 +2、打倒會攻擊人的生物 +1，只算 48 格內的聚落，最多 10', () => {
    const state = { regard: { v: 3 } };
    const nest = regardAt(world, state, { x: 0, y: 0 }, 'nest')[0];
    expect(nest.verb).toBe('regard');
    expect(nest.data).toEqual({ settle: 'v', settleName: '野莓村', why: 'nest', add: 2, total: 5 });
    expect(applyRegard(state, { ...nest, id: 1 }).regard.v).toBe(5);
    const kill = regardAt(world, { regard: { v: 10 } }, { x: 0, y: 0 }, 'kill')[0];
    expect(kill.data.total).toBe(10);
    const fresh = regardAt(world, { regard: {} }, { x: 0, y: 0 }, 'kill')[0];
    expect(applyRegard({ regard: {} }, { ...fresh, id: 2 }).regard.v).toBe(1);
  });
});

describe('好感度與表演的紀錄', () => {
  it('談價只記下折扣與次數，不動好感度', () => {
    const state = { ...emptyState(), hero: presetHero(DATA, {}), regard: { v: 3 } };
    const next = apply(state, {
      id: 1,
      time: 0,
      verb: 'haggle',
      data: { settle: 'v', day: 0, n: 1, off: 0.1 },
    });
    expect(next.haggle.v).toEqual({ day: 0, n: 1, off: 0.1 });
    expect(next.regard.v).toBe(3);
  });

  it('在起點村莊談價與表演：遊戲接線、一天一次', () => {
    const game = newGame(20261112);
    const id = game.world.startVillage.id;
    const money = game.state.money;
    // 談價要找店主：站到櫃檯旁邊（不然會被 shopkeeper.js 擋下）
    const keeper = shopkeeperOf(game.world.seed, DATA, game.world.startVillage);
    game.state.player = { ...game.state.player, x: keeper.member.x + 1, y: keeper.member.y };
    const regardBefore = structuredClone(game.state.regard);
    expect(game.haggle().verb).toBe('haggle');
    expect(game.state.haggle[id].n).toBe(1);
    // 第二輪 B1：談價成敗都不再動好感度
    expect(game.state.regard).toEqual(regardBefore);
    const rec = game.perform();
    expect(rec.verb).toBe('perform');
    expect(game.state.money).toBe(money + rec.data.income);
    expect(game.perform().refused).toBe('performed');
  }, 60000); // 生世界很重：五十幾個測試檔一起跑時會超過預設的 15 秒

  it('表演加錢、好感度，時間往前半小時', () => {
    const state = { ...emptyState(), money: 5, hero: presetHero(DATA, {}) };
    const next = apply(state, {
      id: 1,
      time: 100,
      verb: 'perform',
      data: { settle: 'v', day: 0, income: 9, money: 14, regard: { v: 1 }, duration: 7200 },
    });
    expect(next.money).toBe(14);
    expect(next.regard.v).toBe(1);
    expect(next.perform.v).toEqual({ day: 0 });
    expect(next.time).toBe(7300);
  });
});
