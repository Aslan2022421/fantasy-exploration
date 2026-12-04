import { expect, test } from 'vitest';
import { loadGame, newGame } from './game.js';
import { levelNeed, levelOf, rankName, trainCost } from './growth.js';

test('等級門檻照縮放的三次方曲線：2 級 83、5 級 1,473、10 級 11,865、20 級 95,000', () => {
  expect([2, 5, 10, 20].map(levelNeed)).toEqual([83, 1473, 11865, 95000]);
  expect(levelOf(0)).toBe(1);
  expect(levelOf(82)).toBe(1);
  expect(levelOf(83)).toBe(2);
  expect(levelOf(10 ** 9)).toBe(20);
});

test('技能與屬性的價格 40×(k+1)²；階段名稱', () => {
  expect([0, 4, 10, 19].map(trainCost)).toEqual([40, 1000, 4840, 16000]);
  expect([0, 4, 8, 14, 20].map(rankName)).toEqual(['無訓練', '初學', '專家', '大師', '大師']);
});

test('走進沒去過的區給經驗、同一區不再給；經驗記成紀錄，讀檔重放一樣', () => {
  const g = newGame(20261112);
  for (let i = 0; i < 160; i++) g.move('e') ?? g.move('n') ?? g.move('s');
  const xp = g.log.all().filter((r) => r.verb === 'xp');
  expect(xp.length).toBeGreaterThan(0);
  const zones = xp.flatMap((r) => r.data.gains).filter((x) => x.key?.startsWith('zone:'));
  expect(new Set(zones.map((x) => x.key)).size).toBe(zones.length); // 同一區只給一次
  expect(g.state.growth.total).toBe(xp.reduce((s, r) => s + r.data.gains.reduce((a, x) => a + x.amount, 0), 0));
  const again = loadGame(g.serialize(), { fromCheckpoint: false });
  expect(again.state.growth).toEqual(g.state.growth);
  expect(again.state.hero.level).toBe(g.state.hero.level);
}, 60000);

test('花經驗升技能：經驗不夠拒絕；夠了扣掉、等級不變', () => {
  const g = newGame(20261112);
  expect(g.train('skill', 'precision')).toEqual({ refused: 'xp' });
  for (let i = 0; i < 160; i++) g.move('e') ?? g.move('n') ?? g.move('s');
  const level = g.state.hero.level;
  const free = g.state.growth.total - g.state.growth.spent;
  if (free >= 40) {
    const before = g.state.hero.skills.lore ?? 0;
    g.train('skill', 'lore'); // 0 → 1 要 40
    expect(g.state.hero.skills.lore).toBe(before + 1);
    expect(g.state.growth.spent).toBe(40);
    expect(g.state.hero.level).toBe(level);
    // 投一部分再拿回來：可用經驗回到原本
    const free2 = g.state.growth.total - g.state.growth.spent;
    if (free2 > 0 && free2 < 100) {
      g.train('skill', 'precision');
      expect(g.state.hero.xpIn['skill:precision']).toBe(free2);
      g.untrain('skill', 'precision');
      expect(g.state.growth.total - g.state.growth.spent).toBe(free2);
      expect(loadGame(g.serialize(), { fromCheckpoint: false }).state.growth).toEqual(g.state.growth);
    }
  }
}, 60000);
