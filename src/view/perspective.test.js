import { expect, test } from 'vitest';
import { approach, LERP, mountainRingFactor } from './perspective.js';

test('相機平滑緩衝：往目標靠近但不一步到位；夠近或太遠直接到位', () => {
  const next = approach(0, 1, LERP.tau);
  expect(next).toBeGreaterThan(0.5);
  expect(next).toBeLessThan(1);
  expect(approach(0.995, 1, 16)).toBe(1);
  expect(approach(0, 100, 16)).toBe(100);
});

test('山地字色往上一圈比一圈亮', () => {
  const at = (h) => Math.round((h + 1) * 127.5);
  expect(mountainRingFactor(at(0.43))).toBeCloseTo(0.75);
  expect(mountainRingFactor(at(0.63))).toBeGreaterThan(mountainRingFactor(at(0.5)));
  expect(mountainRingFactor(255)).toBe(1);
});
