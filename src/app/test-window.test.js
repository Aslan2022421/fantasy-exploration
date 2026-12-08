import { describe, expect, it } from 'vitest';
import { runTestLines, TEST_ROWS } from './test-window.js';

// 假的控制台：要確認的指令第一次回 confirm，帶 --yes 才過
const fakeConsole = () => {
  const ran = [];
  return {
    ran,
    run(line) {
      ran.push(line);
      if (line.startsWith('adv-xp 10000') && !line.includes('--yes'))
        return { ok: false, error: { code: 'confirm', token: 't1', message: '確定嗎？' } };
      if (line.startsWith('bad')) return { ok: false, error: { code: 'usage', message: '不對' } };
      return { ok: true, text: `做了 ${line}` };
    },
  };
};

describe('測試視窗', () => {
  it('要確認的指令自動帶 --yes 再下一次', () => {
    const con = fakeConsole();
    const r = runTestLines(con, ['adv-xp 10000']);
    expect(r.ok).toBe(true);
    expect(con.ran).toEqual(['adv-xp 10000', 'adv-xp 10000 --yes t1']);
  });

  it('一串指令中途失敗就停下並回錯誤', () => {
    const con = fakeConsole();
    const r = runTestLines(con, ['adv-xp 1', 'bad', 'adv-xp 2']);
    expect(r).toEqual({ ok: false, text: '不對' });
    expect(con.ran).toEqual(['adv-xp 1', 'bad']);
  });

  it('技能按鈕照資料裡的每一項技能各下一條', () => {
    const data = { skills: [{ id: 'athletics' }, { id: 'stealth' }] };
    const row = TEST_ROWS.find((r) => r.title === '技能');
    expect(row.buttons[2].lines(data)).toEqual(['adv-skill athletics 20', 'adv-skill stealth 20']);
  });
});
