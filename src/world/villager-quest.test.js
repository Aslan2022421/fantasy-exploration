import { describe, expect, it } from 'vitest';
import { DATA } from '../data/load.js';
import { newGame } from './game.js';
import { residentsOf, workKindOf } from './villagers.js';

const seed = 20261112;

// 找一個現在在田裡或攤位上工的村民，站到他旁邊；開局是 08:00，正好上工
function setup() {
  const game = newGame(seed);
  const s = game.world.startVillage;
  const v = residentsOf(game.world, DATA, s).find((o) =>
    ['fields', 'market'].includes(workKindOf(game.world.seed, s, o)),
  );
  if (!v) throw new Error('起點村莊沒有在田裡或攤位上工的村民');
  const npc = game.world.npcById(`npc:${v.id}`);
  game.state.player = { x: npc.member.x + 1, y: npc.member.y };
  return { game, s, v, npc };
}

describe('村民的小委託', () => {
  it('貼著田裡或攤位上的村民才看得到，同一狀態給同一筆；一次只能接一筆', () => {
    const { game, s } = setup();
    const offer = game.quest.offer();
    expect(offer).toMatchObject({ kind: 'errand', settle: s.id });
    expect(offer.giver).toMatch(/^npc:/);
    expect(offer.target).not.toBe(offer.giver);
    expect(['一籃菜', '一句口信', '一把工具']).toContain(offer.what);
    expect(offer.reward).toBeGreaterThanOrEqual(4);
    expect(offer.due).toBeGreaterThan(game.state.time);
    expect(game.quest.offer()).toEqual(offer);
    // 走到聚落外就看不到（廣場可能貼著顧攤位的村民，不能拿來測「太遠」）
    game.state.player = { x: s.x0 - 5, y: s.y0 - 5 };
    expect(game.quest.offer()).toBeNull();
    // 回村民旁邊接下
    game.state.player = {
      x: game.world.npcById(offer.giver).member.x + 1,
      y: game.world.npcById(offer.giver).member.y,
    };
    const r = game.quest.take();
    expect(r.rec.verb).toBe('questtake');
    expect(game.state.quest).toMatchObject({ kind: 'errand', target: offer.target, giver: offer.giver });
    expect(game.quest.take().refused).toBe('active');
  }, 60000);

  it('跟收件人說到話就結清：拿到謝禮與好感度，不算店主那一筆', () => {
    const { game } = setup();
    const q = game.quest.take().quest;
    const money = game.state.money;
    const regard = game.state.regard[q.settle] ?? 0;
    const target = game.world.npcById(q.target);
    game.state.player = { x: target.member.x + 1, y: target.member.y };
    const rec = game.talk(q.target, 'test');
    expect(rec.verb).toBe('questclaim');
    expect(game.state.money).toBe(money + q.reward);
    expect(game.state.regard[q.settle]).toBe(regard + 1);
    expect(game.state.quest).toBeNull();
    expect(game.state.quests[q.settle] ?? 0).toBe(0);
  }, 60000);

  it('跟別人說話不算送到；期限過了也不給錢', () => {
    const { game } = setup();
    const q = game.quest.take().quest;
    const other = residentsOf(game.world, DATA, game.world.startVillage).find((o) => `npc:${o.id}` !== q.target);
    const npc = game.world.npcById(`npc:${other.id}`);
    game.state.player = { x: npc.member.x + 1, y: npc.member.y };
    game.talk(`npc:${other.id}`, 'test');
    expect(game.state.quest).not.toBeNull();
    const money = game.state.money;
    game.state.time = q.due + 1;
    const target = game.world.npcById(q.target);
    game.state.player = { x: target.member.x + 1, y: target.member.y };
    game.talk(q.target, 'test');
    expect(game.state.quest).toBeNull();
    expect(game.state.money).toBe(money);
  }, 60000);
});
