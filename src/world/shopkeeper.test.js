import { describe, expect, it } from 'vitest';
import { DATA } from '../data/load.js';
import { newGame } from './game.js';
import { walkable } from './settle-layouts.js';
import { shopAccess, shopkeeperOf, shopOpen } from './shopkeeper.js';
import { talkLines } from './talk.js';

const game = newGame(20261112);
const world = game.world;
const s = world.startVillage;
// 第 h 點 m 分是第幾刻（開局是第 1 天 08:00）
const at = (h, m = 0) => (h * 60 + m) * 240 - 8 * 60 * 240;
const keeper = shopkeeperOf(world.seed, DATA, s);
const shop = s.layout.shops?.[0];
const stateAt = (time, x, y) => ({ ...game.state, time, player: { ...game.state.player, x, y } });
const accessAt = (time, x, y) => shopAccess(world, DATA, stateAt(time, x, y));

describe('店主與店面', () => {
  it('每座聚落都有店：店主站在櫃檯旁、店裡走得過去', () => {
    expect(keeper).toBeTruthy();
    expect(shop).toBeTruthy();
    const k = shop.keeper;
    expect(shop.cells.some((c) => c.i === k.i && c.j === k.j)).toBe(true);
    expect(walkable(s.layout.grid[k.j][k.i])).toBe(true);
    // 店主站的那一格真的在聚落裡
    expect(world.settleAt(s.x0 + k.i, s.y0 + k.j)?.settle.id).toBe(s.id);
  });

  it('店主是一個擋路的 NPC，說得出職業', () => {
    const npc = world.npcById(`npc:${s.id}#shop`);
    expect(npc).toBeTruthy();
    expect(npc.villager.name.length).toBeGreaterThan(0);
    expect(npc.villager.roleName).toBe('雜貨商');
    expect(npc.member).toEqual(keeper.member);
    expect(world.isPassable(npc.member.x, npc.member.y)).toBe(false);
  });

  it('營業時間：早上八點開、傍晚六點關', () => {
    expect(shopOpen(at(7, 59))).toBe(false);
    expect(shopOpen(at(8))).toBe(true);
    expect(shopOpen(at(12))).toBe(true);
    expect(shopOpen(at(17, 59))).toBe(true);
    expect(shopOpen(at(18))).toBe(false);
    expect(shopOpen(at(23))).toBe(false);
    expect(shopOpen(at(3))).toBe(false);
  });

  it('T 只在營業時間又貼著店主、或人在店裡才開得了', () => {
    const k = keeper.member;
    // 貼著店主
    const near = accessAt(at(9), k.x + 1, k.y);
    expect(near.canTrade).toBe(true);
    expect(near.near).toBe(true);
    // 店裡的角落（不貼著店主也算）
    const corner = shop.cells.find((c) => Math.max(Math.abs(s.x0 + c.i - k.x), Math.abs(s.y0 + c.j - k.y)) > 1);
    expect(corner).toBeTruthy();
    expect(accessAt(at(9), s.x0 + corner.i, s.y0 + corner.j).canTrade).toBe(true);
    // 站在廣場：太遠
    const p = s.plaza;
    const away = accessAt(at(9), p.x, p.y);
    expect(away.canTrade).toBe(false);
    expect(away.reason).toBe('far');
    // 貼著店主但店關了
    const closed = accessAt(at(19), k.x + 1, k.y);
    expect(closed.open).toBe(false);
    expect(closed.canTrade).toBe(false);
    expect(closed.reason).toBe('closed');
    // 不在聚落裡
    const nowhere = shopAccess({ ...world, settleAt: () => null }, DATA, stateAt(at(9), k.x, k.y));
    expect(nowhere.reason).toBe('settle');
  });

  it('對話多了職業與開店', () => {
    const npc = world.npcById(`npc:${s.id}#shop`);
    const talk = talkLines(world, DATA, npc);
    expect(talk.title).toContain('雜貨商');
    const text = talk.lines.join('');
    expect(text).toContain('雜貨商');
    expect(text).toContain('按 T');
  });
});
