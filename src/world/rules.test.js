import { RNG } from 'rot-js';
import { describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { foeStats } from './foes.js';
import { buildSheet, equip, heroStats, presetHero, skillOptions, train, untrain } from './hero.js';
import { attrMod, clockOf, dayOf, hitChance, penetrations, resolveAttack, TICKS_PER_DAY } from './rules.js';

// 假骰子：getUniform 照順序回傳 us，getUniformInt 照順序回傳 ints
const fixed = (us, ints) => ({ getUniform: () => us.shift(), getUniformInt: () => ints.shift() });

describe('判定規則', () => {
  test('屬性修正值照規則草案的表', () => {
    const table = { 1: -5, 2: -4, 3: -4, 4: -3, 7: -2, 8: -1, 9: -1, 10: 0, 11: 0, 12: 1, 15: 2, 18: 4, 19: 4, 20: 5 };
    for (const [v, m] of Object.entries(table)) expect(attrMod(Number(v))).toBe(m);
  });

  test('命中率：命中 20 對閃避 10 約一半、命中越高越準，但不會到 100%；閃避越高越難中', () => {
    expect(hitChance(20, 10)).toBeGreaterThan(0.45);
    expect(hitChance(20, 10)).toBeLessThan(0.6);
    expect(hitChance(40, 10)).toBeGreaterThan(hitChance(20, 10));
    expect(hitChance(400, 10)).toBeLessThan(0.98); // 2.5% 必失手
    expect(hitChance(0, 40)).toBeGreaterThan(0.02); // 2.5% 必中
    expect(hitChance(20, 20)).toBeLessThan(hitChance(20, 10));
  });

  test('攻擊：擲出必失手就沒打中；命中後照穿透次數擲傷害骰，沒穿透沒有傷害；背襲多穿透', () => {
    const base = { acc: 20, ev: 10, pv: 4, av: 2, dice: [1, 8] };
    expect(resolveAttack(fixed([0.01], []), base)).toMatchObject({ hit: false, damage: 0 });
    // 必中（暴擊）：0.03；穿透骰 3 顆都是 −1（全失敗）＝0 次，暴擊 +1；傷害骰 5
    expect(resolveAttack(fixed([0.03], [-1, -1, -1, 5]), base)).toMatchObject({
      hit: true,
      crit: true,
      pens: 1,
      damage: 5,
    });
    // 一般命中：攻方擲 15、守方擲 4、6；不暴擊；穿透骰 3、−1、−1（一顆成功）＝1 次；背襲 +1；傷害 2、7
    const r = resolveAttack(fixed([0.5, 0.9], [15, 4, 6, 3, -1, -1, 2, 7]), { ...base, extra: 1 });
    expect(r).toMatchObject({ hit: true, crit: false, pens: 2, rolls: [2, 7], damage: 9 });
    // 沒穿透：命中但 3 顆都失敗
    expect(resolveAttack(fixed([0.5, 0.9], [15, 4, 6, -1, -1, -1]), base)).toMatchObject({
      hit: true,
      pens: 0,
      damage: 0,
    });
  });

  test('穿透：3 顆全成功再來一輪、破甲少 2；破甲高很多時穿透比較多次', () => {
    expect(penetrations(fixed([], [8, 0, 8, 0, 8, 0, -1, -1, -1]), 0, 0)).toBe(1); // 3 顆爆骰 8＋0 全成功，第二輪全失敗
    const rng = RNG.clone().setSeed(7);
    const avg = (pv, av) => {
      let n = 0;
      for (let i = 0; i < 2000; i++) n += penetrations(rng, pv, av);
      return n / 2000;
    };
    expect(avg(10, 2)).toBeGreaterThan(avg(4, 2));
    expect(avg(4, 8)).toBeLessThan(avg(4, 2));
  });

  test('時鐘：開局是第 1 天早上 8 點，16 小時後換天', () => {
    expect(clockOf(0)).toBe('08:00:00');
    expect(clockOf(24)).toBe('08:00:06');
    expect(dayOf(0)).toBe(0);
    expect(dayOf((TICKS_PER_DAY / 3) * 2)).toBe(1);
  });
});

describe('冒險者與生物的數字', () => {
  // 矮人戰士：力量 14＋2＝16（+3）、敏捷 6（−2）；傭兵背景給精準、運動；長劍、鱗甲、盾牌
  const dwarfWarrior = {
    race: 'dwarf',
    cls: 'warrior',
    bonus: { str: 2 },
    background: 'mercenary',
    skills: ['perception', 'influence'],
    weapon: 'longsword',
    armor: 'scale',
    shield: true,
  };

  test('建角：屬性看種族、職業的 2 點加在主要屬性；背景與職業的技能；生命與速度照種族加職業', () => {
    const sheet = buildSheet(DATA, dwarfWarrior);
    expect(sheet.attrs).toEqual({ str: 16, dex: 6, int: 10, per: 8, wil: 13, cha: 9 });
    expect(sheet.skills).toEqual({ precision: 4, athletics: 4, perception: 4, influence: 4 }); // 學到的技能從 4 級開始
    expect(sheet).toMatchObject({ background: 'mercenary', items: [] });
    const h = heroStats(DATA, sheet);
    // 命中＝20＋力量 +3×3＋精準 4×1＋武器訓練 3＝36；閃避＝10＋敏捷 −2×2＋運動 4×0.5＋鱗甲 −2＋盾 3＝9；
    // 護甲＝鱗甲 4＋盾 1；破甲＝4＋力量 3；生命＝矮人 13＋戰士 20；速度 95、移動 90
    expect(h).toMatchObject({ acc: 36, ev: 9, av: 5, pv: 7, dice: [1, 8], hpMax: 33, qn: 95, ms: 90 });
    expect(h.ticks).toBeCloseTo(900 / 95); // 一個動作
    expect(h.moveTicks).toBeCloseTo((900 / 95) * (100 / 90)); // 走一格
  });

  test('人類多才多選一項技能；背景給過的技能不能再選', () => {
    const { need, options } = skillOptions(DATA, 'warrior', 'mercenary', 'human');
    expect(need).toBe(3);
    expect(options).not.toContain('precision');
    expect(options).not.toContain('athletics');
    expect(skillOptions(DATA, 'warrior', 'mercenary', 'dwarf').need).toBe(2);
  });

  test('遊俠長弓與短劍都給：長弓拿在手上、短劍在背包；換上短劍花一個動作、長弓回背包', () => {
    const sheet = presetHero(DATA, { cls: 'ranger' }, RNG.clone().setSeed(1));
    expect(sheet.gear.weapon).toBe('longbow');
    expect(sheet.items).toEqual(['shortsword']);
    expect(heroStats(DATA, sheet)).toMatchObject({ ranged: true, range: 20 });
    const swapped = equip(DATA, sheet, 'shortsword');
    expect(swapped.gear.weapon).toBe('shortsword');
    expect(swapped.items).toEqual(['longbow']);
  });

  test('雙手武器佔兩手：換上時盾牌收進背包；拿著雙手武器不能換上盾牌', () => {
    const sheet = { ...buildSheet(DATA, dwarfWarrior), items: ['longbow'] };
    const bow = equip(DATA, sheet, 'longbow');
    expect(bow.gear).toMatchObject({ weapon: 'longbow', shield: null });
    expect(bow.items).toEqual(['longsword', 'shield']);
    expect(equip(DATA, bow, 'shield')).toEqual({ refused: 'twohand' });
  });

  test('投入經驗：屬性與技能同一個價格，k 升到 k+1 要 40×(k+1)²；可以只投一部分，滿了升級；到 20 不能再升', () => {
    const sheet = buildSheet(DATA, dwarfWarrior);
    const plenty = 10 ** 6;
    expect(train(sheet, 'attr', 'dex', plenty)).toMatchObject({
      sheet: { attrs: { dex: 7 } },
      cost: 40 * 7 ** 2,
      leveled: true,
    });
    expect(train(sheet, 'skill', 'lore', plenty)).toMatchObject({
      sheet: { skills: { lore: 1 } },
      cost: 40,
      leveled: true,
    });
    // 精準 4 → 5 要 1000：先投 40（沒滿，等級不變），再投 1000 只用掉剩下的 960、升到 5 級、投入歸零
    const part = train(sheet, 'skill', 'precision', 40);
    expect(part).toMatchObject({
      cost: 40,
      leveled: false,
      sheet: { skills: { precision: 4 }, xpIn: { 'skill:precision': 40 } },
    });
    const full = train(part.sheet, 'skill', 'precision', 1000);
    expect(full).toMatchObject({
      cost: 960,
      leveled: true,
      sheet: { skills: { precision: 5 }, xpIn: { 'skill:precision': 0 } },
    });
    // －：拿回這一級投的 40，等級不變；沒投過不能拿
    expect(untrain(part.sheet, 'skill', 'precision')).toMatchObject({
      refund: 40,
      sheet: { skills: { precision: 4 }, xpIn: { 'skill:precision': 0 } },
    });
    expect(untrain(sheet, 'skill', 'precision')).toEqual({ refused: 'none' });
    expect(train(sheet, 'skill', 'precision', 0)).toEqual({ refused: 'xp' });
    expect(train({ ...sheet, attrs: { ...sheet.attrs, str: 20 } }, 'attr', 'str', plenty)).toEqual({ refused: 'max' });
  });

  test('盜賊用靈巧武器取敏捷，有背襲', () => {
    const rogue = heroStats(DATA, presetHero(DATA, { cls: 'rogue', race: 'elf' }, RNG.clone().setSeed(1)));
    // 精靈敏捷 14＋1＝15（+2）；短劍 1d6、破甲 +1：破甲＝4＋2＋1；背襲多 1 次穿透
    expect(rogue).toMatchObject({ pv: 7, dice: [1, 6], sneak: 1, ranged: false });
  });

  test('狼：生命＝數值塊 6×3、命中看傷害骰 d8、閃避看體型、護甲＝1×2、破甲 4；撲擊型掠食者速度 120、移動 150', () => {
    const wolf = DATA.species[DATA.speciesIndex.get('wolf')];
    expect(foeStats(wolf)).toMatchObject({
      hp: 18,
      acc: 20,
      ev: 10,
      av: 2,
      pv: 4,
      dice: [1, 8],
      bonus: 0,
      qn: 120,
      ms: 150,
    });
    expect(foeStats(wolf).attackTicks).toBeCloseTo(7.5); // 900÷120
    expect(foeStats(wolf).moveTicks).toBeCloseTo(5); // 7.5×100÷150
    // 大象：巨大的草食，速度 85、移動 100（原本走一格 9 刻）
    const elephant = DATA.species[DATA.speciesIndex.get('elephant')];
    expect(foeStats(elephant)).toMatchObject({ ev: 5, qn: 85, ms: 100 });
  });
});
