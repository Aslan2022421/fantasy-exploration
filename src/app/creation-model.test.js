import { RNG } from 'rot-js';
import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { buildSheet } from '../world/hero.js';
import { createCreation, STEPS } from './creation-model.js';

const at = (m, key) => m.rows().findIndex((r) => r.key === key);
const pick = (m, key) => m.act(at(m, key));

test('一步一步選完：種族 → 職業 → 加點 → 背景 → 技能 → 裝備 → 總覽，得到能組成角色的選擇', () => {
  const m = createCreation(DATA, RNG.clone().setSeed(7));
  pick(m, 'dwarf');
  expect(STEPS[m.step].id).toBe('class');
  pick(m, 'warrior');
  expect(STEPS[m.step].id).toBe('points');
  m.plus(at(m, 'str'));
  m.plus(at(m, 'str'));
  m.plus(at(m, 'dex')); // 點數用完了，加不上去
  expect(m.state.bonus).toEqual({ str: 2 });
  pick(m, 'next');
  pick(m, 'hunter');
  pick(m, 'precision');
  pick(m, 'athletics');
  pick(m, 'perception'); // 矮人只能選 2 項
  expect(m.state.skills).toEqual(['precision', 'athletics']);
  pick(m, 'next');
  pick(m, 'w:battleaxe');
  pick(m, 'a:chain');
  pick(m, 'next');
  expect(STEPS[m.step].id).toBe('summary');
  pick(m, 'start');
  const sheet = buildSheet(DATA, m.done);
  expect(sheet).toMatchObject({ race: 'dwarf', cls: 'warrior', background: 'hunter' });
  expect(sheet.attrs.str).toBe(16);
  expect(sheet.gear).toMatchObject({ weapon: 'battleaxe', armor: 'chain', shield: 'shield' });
  expect(sheet.skills).toEqual({ survival: 4, tracking: 4, precision: 4, athletics: 4 }); // 建角學到的技能從 4 級開始
});

test('路徑只能點回走過的步驟；改了背景，跟它重複的技能要重選', () => {
  const m = createCreation(DATA, RNG.clone().setSeed(3));
  pick(m, 'human');
  m.goto(5);
  expect(STEPS[m.step].id).toBe('class'); // 後面還沒選，跳不過去
  pick(m, 'ranger');
  m.random();
  pick(m, 'next');
  pick(m, 'mercenary');
  m.random();
  expect(m.state.skills).toHaveLength(3); // 人類多才
  pick(m, 'next');
  m.goto(STEPS.findIndex((s) => s.id === 'background')); // 回到背景
  expect(STEPS[m.step].id).toBe('background');
  pick(m, 'hunter'); // 獵人給生存、追蹤：跟它重複的技能拿掉
  expect(m.state.background).toBe('hunter');
  expect(m.state.skills.some((s) => ['survival', 'tracking'].includes(s))).toBe(false);
});

test('預覽：選了種族就看得到屬性；選了職業就算得出攻擊與防禦', () => {
  const m = createCreation(DATA, RNG.clone().setSeed(1));
  expect(m.preview()).toBeNull();
  pick(m, 'elf');
  expect(m.preview().attrs.dex).toBe(14);
  pick(m, 'rogue');
  expect(m.preview().stats.sneak).toBe(1);
});

test('混血：多一步挑兩個種族，屬性與生命取平均；有一邊是人類也多選一項技能；沒選混血時跳過那一步', () => {
  const m = createCreation(DATA, RNG.clone().setSeed(5));
  pick(m, 'mixed');
  expect(STEPS[m.step].id).toBe('blood');
  pick(m, 'human');
  pick(m, 'orc');
  pick(m, 'elf'); // 已經選了兩個，選不了
  expect(m.state.blood).toEqual(['human', 'orc']);
  expect(m.preview().attrs.str).toBe(12); // 人類 10、獸人 15 → 12
  pick(m, 'next');
  pick(m, 'barbarian');
  expect(m.preview().stats.hpMax).toBe(11 + 26); // 生命（10＋13）÷2＝11，野蠻人 26
  m.back();
  m.back();
  expect(STEPS[m.step].id).toBe('blood');
  m.back();
  pick(m, 'dwarf'); // 改回單一種族：下一步直接是職業
  expect(STEPS[m.step].id).toBe('class');
});
