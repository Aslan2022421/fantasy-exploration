import { beforeAll, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { createConsole } from './console.js';
import { newGame } from './game.js';
import { DIRS } from './move.js';

let game;
let fe;

beforeAll(() => {
  game = newGame(20261209, { race: 'human', cls: 'warrior' });
  fe = createConsole({ game, data: DATA }).run;
}, 60000);

// 走得動的第一個方向走一步
function stepAny() {
  for (const d of Object.keys(DIRS)) {
    const rec = game.move(d);
    if (rec) return rec;
  }
  return null;
}

// 一動對一動：狼走得比人快，但戰鬥中冒險者每走一步，牠也只做一個動作
// 離聚落夠遠、四周都走得動的野外空地（聚落是安全區，生物追不進去）
function wildSpot() {
  const p = game.state.player;
  const w = game.world;
  const open = (x, y) => w.inside(x, y) && w.groundPassable(x, y) && !w.inSettleArea?.(x, y) && !w.creatureAt(x, y);
  for (let r = 30; r <= 300; r += 10)
    for (let k = 0; k < 16; k++) {
      const x = Math.round(p.x + Math.cos((k / 16) * Math.PI * 2) * r);
      const y = Math.round(p.y + Math.sin((k / 16) * Math.PI * 2) * r);
      let ok = true;
      for (let dy = -4; dy <= 4 && ok; dy++) for (let dx = -4; dx <= 4 && ok; dx++) ok = open(x + dx, y + dy);
      if (ok) return { x, y };
    }
  return null;
}

test('戰鬥中冒險者走一步，每隻生物只動一次（狼也一樣）', () => {
  const at = wildSpot();
  expect(at).toBeTruthy();
  expect(fe(`adv-tp ${at.x} ${at.y}`)).toMatchObject({ ok: true });
  let wolf = null;
  for (let i = 0; i < 6 && !wolf; i++) {
    expect(fe('adv-spawn wolf 1 1')).toMatchObject({ ok: true });
    const id = Object.keys(game.state.spawned).at(-1);
    game.attack(id);
    if (game.world.creatureById(id) && game.state.combat?.foes.includes(id)) wolf = id;
  }
  expect(wolf).toBeTruthy();
  let moved = 0;
  for (let i = 0; i < 6 && game.state.combat?.foes.includes(wolf); i++) {
    const before = game.log.all().length;
    const rec = stepAny();
    if (!rec) break;
    const acts = game.log
      .all()
      .slice(before)
      .filter((r) => r.actor === wolf);
    expect(acts.length).toBeLessThanOrEqual(1);
    moved++;
  }
  expect(moved).toBeGreaterThan(0);
});
