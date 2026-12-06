import { expect, test } from 'vitest';
import { DATA } from '../data/load.js';
import { newGame } from '../world/game.js';
import { shopAccess, shopkeeperOf } from '../world/shopkeeper.js';
import { questLines } from './quest-window.js';

test('委託視窗：人在原店時，未完成寫「先完成才能領取」、完成寫「Enter 領取」', () => {
  const game = newGame(20261112);
  const s = game.world.startVillage;
  const keeper = shopkeeperOf(game.world.seed, DATA, s);
  game.state.player = { x: keeper.member.x + 1, y: keeper.member.y };
  const q = game.quest.take().quest;
  const access = shopAccess(game.world, DATA, game.state);
  const before = questLines(game.world, access, game.state.quest, null)
    .map((e) => e.text)
    .join('');
  expect(before).toContain('先完成才能領取');
  expect(before).not.toContain('回這裡');
  expect(before).not.toContain('完成後回');
  // 完成：清據點把人口設成 0，送口信直接標 done
  if (q.kind === 'deliver') game.state.quest = { ...game.state.quest, done: true };
  else game.state.nests[q.target] = { ...(game.state.nests[q.target] ?? {}), pop: 0 };
  const after = questLines(game.world, access, game.state.quest, null)
    .map((e) => e.text)
    .join('');
  expect(after).toContain('Enter 領取');
}, 60000);
