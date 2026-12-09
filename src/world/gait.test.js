import { expect, test } from 'vitest';
import { freshRun, nextGait, STAMINA, speedOf, stepWith } from './gait.js';

test('走路一律一個動作一格；跑從慢跑的速度起步，連跑 5 格到全速', () => {
  expect(speedOf(6, 'walk', 0)).toBe(1);
  expect(speedOf(12, 'walk', 0)).toBe(1);
  expect(speedOf(9, 'run', 0)).toBeCloseTo(1.33);
  expect(speedOf(9, 'run', 5)).toBe(2);
  expect(speedOf(9, 'run', 99)).toBe(2);
  expect(speedOf(6, 'run', 5)).toBeGreaterThan(speedOf(9, 'run', 5)); // 快的動物跑得比人快
});

test('跑會累：體力用完只能走，回到一半才能再跑；走路回體力', () => {
  let run = freshRun();
  let n = 0;
  while (!run.tired && n < 1000) {
    run = stepWith(run, 'sprint', 9).run;
    n++;
  }
  expect(n).toBe(STAMINA.max / 50); // 衝刺一格 50
  const tired = stepWith(run, 'run', 9);
  expect(tired.gait).toBe('walk');
  expect(tired.run.stamina).toBe(STAMINA.recover);
  let r = tired.run;
  while (r.tired) r = stepWith(r, 'run', 9).run;
  expect(r.stamina).toBeGreaterThanOrEqual(STAMINA.rested);
});

test('換步態加速重來；G 鍵依序換', () => {
  const a = stepWith(stepWith(freshRun(), 'run', 9).run, 'run', 9).run;
  expect(a.stride).toBe(2);
  expect(stepWith(a, 'jog', 9).run.stride).toBe(1);
  expect(['walk', 'jog', 'run', 'sprint'].map(nextGait)).toEqual(['jog', 'run', 'sprint', 'walk']);
});
