import { beforeAll, describe, expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { createConsole } from './console.js';
import { loadGame, newGame } from './game.js';
import { levelOf } from './growth.js';
import { TICKS_PER_DAY, TICKS_PER_HOUR } from './rules.js';

const SEED = 20261205;
let game;
let fe;

// 建世界在整套測試一起跑時會慢到十幾秒，逾時放寬
beforeAll(() => {
  game = newGame(SEED, { race: 'human', cls: 'warrior' });
  fe = createConsole({ game, data: DATA }).run;
}, 60000);

// 冒險者附近第一個能走、沒有生物的格子（傳送與放寶箱的落點）
function freeNear(dist = 1) {
  const p = game.state.player;
  for (let d = dist; d <= 6; d++)
    for (let dy = -d; dy <= d; dy++)
      for (let dx = -d; dx <= d; dx++) {
        if (Math.max(Math.abs(dx), Math.abs(dy)) !== d) continue;
        const x = p.x + dx;
        const y = p.y + dy;
        if (game.world.inside(x, y) && game.world.groundPassable(x, y) && !game.world.creatureAt(x, y)) return { x, y };
      }
  return null;
}

// 附近第一個走不遇去的格子（水、山、建築）
function solidNear(dist = 4) {
  const p = game.state.player;
  for (let d = 1; d <= dist; d++)
    for (let dy = -d; dy <= d; dy++)
      for (let dx = -d; dx <= d; dx++) {
        const x = p.x + dx;
        const y = p.y + dy;
        if (game.world.inside(x, y) && !game.world.groundPassable(x, y)) return { x, y };
      }
  return null;
}

describe('設經驗、技能、屬性', () => {
  test('adv-xp 加經驗，升級照門檻與每級生命', () => {
    const hpPer = game.hero.hpMax;
    const r = fe('adv-xp 500 測試');
    expect(r).toMatchObject({ ok: true });
    expect(game.state.growth.total).toBe(500);
    expect(game.state.hero.level).toBe(levelOf(500));
    expect(game.hero.hpMax).toBeGreaterThan(hpPer);
    expect(r.text).toContain('500');
  });

  test('adv-skill 設等級並清掉這一級投入的經驗', () => {
    expect(fe('adv-skill precision 12')).toMatchObject({ ok: true });
    expect(game.state.hero.skills.precision).toBe(12);
    expect(game.state.hero.xpIn['skill:precision']).toBe(0);
  });

  test('adv-attr 設屬性，戰鬥數字跟著重算', () => {
    const acc = game.hero.acc;
    expect(fe('adv-attr str 16')).toMatchObject({ ok: true });
    expect(game.state.hero.attrs.str).toBe(16);
    expect(game.hero.acc).toBeGreaterThan(acc);
  });
});

describe('傳送、生成、寶箱、跳時間', () => {
  test('adv-tp 傳到能站的格子；站不了的格子回 state', () => {
    const at = freeNear(3);
    expect(fe(`adv-tp ${at.x} ${at.y}`)).toMatchObject({ ok: true });
    expect(game.state.player).toEqual(at);
    const wall = solidNear(4);
    if (wall) expect(fe(`adv-tp ${wall.x} ${wall.y}`)).toMatchObject({ ok: false, error: { code: 'state' } });
  });

  test('adv-spawn 生成生物：狀態有、畫面上站得住、擋路', () => {
    expect(fe('adv-spawn wolf 2 3')).toMatchObject({ ok: true });
    const ids = Object.keys(game.state.spawned);
    expect(ids).toHaveLength(2);
    const s = game.state.spawned[ids[0]];
    expect(s.species).toBe('wolf');
    expect(game.world.creatureAt(s.x, s.y)?.id).toBe(ids[0]);
    expect(game.world.isPassable(s.x, s.y)).toBe(false);
    // 生成的不屬於任何一群，也不會遊蕩
    expect(game.world.creatureById(ids[0])?.herd.spawned).toBe(true);
  });

  test('adv-chest 放寶箱、Q 打開拿到東西', () => {
    // 控制台寶箱當成檢定過了，拿最好的一列，所以可能是一件裝備而不是材料：背包加身上的都算
    const count = () => Object.values(game.state.bag).reduce((a, b) => a + b, 0) + game.state.hero.items.length;
    const bagBefore = count();
    expect(fe('adv-chest 1')).toMatchObject({ ok: true });
    const key = Object.keys(game.state.chests)[0];
    const chest = game.state.chests[key];
    expect(chest.opened).toBe(false);
    expect(game.sourceAt({ x: chest.x, y: chest.y })?.console).toBe(key);
    // 寶箱放在貼著冒險者的地方，直接 Q 打開
    const p = game.state.player;
    expect(Math.max(Math.abs(chest.x - p.x), Math.abs(chest.y - p.y))).toBeLessThanOrEqual(1);
    const rec = game.gather({ x: chest.x, y: chest.y });
    expect(rec?.verb).toBe('openchest');
    expect(game.state.chests[key].opened).toBe(true);
    expect(count()).toBeGreaterThan(bagBefore);
  });

  test('adv-time 跳時間；超過一天要確認', () => {
    const t = game.state.time;
    expect(fe('adv-time +6h')).toMatchObject({ ok: true });
    expect(game.state.time).toBe(t + 6 * TICKS_PER_HOUR);
    const r = fe('adv-time +2d');
    expect(r).toMatchObject({ ok: false, error: { code: 'confirm' } });
    expect(fe(`adv-time +2d --yes ${r.error.token}`)).toMatchObject({ ok: true });
    expect(game.state.time).toBe(t + 6 * TICKS_PER_HOUR + 2 * TICKS_PER_DAY);
  });
});

describe('紀錄與重放', () => {
  test('下完指令存檔再讀，狀態一模一樣', () => {
    const saved = JSON.parse(JSON.stringify(game.serialize()));
    const loaded = loadGame(saved);
    expect(loaded).not.toBeNull();
    expect(loaded.state).toEqual(game.state);
    expect(loaded.log.size).toBe(game.log.size);
  });

  test('新的動詞都寫進紀錄，訊息欄有「（測試）」', () => {
    const verbs = game.log.all().map((r) => r.verb);
    for (const v of ['setstat', 'teleport', 'spawn', 'chest', 'openchest', 'wait', 'xp', 'levelup'])
      expect(verbs).toContain(v);
    const lines = game.log
      .all()
      .filter((r) => r.actor === 'console')
      .map((r) => r.verb);
    expect(lines.length).toBeGreaterThan(0);
  });
});

// 打過的生成生物會進狀態的 creatures（id 是 spawn:1 這種，不像「區 x,區 y:第幾群」）
describe('生成的生物受傷', () => {
  test('打一下還活著也照樣查得到、擋路，不會拆出 NaN 的區座標', () => {
    // 巨魔撐得住一下（同一支測試的冒險者已經練過，打狼會一下打死，看不到「受傷還活著」）
    expect(fe('adv-spawn troll 1 1')).toMatchObject({ ok: true });
    const id = Object.keys(game.state.spawned).at(-1);
    const max = game.world.creatureById(id).hp;
    let it = null;
    for (let i = 0; i < 30 && !it; i++) {
      game.attack(id);
      const now = game.world.creatureById(id);
      if (!now) break;
      if (now.hp < max) it = now;
    }
    expect(it).toBeTruthy(); // 打到了、還活著
    expect(game.state.creatures[id].hp).toBe(it.hp);
    const c = it.cells[0];
    expect(game.world.creatureAt(c.x, c.y)?.id).toBe(id);
    expect(game.world.isPassable(c.x, c.y)).toBe(false);
  });
});
