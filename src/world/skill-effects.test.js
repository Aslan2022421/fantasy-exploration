// 察覺、機動、靈巧、潛行、生存、學識接到現有行為（design/FREEBUFF.md 定稿第 3、4、5、6、7、10 題）
import { RNG } from 'rot-js';
import { describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { planCraft, planUse } from './craft.js';
import { loadGame, newGame } from './game.js';
import { bonusRoll } from './gather.js';
import { emptyGrowth, xpFrom } from './growth.js';
import { heroStats, presetHero } from './hero.js';
import { stepCost } from './move.js';
import { planRest } from './rest.js';
import {
  ambushAv,
  deftnessFactor,
  gatherBonus,
  handTicks,
  loreChance,
  loreFactor,
  medicineRest,
  mobilityEscape,
  mobilityMs,
  noticeRange,
  prayShare,
  restShare,
  restsPerDay,
  sightRange,
  tameRange,
  travelTicks,
} from './skill-effects.js';

const SEED = 20261112;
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

  test('脫離戰鬥的距離每 2 級少 1 格，最多到一半', () => {
    expect(mobilityEscape(0)).toBe(20);
    expect(mobilityEscape(5)).toBe(18);
    expect(mobilityEscape(20)).toBe(10);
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

describe('潛行：生物發現你的距離、伏擊減防', () => {
  test('發現距離每級少 4%，最低 50%', () => {
    expect(noticeRange(10, 0)).toBe(10);
    expect(noticeRange(10, 5)).toBe(8);
    expect(noticeRange(10, 20)).toBe(5);
    expect(noticeRange(10, 30)).toBe(5); // 最低 50%
  });

  test('伏擊減防 2 起、每 5 級 +1，最多 6', () => {
    expect(ambushAv(0)).toBe(2);
    expect(ambushAv(4)).toBe(2);
    expect(ambushAv(5)).toBe(3);
    expect(ambushAv(20)).toBe(6);
    expect(ambushAv(30)).toBe(6);
  });

  test('偷襲還沒察覺的那一隻：這一擊的紀錄寫出伏擊減了多少防護', () => {
    const g = newGame(SEED);
    const skills = { ...g.state.hero.skills, stealth: 20 };
    g.command({ verb: 'setstat', data: { kind: 'skill', id: 'stealth', skills } });
    const p = g.state.player;
    const cr = g.world.herdsNear(p.x, p.y, 200).sort((a, b) => a.near.d - b.near.d)[0];
    const first = g.world.creatureById(`${cr.herd.id}#0`);
    const at = first.cells[0];
    const spot = [
      { x: at.x + 1, y: at.y },
      { x: at.x - 1, y: at.y },
      { x: at.x, y: at.y + 1 },
      { x: at.x, y: at.y - 1 },
    ].find((c) => g.world.isPassable(c.x, c.y) && !g.world.creatureAt(c.x, c.y));
    g.command({ verb: 'teleport', data: { to: spot } });
    const rec = g.attack(first.id);
    expect(rec.data.ambush).toBe(6);
  }, 60000);
});

describe('運動：地形多花的時間', () => {
  test('涉水 5 成、高草 2 成半、上坡 2 成半；每級少 3%、最低一半', () => {
    expect(travelTicks(10, 0, {})).toBe(10);
    expect(travelTicks(10, 0, { water: true })).toBe(15);
    expect(travelTicks(10, 0, { cover: true, uphill: true })).toBe(15);
    expect(travelTicks(10, 10, { water: true })).toBeCloseTo(10 * (1 + 0.5 * 0.7));
    expect(travelTicks(10, 20, { water: true })).toBe(12.5);
  });

  test('走一步照那格的地形算：淺水、蘆葦、上坡', () => {
    const world = {
      cell: (x, y) => (x === 1 ? { water: { passable: true } } : y === 1 ? { cover: { id: 'reeds' } } : {}),
      tierAt: (x) => (x === 3 ? 2 : 1),
    };
    const from = { x: 0, y: 0 };
    expect(stepCost(world, from, { x: 1, y: 0 }, 10, 0)).toBe(15);
    expect(stepCost(world, from, { x: 0, y: 1 }, 10, 0)).toBe(12.5);
    expect(stepCost(world, from, { x: 3, y: 0 }, 10, 0)).toBe(12.5);
    expect(stepCost(world, from, { x: 1, y: 0 }, 10, 20)).toBe(12.5);
  });
});

describe('生存：野外休息與次數', () => {
  const wild = { inSettleArea: () => false, inNestArea: () => false };
  const town = { inSettleArea: () => true, inNestArea: () => false };
  const st = (over = {}) => ({
    combat: null,
    time: 0,
    hp: 5,
    player: { x: 0, y: 0 },
    restDay: -1,
    rests: 0,
    hero: { skills: { survival: 0 } },
    ...over,
  });
  const at = (level) => st({ hero: { skills: { survival: level } } });

  test('醫療每級再多 1% 休息回血', () => {
    expect(medicineRest(0)).toBe(0);
    expect(medicineRest(10)).toBeCloseTo(0.1);
    expect(planRest(wild, st({ hero: { skills: { survival: 8, medicine: 10 } } }), 40).data.heal).toBe(18);
  });

  test('野外回 25% + 1%×等級，聚落裡照原本的 25%', () => {
    expect(restShare(0)).toBe(0.25);
    expect(restShare(8)).toBeCloseTo(0.33);
    expect(restShare(20, false)).toBe(0.25);
    expect(planRest(wild, at(8), 40).data).toMatchObject({ heal: 14, wild: true }); // ceil(40 × 0.33)
    expect(planRest(town, at(8), 40).data).toMatchObject({ heal: 10, wild: false });
    expect(planRest(wild, st({ hp: 35 }), 40).data.heal).toBe(5); // 回到滿就不再多
  });

  test('8 級每天兩次、16 級三次', () => {
    expect(restsPerDay(0)).toBe(1);
    expect(restsPerDay(8)).toBe(2);
    expect(restsPerDay(16)).toBe(3);
    expect(planRest(wild, at(8), 40).data.rests).toBe(1);
    expect(planRest(wild, { ...at(8), restDay: 0, rests: 2 }, 40)).toEqual({ refused: 'today' });
    expect(planRest(wild, { ...at(16), restDay: 0, rests: 2 }, 40).data.rests).toBe(3);
    expect(planRest(wild, { ...at(20), combat: {} }, 40)).toEqual({ refused: 'combat' });
  });

  test('採集同一處多 1 份的機率 2%×等級；0 級不擲', () => {
    expect(gatherBonus(0)).toBe(0);
    expect(gatherBonus(10)).toBeCloseTo(0.2);
    expect(bonusRoll({ getUniform: () => 0.1 }, gatherBonus(20))).toBe(true);
    expect(bonusRoll({ getUniform: () => 0.5 }, gatherBonus(20))).toBe(false);
    expect(bonusRoll({ getUniform: () => 0 }, 0)).toBe(false);
  });
});

describe('學識：探索經驗加成', () => {
  const state = (lore) => ({ growth: emptyGrowth(), hero: { skills: { lore } } });
  const world = { zoneSize: 96, settlesNear: () => [], nestsNear: () => [] };
  const spot = { verb: 'spot', data: { species: 'wolf' } };
  const move = { verb: 'move', data: { to: { x: 100, y: 100 } } };

  test('每級 +3%，只加探索（看到生物、走進新的一區），不加擊殺', () => {
    expect(loreFactor(0)).toBe(1);
    expect(loreFactor(20)).toBeCloseTo(1.6);
    expect(xpFrom(spot, state(0), world, DATA)[0].amount).toBe(25);
    expect(xpFrom(spot, state(10), world, DATA)[0].amount).toBe(32.5);
    expect(xpFrom(spot, state(20), world, DATA)[0].amount).toBe(40);
    expect(xpFrom(move, state(10), world, DATA)[0].amount).toBe(13); // 10 × 1.3
  });
});

describe('查看、威嚇、祈禱、馴養', () => {
  test('學識看得懂數字的機率、馴養的距離、祈禱的回血量', () => {
    expect(loreChance(0)).toBeCloseTo(0.2);
    expect(loreChance(10)).toBeCloseTo(0.6);
    expect(loreChance(20)).toBe(1);
    expect(tameRange(0)).toBe(0);
    expect(tameRange(9)).toBe(1);
    expect(tameRange(20)).toBe(4);
    expect(prayShare(0)).toBeCloseTo(0.1);
    expect(prayShare(10)).toBeCloseTo(0.2);
    expect(prayShare(20, true)).toBeCloseTo(0.35);
  });

  test('查看生物花一個動作，看懂了記進狀態；存讀檔結果一樣', () => {
    const g = newGame(SEED);
    const p = g.state.player;
    const cr = g.world.herdsNear(p.x, p.y, 200).sort((a, b) => a.near.d - b.near.d)[0];
    const id = `${cr.herd.id}#0`;
    const t0 = g.state.time;
    const rec = g.observe(id);
    expect(rec.verb).toBe('observe');
    expect(g.state.time).toBeGreaterThan(t0);
    const species = DATA.species[cr.herd.species].id;
    expect(g.state.know[species]).toBeTruthy();
    expect(loadGame(g.serialize())?.state.know).toEqual(g.state.know);
    // 看透了就說 already known，沒看懂還能再看一次
    const again = g.observe(id);
    if (g.state.know[species].lore) expect(again).toEqual({ refused: 'known' });
    else expect(again.verb).toBe('observe');
  }, 60000);

  test('祈禱每天一次、戰鬥中不行；不在戰鬥中不能威嚇', () => {
    const g = newGame(SEED);
    const rec = g.pray();
    expect(rec.verb).toBe('pray');
    expect(rec.data.duration).toBeGreaterThan(0);
    expect(g.pray()).toEqual({ refused: 'today' });
    expect(g.intimidate()).toEqual({ refused: 'combat' });
  }, 60000);
});
