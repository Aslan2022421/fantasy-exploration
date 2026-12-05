import { describe, expect, it } from 'vitest';
import { DATA } from '../data/load.js';
import { planBuy, planSell, stockOf } from './trade.js';

describe('雜貨鋪：買賣', () => {
  const state = (over = {}) => ({
    money: 100,
    bag: { 'pelt-elk': 3, 'meat-elk': 2 },
    stock: { 'pelt-elk': 3, 'meat-elk': 2 },
    hero: { items: ['dagger'], itemWear: [0] },
    ...over,
  });

  it('賣：整疊賣掉，錢進帳，背包與現存扣掉', () => {
    const s = state();
    const r = planSell(DATA, s, 'pelt-elk');
    expect(r.refused).toBeUndefined();
    expect(r.kind).toBe('sell');
    expect(r.qty).toBe(3);
    expect(r.bag['pelt-elk']).toBe(0);
    expect(r.stock['pelt-elk']).toBe(0);
    expect(r.money).toBe(100 + 2 * 3);
  });

  it('賣：背包沒有這個材料就拒絕', () => {
    const r = planSell(DATA, state({ bag: {}, stock: {} }), 'pelt-elk');
    expect(r.refused).toBe('materials');
  });

  it('買：錢夠就扣錢、裝備進背包、耐久格加 0', () => {
    const s = state();
    const entry = stockOf(DATA, 'village').find((e) => e.item === 'dagger');
    const r = planBuy(DATA, s, entry);
    expect(r.refused).toBeUndefined();
    expect(r.kind).toBe('buy');
    expect(r.items).toEqual(['dagger', 'dagger']);
    expect(r.itemWear).toEqual([0, 0]);
    expect(r.money).toBe(100 - entry.price);
  });

  it('買：錢不夠拒絕', () => {
    const s = state({ money: 0 });
    const entry = stockOf(DATA, 'village').find((e) => e.item === 'dagger');
    const r = planBuy(DATA, s, entry);
    expect(r.refused).toBe('money');
  });

  it('買補給品：進背包與現存', () => {
    const s = state();
    const entry = stockOf(DATA, 'village').find((e) => e.item === 'bandage');
    const r = planBuy(DATA, s, entry);
    expect(r.refused).toBeUndefined();
    expect(r.bag.bandage).toBe(1);
    expect(r.stock.bandage).toBe(1);
  });
});
