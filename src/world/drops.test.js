import { describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { createConsole } from './console.js';
import { planCraft } from './craft.js';
import { applyLoot, dropChances, planDrops } from './drops.js';
import { newGame } from './game.js';
import { apply } from './game-state.js';
import { presetHero } from './hero.js';

const hero = presetHero(DATA, { race: 'human', cls: 'warrior' });
const at = (skills = {}, per = 9) => ({
  bag: {},
  stock: {},
  time: 0,
  hero: { ...hero, skills, attrs: { ...hero.attrs, per } },
});
const uniform = (v) => ({ getUniform: () => v });

describe('掉肉與皮的機率', () => {
  test('沒練追蹤：肉 50、皮 25，再照感知修正加減', () => {
    // 人類感知 9 → 修正 −1：肉 50 − 2、皮 25 − 1
    expect(dropChances(at().hero)).toEqual({ meat: 48, pelt: 24 });
    expect(dropChances(at({}, 16).hero)).toEqual({ meat: 56, pelt: 28 });
  });

  test('追蹤每級加：肉 3%、皮 2.5%，到上限為止', () => {
    const c = dropChances(at({ tracking: 10 }, 10).hero);
    expect(c.meat).toBe(80);
    expect(c.pelt).toBe(50);
    // 20 級、感知 20（+5）：肉封頂 100、皮 25＋50＋5＝80
    expect(dropChances(at({ tracking: 20 }, 20).hero)).toEqual({ meat: 100, pelt: 80 });
  });

  test('擲出的數字比機率小就掉；每一次都寫進紀錄的 got', () => {
    const s = at({ tracking: 0 }, 10);
    const both = planDrops(DATA, s, 'deer', uniform(0.1));
    expect(both.got).toEqual({ 'meat-deer': 1, 'pelt-deer': 1 });
    expect(both.meat).toEqual({ chance: 50, roll: 10 });
    expect(planDrops(DATA, s, 'deer', uniform(0.99)).got).toEqual({});
    // 只掉肉不掉皮（皮 25%）
    const meatOnly = planDrops(DATA, s, 'deer', uniform(0.3));
    expect(meatOnly.got).toEqual({ 'meat-deer': 1 });
  });

  test('怪物沒有肉皮，不掉任何東西', () => {
    expect(planDrops(DATA, at(), 'goblin', uniform(0))).toBeNull();
    expect(DATA.materialIndex.has('meat-goblin')).toBe(false);
  });
});

describe('掉下來的東西進背包', () => {
  test('loot 紀錄加上背包與現存數量；不是 loot 的動詞不管', () => {
    const s = at();
    const rec = { id: 1, time: 0, actor: 'player', verb: 'loot', data: { got: { 'pelt-wolf': 2 } } };
    const next = applyLoot(s, rec);
    expect(next.bag).toEqual({ 'pelt-wolf': 2 });
    expect(next.stock).toEqual({ 'pelt-wolf': 2 });
    expect(applyLoot(s, { ...rec, verb: 'craft' })).toBeNull();
    // 從紀錄套（重放走同一條路）
    expect(apply(s, rec).bag).toEqual({ 'pelt-wolf': 2 });
  });

  test('打倒真的生物會寫一筆 loot（走 game.js 的流程）', () => {
    const game = newGame(20261205, { race: 'human', cls: 'warrior' });
    createConsole({ game, data: DATA }).run('adv-spawn deer 1 1');
    const id = Object.keys(game.state.spawned)[0];
    for (let i = 0; i < 60 && game.world.creatureById(id); i++) game.attack(id);
    const loot = game.log.all().find((r) => r.verb === 'loot');
    expect(loot).toBeTruthy();
    expect(loot.data.species).toBe('deer');
    expect(loot.data.meat.chance).toBe(48); // 人類感知 9、沒練追蹤
    for (const m of Object.keys(loot.data.got)) expect(DATA.materialIndex.has(m)).toBe(true);
  }, 60000);

  test('每一種動物的肉與皮都在資料裡（打得到的 27 種）', () => {
    for (const id of ['deer', 'mammoth', 'wolf', 'saber-toothed-tiger', 'giant-spider']) {
      expect(DATA.materialIndex.has(`meat-${id}`)).toBe(true);
      expect(DATA.materialIndex.has(`pelt-${id}`)).toBe(true);
    }
    const pelts = DATA.materials.filter((m) => m.category === 'pelt');
    expect(pelts).toHaveLength(27);
    expect(DATA.materials.filter((m) => m.category === 'meat')).toHaveLength(27);
  });

  test('皮甲做得出來：皮先鞣成皮革，3 張皮革做一件；任何動物的皮都能混著鞣', () => {
    const cure = DATA.recipes[DATA.recipeIndex.get('cure-leather')];
    expect(cure.makes.material).toBe('cured-leather');
    const armor = DATA.recipes[DATA.recipeIndex.get('leather-armor')];
    expect(armor.makes.item).toBe('leather');
    expect(armor.needs[0].material).toBe('cured-leather');
    const s = { ...at(), bag: { 'pelt-deer': 2, 'pelt-wolf': 1 }, stock: {} };
    const tan = planCraft(DATA, s, 'cure-leather', false, uniform(0.1));
    expect(tan.ok).toBe(true);
    expect(tan.spent).toEqual({ 'pelt-deer': 2, 'pelt-wolf': 1 });
    const tanned = apply(s, { id: 1, time: 0, actor: 'player', verb: 'craft', target: null, data: tan });
    expect(tanned.bag['cured-leather']).toBe(3);
    const plan = planCraft(DATA, tanned, 'leather-armor', false, uniform(0.1));
    expect(plan.ok).toBe(true);
    expect(plan.spent).toEqual({ 'cured-leather': 3 });
    const made = apply(tanned, { id: 2, time: 0, actor: 'player', verb: 'craft', target: null, data: plan });
    expect(made.hero.items).toContain('leather');
  });
});
