import { describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { createConsole, helpText, tokenize } from './console.js';
import { parseDuration } from './console-cmds.js';
import { TICKS_PER_DAY, TICKS_PER_HOUR } from './rules.js';

// 假的遊戲：只提供 console.js 會用到的東西（state、world、seed、log、command、sourceAt），不建世界
function fakeGame(extra = {}) {
  const records = [];
  const state = {
    time: 0,
    player: { x: 10, y: 10 },
    combat: null,
    spawned: {},
    chests: {},
    hero: { level: 1, cls: 'warrior', attrs: { str: 10 }, skills: {}, xpIn: {} },
    growth: { total: 0, spent: 0, firsts: {} },
    ...extra.state,
  };
  return {
    state,
    seed: 1,
    log: { size: records.length, all: () => records },
    world: {
      width: 100,
      height: 100,
      inside: (x, y) => x >= 0 && y >= 0 && x < 100 && y < 100,
      groundPassable: () => true,
      creatureAt: () => null,
      ...extra.world,
    },
    sourceAt: () => null,
    command(entry) {
      records.push({ id: records.length, time: state.time, ...entry });
      if (entry.verb === 'wait') state.time += entry.data.duration;
      return records[records.length - 1];
    },
  };
}

describe('拆字與說明', () => {
  test('空白分隔，引號包住的參數留空白', () => {
    expect(tokenize('adv-xp 500 測試 給的')).toEqual(['adv-xp', '500', '測試', '給的']);
    expect(tokenize('adv-xp 500 "理由 有空白"')).toEqual(['adv-xp', '500', '理由 有空白']);
    expect(tokenize('   ')).toEqual([]);
  });

  test('help 列出全部指令；help <指令> 印那一條；沒有的回 unknown', () => {
    const all = helpText();
    expect(all.ok).toBe(true);
    for (const name of ['adv-xp', 'adv-skill', 'adv-attr', 'adv-tp', 'adv-spawn', 'adv-chest', 'adv-time'])
      expect(all.text).toContain(name);
    expect(helpText('adv-tp').text).toContain('Command: "adv-tp"');
    expect(helpText('adv-tp').text).toContain('Usage');
    expect(helpText('nope')).toMatchObject({ ok: false, error: { code: 'unknown' } });
  });
});

describe('參數驗證', () => {
  test('沒有的指令、沒給參數、格式不對、超出範圍、id 不存在都回固定的錯誤碼', () => {
    const fe = createConsole({ game: fakeGame(), data: DATA }).run;
    expect(fe('')).toMatchObject({ ok: false, error: { code: 'usage' } });
    expect(fe('nope')).toMatchObject({ ok: false, error: { code: 'unknown' } });
    expect(fe('adv-xp')).toMatchObject({ ok: false, error: { code: 'usage' } });
    expect(fe('adv-xp abc')).toMatchObject({ ok: false, error: { code: 'usage' } });
    expect(fe('adv-xp 0')).toMatchObject({ ok: false, error: { code: 'range' } });
    expect(fe('adv-xp 999999999')).toMatchObject({ ok: false, error: { code: 'range' } });
    expect(fe('adv-skill navigaton 4')).toMatchObject({ ok: false, error: { code: 'unknown' } });
    expect(fe('adv-skill precision 25')).toMatchObject({ ok: false, error: { code: 'range' } });
    expect(fe('adv-attr luck 10')).toMatchObject({ ok: false, error: { code: 'unknown' } });
    expect(fe('adv-tp 999 999')).toMatchObject({ ok: false, error: { code: 'range' } });
    expect(fe('adv-spawn dragon')).toMatchObject({ ok: false, error: { code: 'unknown' } });
    expect(fe('adv-spawn wolf 99')).toMatchObject({ ok: false, error: { code: 'range' } });
    expect(fe('adv-time 30')).toMatchObject({ ok: false, error: { code: 'usage' } });
    expect(fe('adv-time +40d')).toMatchObject({ ok: false, error: { code: 'range' } });
    expect(fe('adv-time +5h')).toMatchObject({ ok: true });
    // 成功過的指令每個錯誤都附正確用法
    expect(fe('adv-xp abc').error.usage).toBe('adv-xp <數量> [理由]');
  });

  test('戰鬥中不能跳時間、不能放寶箱', () => {
    const game = fakeGame({ state: { combat: {} } });
    const fe = createConsole({ game, data: DATA }).run;
    expect(fe('adv-time +1h')).toMatchObject({ ok: false, error: { code: 'state' } });
    expect(fe('adv-chest')).toMatchObject({ ok: false, error: { code: 'state' } });
  });
});

describe('兩段式確認', () => {
  test('超過門檻第一次回 confirm，帶 --yes 才做；同一個 token 只能用一次', () => {
    let clock = 1000;
    const game = fakeGame();
    const fe = createConsole({ game, data: DATA, now: () => clock }).run;
    const first = fe('adv-time +3d');
    expect(first).toMatchObject({ ok: false, error: { code: 'confirm' } });
    const token = first.error.token;
    expect(game.state.time).toBe(0);
    expect(fe(`adv-time +3d --yes ${token}`)).toMatchObject({ ok: true });
    expect(game.state.time).toBe(3 * TICKS_PER_DAY);
    // 過期
    const second = fe('adv-time +3d');
    clock += 20000;
    expect(fe(`adv-time +3d --yes ${second.error.token}`)).toMatchObject({ ok: false, error: { code: 'confirm' } });
    // 換參數不能沿用
    const third = fe('adv-time +2d');
    expect(fe(`adv-time +3d --yes ${third.error.token}`)).toMatchObject({ ok: false, error: { code: 'confirm' } });
  });

  test('門檻以下不用確認', () => {
    const game = fakeGame();
    const fe = createConsole({ game, data: DATA }).run;
    expect(fe('adv-time +6h')).toMatchObject({ ok: true });
    expect(game.state.time).toBe(6 * TICKS_PER_HOUR);
  });
});

describe('時間格式', () => {
  test('+30m、+6h、+3d 換成刻；09:00 是今天或明天的那個時刻', () => {
    expect(parseDuration('+30m', 0)).toEqual({ n: 30 * (TICKS_PER_HOUR / 60) });
    expect(parseDuration('6h', 0)).toEqual({ n: 6 * TICKS_PER_HOUR });
    expect(parseDuration('+2d', 0)).toEqual({ n: 2 * TICKS_PER_DAY });
    // 開局（time 0）是第 1 天 08:00（rules.js 的 START_TICKS）
    expect(parseDuration('09:00', 0)).toEqual({ n: TICKS_PER_HOUR });
    expect(parseDuration('08:00', 0)).toEqual({ n: TICKS_PER_DAY }); // 已經到了，跳明天
    expect(parseDuration('25:00', 0)).toMatchObject({ error: { code: 'range' } });
  });
});
