import { expect, test } from 'vitest';
import { describeRecord, logLines } from './describe.js';

const move = (id, dir, cause = null, time = id) => ({ id, time, verb: 'move', data: { dir }, cause });

test('每種紀錄都寫得出一行', () => {
  expect(describeRecord({ verb: 'start', data: {} })).toBe('來到這片土地。');
  expect(describeRecord(move(1, 'ne'))).toBe('往東北走');
  expect(describeRecord({ verb: 'examine', target: { x: 3, y: 4 }, data: { what: '空地' } })).toBe('查看 (3, 4)：空地');
  expect(describeRecord({ verb: 'plan', target: { x: 3, y: 4 }, data: { steps: 7 } })).toBe('決定走到 (3, 4)，共 7 步');
});

test('委託的紀錄寫中文，不把動詞名（questtake、questclaim）印出來', () => {
  const take = (quest) => describeRecord({ verb: 'questtake', data: { quest } });
  expect(take({ kind: 'errand', what: '一籃菜', targetName: '艾文', settleName: '野莓村' })).toBe(
    '接下了野莓村的委託：把一籃菜帶給艾文。',
  );
  expect(take({ kind: 'deliver', targetName: '麥穗村', settleName: '雙橋鎮' })).toBe(
    '接下了雙橋鎮的委託：把口信送到麥穗村。',
  );
  expect(take({ kind: 'clear', targetName: '廢棄的堡壘', settleName: '野莓村' })).toBe(
    '接下了野莓村的委託：清掉廢棄的堡壘的怪物。',
  );
  expect(describeRecord({ verb: 'questclaim', data: { reward: 6 } })).toBe('交了委託，拿到 6 枚錢。');
  expect(describeRecord({ verb: 'questfail', data: {} })).toBe('委託過了期限，作廢了。');
});

test('連續同方向、同起因的移動併成一行', () => {
  const lines = logLines([move(1, 'e', 0), move(2, 'e', 0), move(3, 'e', 0), move(4, 's', 0), move(5, 'e', 0)]);
  expect(lines.map((l) => l.text)).toEqual(['往東走 3 步', '往南走', '往東走']);
  expect(lines[0].time).toBe(1);
});

test('起因不同就不併', () => {
  const lines = logLines([move(1, 'e', null), move(2, 'e', 9)]);
  expect(lines).toHaveLength(2);
});

test('休息：滿血時寫「生命是滿的」，不是「回復 0 生命」', () => {
  const rest = { verb: 'rest', data: { heal: 0, hp: 30, day: 0, rests: 1, wild: true, duration: 14400 } };
  expect(describeRecord(rest)).toBe('在野外休息 1 小時，生命是滿的，現在 30 生命。');
  const hurt = { ...rest, data: { ...rest.data, heal: 7 } };
  expect(describeRecord(hurt)).toBe('在野外休息 1 小時，回復 7 生命，現在 30 生命。');
});
