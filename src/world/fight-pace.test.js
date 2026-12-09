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

// 跑（gait.js）：冒險者衝刺時一格不到一輪，有幾步生物不動、體力在掉
test('衝刺時有幾步生物來不及動，體力往下掉', () => {
  expect(game.state.combat?.foes.length).toBeGreaterThan(0);
  while (game.state.gait !== 'sprint') game.gait();
  const counts = [];
  for (let i = 0; i < 8 && game.state.combat; i++) {
    const before = game.log.all().length;
    if (!stepAny()) break;
    counts.push(
      game.log
        .all()
        .slice(before)
        .filter((r) => r.actor && r.actor !== 'player').length,
    );
  }
  expect(counts).toContain(0);
  expect(game.state.run.stamina).toBeLessThan(500);
});

// 追的狼離得遠時用跑：一個動作走不只一格（貼著時只要走一格就咬得到）。
// 冒險者傳到狼 6 格外的幾個空地各走一步，看狼那一步走了幾格（有的地方被樹擋住找不到路，多試幾處）
test('追的狼離得遠時跑起來，一個動作走好幾格', () => {
  const wolf = game.state.combat?.foes[0];
  expect(wolf).toBeTruthy();
  while (game.state.gait !== 'walk') game.gait();
  let longest = 0;
  let tries = 0;
  for (let dx = -6; dx <= 6 && longest < 2 && tries < 12; dx += 3)
    for (let dy = -6; dy <= 6 && longest < 2 && tries < 12; dy += 3) {
      if (Math.max(Math.abs(dx), Math.abs(dy)) !== 6 || !game.state.combat?.foes.includes(wolf)) continue;
      const w = game.world.creatureById(wolf).member;
      const x = w.x + dx;
      const y = w.y + dy;
      if (!game.world.groundPassable(x, y) || game.world.creatureAt(x, y) || !fe(`adv-tp ${x} ${y}`).ok) continue;
      tries++;
      const before = game.log.all().length;
      stepAny();
      for (const r of game.log.all().slice(before))
        if (r.verb === 'cmove' && r.actor === wolf) longest = Math.max(longest, r.data.path.length);
    }
  expect(longest).toBeGreaterThan(1);
});
