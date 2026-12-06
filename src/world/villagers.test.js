import { describe, expect, it } from 'vitest';
import { DATA } from '../data/load.js';
import { newGame } from './game.js';
import { walkable } from './settle-layouts.js';
import { anchorOf, residentsOf, scheduleAt, villagerAt, workKindOf } from './villagers.js';

const game = newGame(20261112);
const s = game.world.startVillage;
const people = residentsOf(game.world, DATA, s);
// 第 h 點 m 分是第幾刻（開局是第 1 天 08:00，換算回去）
const at = (h, m = 0) => (h * 60 + m) * 240 - 8 * 60 * 240;
const pos = (v, t) => villagerAt(game.world.seed, s, v, t, null);
const toWorld = (c) => ({ x: s.x0 + c.i, y: s.y0 + c.j });

describe('村民的每日作息', () => {
  it('時刻表：清晨與夜裡在家、白天上工、中午與傍晚在廣場', () => {
    expect(scheduleAt(0).at).toBe('home');
    expect(scheduleAt(6 * 60 + 59).at).toBe('home');
    expect(scheduleAt(7 * 60).at).toBe('work');
    expect(scheduleAt(11 * 60 + 59).at).toBe('work');
    expect(scheduleAt(12 * 60).at).toBe('plaza');
    expect(scheduleAt(13 * 60).at).toBe('work');
    expect(scheduleAt(18 * 60).at).toBe('plaza');
    expect(scheduleAt(21 * 60).at).toBe('home');
    // 上一段：07:00 從家裡出發、12:00 從工作的地方去廣場
    expect(scheduleAt(7 * 60).prev).toBe('home');
    expect(scheduleAt(12 * 60).prev).toBe('work');
    expect(scheduleAt(8 * 60).start).toBe(7 * 60);
  });

  it('到點就走到定點：夜裡在家、白天在田裡或攤位、中午與傍晚在廣場', () => {
    expect(people.length).toBeGreaterThan(0);
    for (const v of people.slice(0, 12)) {
      expect(pos(v, at(3))).toEqual(toWorld(anchorOf(game.world.seed, s, v, 'home')));
      expect(pos(v, at(9))).toEqual(toWorld(anchorOf(game.world.seed, s, v, 'work')));
      expect(pos(v, at(12, 30))).toEqual(toWorld(anchorOf(game.world.seed, s, v, 'plaza')));
      expect(pos(v, at(19))).toEqual(toWorld(anchorOf(game.world.seed, s, v, 'plaza')));
      expect(pos(v, at(23))).toEqual(toWorld(anchorOf(game.world.seed, s, v, 'home')));
    }
  });

  it('場所都在聚落裡走得過去，村子裡有人下田', () => {
    let fields = 0;
    for (const v of people) {
      for (const kind of ['home', 'work', 'plaza']) {
        const c = anchorOf(game.world.seed, s, v, kind);
        expect(walkable(s.layout.grid[c.j][c.i])).toBe(true);
        expect(s.layout.grid[c.j][c.i]).not.toBe('outroad');
      }
      if (workKindOf(game.world.seed, s, v) === 'fields') fields++;
    }
    expect(fields).toBeGreaterThan(0);
  });

  it('走過去而不是瞬移：相鄰兩刻的位置最多差一格', () => {
    for (const t of [at(6, 58), at(11, 58), at(12, 58), at(17, 58), at(20, 58)])
      for (const v of people.slice(0, 8)) {
        const a = pos(v, t);
        const b = pos(v, t + 1);
        expect(Math.max(Math.abs(a.x - b.x), Math.abs(a.y - b.y))).toBeLessThanOrEqual(1);
      }
  });
});
