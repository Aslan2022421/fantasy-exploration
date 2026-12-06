// 防竊的門鎖與陷阱（doors.js）：撬開墓室石門、撬不開觸發機關、開過的門不再擋路
import { RNG } from 'rot-js';
import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { doorKey, planUnlock } from './doors.js';
import { apply } from './game-state.js';
import { presetHero } from './hero.js';
import { withNests } from './nest-overlay.js';

const hero = presetHero(DATA, { race: 'human', cls: 'rogue' }, RNG.clone().setSeed(1));
const STONE = DATA.objectIndex.get('stone-door');
const world = {
  nestAt: (x, y) => (x === 5 && y === 0 ? { inside: true, nest: { id: 'grave' } } : null),
  objectAt: (x, y) => (x === 5 && y === 0 ? STONE : -1),
};
const base = (patch = {}) => ({
  player: { x: 5, y: 1 },
  hp: 30,
  combat: null,
  time: 0,
  doors: {},
  hero: { ...hero, skills: { ...hero.skills, thievery: 4 } },
  bag: {},
  stock: {},
  ...patch,
});
const rng = (seed) => RNG.clone().setSeed(Math.imul(seed + 3, 2654435761) >>> 0);
const plan = (state, seed) => planUnlock(world, DATA, state, 5, 0, rng(seed));
let id = 0;
const run = (state, data) =>
  apply(state, {
    id: id++,
    time: state.time,
    actor: 'player',
    verb: 'unlock',
    target: { x: 5, y: 0 },
    data,
    cause: null,
  });

test('撬開石門：記下開過的門、花一分鐘；已經開了就不用再撬', () => {
  const ok = Array.from({ length: 80 }, (_, i) => plan(base(), i)).find((p) => p.ok);
  expect(ok.chance).toBe(42); // 50 + 3×盜竊 4 − 5×(16−12)
  expect(ok.doors[doorKey(5, 0)]).toEqual({ open: true, sprung: false });
  const after = run(base(), ok);
  expect(after.doors[doorKey(5, 0)].open).toBe(true);
  expect(after.time).toBe(ok.duration);
  expect(plan(after, 1).refused).toBe('open');
});

test('撬不開：門上的機關射一次，扣生命、門還是鎖著；第二次不再射', () => {
  const bad = Array.from({ length: 80 }, (_, i) => plan(base(), i)).find((p) => !p.ok);
  expect(bad.trap).toBeGreaterThan(0);
  expect(bad.doors[doorKey(5, 0)]).toEqual({ open: false, sprung: true });
  const after = run(base(), bad);
  expect(after.hp).toBe(30 - bad.trap);
  expect(after.doors[doorKey(5, 0)].open).toBe(false);
  const again = plan(after, 1);
  expect(again.ok || again.trap).toBeFalsy();
  expect(again.hp).toBe(after.hp);
});

test('據點的石門上鎖就擋路，開了就走得過去；聚落的石門不鎖', () => {
  const nest = { id: '0,0', kind: 'graveyard', x0: 0, y0: 0, w: 10, h: 10, chest: { x: 5, y: 2 }, pop0: 6 };
  const base = {
    seed: 1,
    zoneSize: 96,
    inside: () => true,
    nestOf: (zx, zy) => (zx === 0 && zy === 0 ? nest : null),
    nestById: () => nest,
    objectAt: (x, y) => (x === 5 && y === 1 ? STONE : -1),
    surfaceAt: () => 0,
    waterAt: () => -1,
    changeAt: () => null,
    groundPassable: () => true,
  };
  const closed = withNests(
    base,
    DATA,
    () => ({}),
    () => ({}),
  );
  expect(closed.doorAt(5, 1)).toMatchObject({ open: false });
  expect(closed.groundPassable(5, 1)).toBe(false);
  const opened = withNests(
    base,
    DATA,
    () => ({}),
    () => ({ [doorKey(5, 1)]: { open: true } }),
  );
  expect(opened.groundPassable(5, 1)).toBe(true);
});

test('要貼著、戰鬥中不行、不是石門不行', () => {
  expect(plan(base({ player: { x: 9, y: 9 } }), 1).refused).toBe('range');
  expect(plan(base({ combat: {} }), 1).refused).toBe('busy');
  const noDoor = planUnlock(
    { nestAt: () => ({ inside: true, nest: { id: 'x' } }), objectAt: () => -1 },
    DATA,
    base(),
    5,
    0,
    rng(1),
  );
  expect(noDoor.refused).toBe('nodoor');
});
