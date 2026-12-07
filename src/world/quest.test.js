import { describe, expect, it } from 'vitest';
import { DATA } from '../data/load.js';
import { newGame } from './game.js';
import { shopkeeperOf } from './shopkeeper.js';

const seed = 20261112;
// 站到店主櫃檯旁邊；開局 08:00，店開著
function setup() {
  const game = newGame(seed);
  const s = game.world.startVillage;
  const keeper = shopkeeperOf(game.world.seed, DATA, s);
  game.state.player = { x: keeper.member.x + 1, y: keeper.member.y };
  return { game, s, keeper };
}

describe('店主的委託與期限', () => {
  it('貼著店主才看得到委託，同一時刻給的同一筆；接下後不能再接', () => {
    const { game, s } = setup();
    // 走到聚落外：太遠，沒有委託可接（廣場可能貼著顧攤位的村民，不能拿來測「太遠」）
    game.state.player = { x: s.x0 - 5, y: s.y0 - 5 };
    expect(game.quest.offer()).toBeNull();
    expect(game.quest.take().refused).toBe('giver');
    // 回到櫃檯旁
    const keeper = shopkeeperOf(game.world.seed, DATA, s);
    game.state.player = { x: keeper.member.x + 1, y: keeper.member.y };
    const offer = game.quest.offer();
    expect(offer).toMatchObject({ settle: s.id });
    expect(['clear', 'deliver']).toContain(offer.kind);
    expect(offer.reward).toBeGreaterThan(0);
    expect(offer.regard).toBeGreaterThan(0);
    expect(offer.due).toBeGreaterThan(game.state.time);
    // 同一個狀態再問一次，還是同一筆
    expect(game.quest.offer()).toEqual(offer);
    const r = game.quest.take();
    expect(r.rec.verb).toBe('questtake');
    expect(game.state.quest).toMatchObject({ kind: offer.kind, target: offer.target, due: offer.due });
    expect(game.quest.take().refused).toBe('active');
  }, 60000); // 生世界很重：整個測試檔一起跑時會超過預設的逾時

  it('完成後回原店領錢與好感，委託清掉、算這家店一筆', () => {
    const { game, s, keeper } = setup();
    const q = game.quest.take().quest;
    const money = game.state.money;
    const regard = game.state.regard[s.id] ?? 0;
    if (q.kind === 'deliver') {
      const target = game.world.settleById(q.target);
      game.quest.arrive(target.plaza);
      expect(game.state.quest.done).toBe(true);
    } else {
      // 模擬清掉：nest-watch 會寫 clearedAt，隱藏人口不一定變成 0（真正的完成判定看 clearedAt）
      game.state.nests[q.target] = { ...(game.state.nests[q.target] ?? {}), pop: 52, clearedAt: game.state.time };
    }
    expect(game.quest.met()).toBe(true);
    // 還在櫃檯旁
    expect(game.state.player).toEqual({ x: keeper.member.x + 1, y: keeper.member.y });
    const r = game.quest.claim();
    expect(r.rec.verb).toBe('questclaim');
    expect(game.state.money).toBe(money + q.reward);
    expect(game.state.regard[s.id]).toBe(regard + q.regard);
    expect(game.state.quest).toBeNull();
    expect(game.state.quests[s.id]).toBe(1);
  });

  it('沒完成、或在別的地方，都不能領', () => {
    const { game, s } = setup();
    const q = game.quest.take().quest;
    if (q.kind === 'deliver') expect(game.quest.claim().refused).toBe('unmet');
    game.state.player = { ...s.plaza };
    expect(game.quest.claim().refused).toBe('giver');
    expect(game.state.quest).not.toBeNull();
  });

  it('送口信：走進目標聚落才算送到，別的聚落不算', () => {
    const { game, s } = setup();
    const others = game.world.settlesNear(s.plaza.x, s.plaza.y, 400).filter((o) => o.id !== s.id);
    const target = others[0] ?? s;
    game.state.quest = {
      kind: 'deliver',
      settle: s.id,
      settleName: s.name,
      target: target.id,
      targetName: target.name,
      due: game.state.time + 345600,
      reward: 10,
      regard: 1,
      done: false,
    };
    // 站回自家廣場：不是目標，不算送到
    game.quest.arrive(s.plaza);
    expect(game.state.quest.done).toBe(false);
    game.quest.arrive(target.plaza);
    expect(game.state.quest.done).toBe(true);
    expect(game.quest.met()).toBe(true);
  });

  it('過了期限就失效，領不到錢', () => {
    const { game } = setup();
    const q = game.quest.take().quest;
    const money = game.state.money;
    game.state.time = q.due + 1;
    expect(game.quest.claim().refused).toBe('expired');
    expect(game.state.quest).toBeNull();
    expect(game.state.money).toBe(money);
    expect(game.state.quests).toEqual({});
  });
});
