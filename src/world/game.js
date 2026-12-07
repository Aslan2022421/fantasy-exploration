// 遊戲世界：狀態只由「種子＋紀錄」決定。每個動作先寫一筆紀錄，再用 apply 套到狀態上；讀檔照做一遍結果一樣。
// 每隔 CHECKPOINT_EVERY 筆存一次檢查點（狀態＋亂數）；地圖不存，用種子重生。存檔記下世界版本，地形生成一改舊紀錄就對不上；冒險者站在走不過去的格子上也算不相容

import { RNG } from 'rot-js';
import { z } from 'zod';
import { createLog, RecordSchema } from '../core/records.js';
import { createStreams, diceSeed, streamSeed } from '../core/rng.js';
import { DATA } from '../data/load.js';
import { createAward } from './award.js';
import { createChronicle } from './chronicle.js';
import { consoleChestAt, openChest } from './console-chest.js';
import { nearAnvil, planBreak, planCraft, planEat, planRepair, planSmelt, planTreat, planUse } from './craft.js';
import { createDoors } from './doors.js';
import { createDrops } from './drops.js';
import { createFight } from './fight.js';
import { apply, emptyState, StateSchema } from './game-state.js';
import { planGather, sourceAt, touches } from './gather.js';
import {
  buildSheet,
  equip as equipSheet,
  heroStats,
  presetHero,
  train as trainSheet,
  unequip as unequipSheet,
  untrain as untrainSheet,
} from './hero.js';
import { stepCost, tryMove } from './move.js';
import { createNestWatch } from './nest-watch.js';
import { overlayWorld } from './overlays.js';
import { paced } from './rules.js';
import { newsFor } from './rumors.js';
import { createSettleWatch } from './settle-watch.js';
import { handTicks } from './skill-effects.js';
import { brokenSlots } from './wear.js';
import { createWorld, startPosition, testStart, WORLD_VERSION } from './world.js';

// 存檔格式：3 起每動一次形狀加一版。23 食物與傷勢、24 門鎖與陷阱、25 好感度、26 委託、27 村民小委託；各版差異見 design/FREEBUFF.md
export const SAVE_FORMAT = 27;
// 走到離一群生物幾格內算第一次見到：照冒險者的察覺視野半徑，生物那邊另照潛行縮短（fight.js）
export const CHECKPOINT_EVERY = 100;
export { apply };

export const SaveSchema = z.object({
  format: z.literal(SAVE_FORMAT),
  world: z.literal(WORLD_VERSION),
  seed: z.number(),
  records: z.array(RecordSchema),
  checkpoint: z
    .object({ at: z.number(), state: StateSchema, rng: z.record(z.string(), z.array(z.number())) })
    .nullable(),
});
const GATHER_TICKS = 4; // 採集資料的時間單位是「中等身高走一格」＝4 刻
const PLAYER = 'player';
// 世界只由種子決定、建好後不會被改（區的快取除外），同一個種子重用上一次建好的（96×96 區建一次要 2 秒）
let lastWorld = null;
function build(seed) {
  if (lastWorld?.seed !== seed) lastWorld = createWorld(seed, DATA);
  return { rng: createStreams(seed), world: lastWorld };
}
function makeGame(seed, rng, baseWorld, log, initialState, checkpoint) {
  let state = initialState;
  let lastCheckpoint = checkpoint;
  let shown = null; // 畫面逐格播放時暫時顯示的生物樣子（null＝照狀態）
  const world = overlayWorld(baseWorld, DATA, { state: () => state, creatures: () => shown ?? state.creatures });
  function record(entry) {
    const before = state;
    const rec = log.append({ time: state.time, actor: PLAYER, ...entry });
    state = apply(state, rec);
    if ((rec.id + 1) % CHECKPOINT_EVERY === 0) {
      lastCheckpoint = { at: rec.id, state: structuredClone(state), rng: rng.snapshot() };
    }
    // 磨到上限的裝備壞掉，各記一筆（起因是這一下）
    if (rec.data?.wear)
      for (const slot of brokenSlots(state.hero))
        record({ verb: 'break', data: planBreak(DATA, state, slot), cause: rec.id });
    award.award(rec, before);
    drops.afterAttack(rec);
    return rec;
  }
  const award = createAward({ data: DATA, world, state: () => state, record });
  const craftDice = () => RNG.clone().setSeed(diceSeed(seed, `craft:${log.size}`));
  const paceDice = () => RNG.clone().setSeed(diceSeed(seed, `pace:${log.size}`)); // 這個動作花的刻數浮動多少
  // 製造、修理、熔煉、用掉補給品（craft.js）：做不到回傳 { refused }，做了記一筆
  const craftAct = (verb, plan, cause) => (plan.refused ? plan : after(record({ verb, data: plan, cause })));
  const anvil = () => nearAnvil(world, DATA, state.player);
  // 換上或脫下：紀錄寫好換完的裝備欄、背包與耐久，花一個動作的刻數（戰鬥中生物接著動）
  function swapGear(next, what, cause) {
    if (next.refused) return next;
    const { gear, items, wear, itemWear } = next;
    const duration = paced(handTicks(heroStats(DATA, state.hero).ticks, state.hero.skills.deftness ?? 0), paceDice());
    const rec = record({ verb: 'equip', data: { ...what, gear, items, wear, itemWear, duration }, cause });
    fight.afterMove(rec.id);
    return after(rec);
  }
  // 每一筆的骰子用「主種子＋這筆紀錄的編號」開，讀檔從檢查點接著做也一樣
  const fight = createFight({
    world,
    data: DATA,
    state: () => state,
    record,
    dice: (tag) => RNG.clone().setSeed(diceSeed(seed, `${tag}:${log.size}`)),
    sight: () => heroStats(DATA, state.hero).sight, // 視野半徑照察覺，不是固定 10 格
    startAt: log.get(0).data.at,
  });
  // 打倒動物掉肉與皮（drops.js），骰子用「主種子＋這筆紀錄的編號」開
  const drops = createDrops({
    data: DATA,
    state: () => state,
    record,
    dice: () => RNG.clone().setSeed(diceSeed(seed, `loot:${log.size}`)),
  });
  const nests = createNestWatch({
    world,
    data: DATA,
    state: () => state,
    record,
    dice: (tag) => RNG.clone().setSeed(diceSeed(seed, `${tag}:${log.size}`)),
  });
  // 歷史（事件、統計、走過的區）與傳聞：從紀錄算，不進存檔
  const chronicle = createChronicle(log, baseWorld.zoneSize);
  const news = (s, speaker) => newsFor(chronicle, s, speaker, state.time, baseWorld.zoneSize);
  const dealDice = () => RNG.clone().setSeed(diceSeed(seed, `deal:${log.size}`)); // 談價的骰子：主種子＋紀錄編號
  const settles = createSettleWatch({ world, state: () => state, record, news, data: DATA, dice: dealDice });
  // 花時間的動作做完之後：據點看一次（清光、重生、看到時擲對抗）
  const after = (rec) => {
    if (rec && !rec.refused) nests.afterAction(rec.id);
    return rec;
  };
  // 墓室的門鎖與陷阱（doors.js）：Q 撬鎖，撬不開會觸發機關
  const doors = createDoors({
    world,
    data: DATA,
    state: () => state,
    record,
    after,
    dice: () => RNG.clone().setSeed(diceSeed(seed, `lock:${log.size}`)),
  });
  return {
    seed,
    world,
    log,
    rng,
    get state() {
      return state;
    },
    get hero() {
      return heroStats(DATA, state.hero);
    },
    // 畫面播放用：暫時讓世界照 creatures 顯示生物（只在播放中、不接受輸入時用），null 回到現在的狀態
    showCreatures(creatures) {
      shown = creatures;
    },
    fight,
    // 移動一步；擋住回傳 null，不記錄。走一格花的刻數照速度與移動速度，戰鬥內外一樣；戰鬥中走完生物接著動
    move(dir, cause = null) {
      const from = state.player;
      const to = tryMove(world, from, dir);
      if (to.x === from.x && to.y === from.y) return null;
      const stats = heroStats(DATA, state.hero); // 一步只算一次：走一格的刻數與視野半徑
      const duration = paced(stepCost(world, from, to, stats.moveTicks, state.hero.skills.athletics), paceDice());
      const rec = record({ verb: 'move', data: { from, to, dir, duration }, cause });
      // 走到離一群生物視野半徑內，第一次見到這個物種就記一筆（起因是這一步，不花時間）
      for (const { herd, near } of world.herdsNear(to.x, to.y, stats.sight)) {
        const id = DATA.species[herd.species].id;
        if (state.seen[id] !== undefined) continue;
        record({
          verb: 'spot',
          target: { x: near.x, y: near.y },
          data: { species: id, herd: herd.id, count: herd.members.length },
          cause: rec.id,
        });
      }
      fight.afterMove(rec.id);
      settles.quest.arrive(to);
      return after(rec);
    },
    // 做不到的事記一筆（不改狀態）：reason 是 range、combat、today、gone
    refuse(reason, target = null, cause = null) {
      return record({ verb: 'refuse', target, data: { reason }, cause });
    },
    // 攻擊一隻生物（不在戰鬥中就先開戰），生物接著動；打不到回傳 { refused }
    attack: (id, cause = null) => after(fight.attack(id, cause)),
    rest: (cause = null) => after(fight.rest(cause)),
    observe: (id, cause = null) => fight.observe(id, cause),
    intimidate: (cause = null) => after(fight.intimidate(cause)),
    pray: (cause = null) => after(fight.pray(cause)),
    // 換上背包裡的一件裝備，花一個動作的刻數（戰鬥中生物接著動）；不能換回傳 { refused }
    equip: (item, cause = null) => swapGear(equipSheet(DATA, state.hero, item), { item }, cause),
    // 脫下身上那一格（weapon、shield、armor）放回背包，一樣花一個動作；記成 equip（data 帶 off：脫下的那件）
    unequip: (slot, cause = null) =>
      swapGear(unequipSheet(state.hero, slot), { item: null, off: state.hero.gear[slot] }, cause),
    // 把可用經驗投進一項技能或屬性（可以只投一部分，滿一級就升；不花時間）；沒有可用經驗或到上限回傳 { refused }
    train(kind, id) {
      const r = trainSheet(state.hero, kind, id, state.growth.total - state.growth.spent);
      if (r.refused) return r;
      const { attrs, skills, xpIn } = r.sheet;
      return record({ verb: 'train', data: { kind, id, cost: r.cost, leveled: r.leveled, attrs, skills, xpIn } });
    },
    // 把這一級投進去、還沒滿的經驗拿回來，變回可用經驗；沒投過回傳 { refused }
    untrain(kind, id) {
      const r = untrainSheet(state.hero, kind, id);
      if (r.refused) return r;
      return record({ verb: 'untrain', data: { kind, id, refund: r.refund, xpIn: r.sheet.xpIn } });
    },
    // 測試控制台（console.js）寫紀錄用：跟一般動作一樣寫一筆再套上去，不另外花時間（時間寫在紀錄的 data 裡）
    command: (entry) => after(record({ actor: 'console', ...entry })),
    plan(to, steps) {
      return record({ verb: 'plan', target: to, data: { steps } });
    },
    examine(at, what) {
      return record({ verb: 'examine', target: at, data: { what } });
    },
    blocked(cause) {
      return record({ verb: 'blocked', data: {}, cause });
    },
    // 這格能不能採：回傳那處來源（樹冠會換成樹幹那格；據點還沒開的寶箱也算，Q 是打開）或 null
    sourceAt: (at) =>
      consoleChestAt(state, at.x, at.y) ?? nests.chestAt(at.x, at.y) ?? sourceAt(world, DATA, at.x, at.y),
    // 採 at 那處來源一次（寶箱是打開）：要站在旁邊（或上面）、不在戰鬥中。不能採回傳 null，不記錄。
    // 每次採集的骰子用「主種子＋這筆紀錄的編號」開，讀檔從檢查點接著做也一樣
    gather(at, cause = null) {
      const chest = consoleChestAt(state, at.x, at.y) ?? nests.chestAt(at.x, at.y);
      if (chest) {
        const open = openChest(chest, state, { data: DATA, cause, record, openNest: () => nests.open(chest, cause) });
        return open && after(open);
      }
      const src = sourceAt(world, DATA, at.x, at.y);
      const p = state.player;
      if (state.combat || !src || !touches(src, p)) return null;
      const dice = RNG.clone().setSeed(diceSeed(seed, `gather:${log.size}`));
      const data = planGather(world, DATA, state, src, dice);
      const before = data.done ? settles.econBefore(src) : [];
      const rec = record({
        verb: 'gather',
        target: { x: src.x, y: src.y },
        data: { ...data, duration: data.duration * GATHER_TICKS },
        cause,
      });
      settles.econAfter(before, rec.id);
      return after(rec);
    },
    // 村民說話、買賣、談價（交涉）與表演（聚落經濟第二批）
    talk: (id, cause = null) => settles.talk(id, cause),
    trade: (kind, item, cause = null) => settles.trade(kind, item, cause),
    haggle: settles.haggle,
    quest: settles.quest,
    perform: settles.perform,
    chronicle,
    nearAnvil: anvil,
    craft: (id, cause = null) => craftAct('craft', planCraft(DATA, state, id, anvil(), craftDice()), cause),
    repair: (slot, cause = null) => craftAct('repair', planRepair(DATA, state, slot, anvil()), cause),
    smelt: (index, cause = null) => craftAct('smelt', planSmelt(DATA, state, index, anvil()), cause),
    use: (material, cause = null) => craftAct('use', planUse(DATA, state, material), cause),
    eat: (material, cause = null) => craftAct('eat', planEat(DATA, state, material), cause),
    treat: (material, cause = null) => craftAct('treat', planTreat(DATA, state, material, craftDice()), cause),
    // 村民說話的內容（talk.js 的 extra）：這個人現在會講的傳聞、誰讓據點沒有怪物、剛收到小委託的謝詞
    talkExtra: (npc) => {
      const last = log.all().at(-1);
      return {
        news: news(npc.settle, npc.id),
        clearedBy: (nestId) => chronicle.clearedBy(nestId),
        thanks: last?.verb === 'questclaim' && last.data.kind === 'errand' && last.data.target === npc.id,
      };
    },
    nests,
    doorAt: doors.doorAt,
    unlock: doors.unlock,
    serialize() {
      return { format: SAVE_FORMAT, world: WORLD_VERSION, seed, records: log.all(), checkpoint: lastCheckpoint };
    },
  };
}

// options：{ choices }（建角畫面選好的，hero.js 的 buildSheet）；或 { race, cls } 用預設選擇（網址捷徑、測試）
export function newGame(seed, options = {}) {
  const { rng, world } = build(seed);
  const log = createLog();
  const hero = options.choices
    ? buildSheet(DATA, options.choices)
    : presetHero(DATA, options, RNG.clone().setSeed(streamSeed(seed, 'hero')));
  const hp = heroStats(DATA, hero).hpMax;
  // 測試模式：options.goto 是聚落種類，從最近那一座出發（找不到照常從起點村莊）
  const at = (options.goto && testStart(world, options.goto)) || startPosition(world);
  const rec = log.append({ time: 0, actor: PLAYER, verb: 'start', data: { at, hero, hp } });
  return makeGame(seed, rng, world, log, apply(emptyState(), rec), null);
}

// 讀檔：格式不對回傳 null（呼叫端開新遊戲）。fromCheckpoint 為 false 時一律從頭重放（測試用）
export function loadGame(saved, { fromCheckpoint = true } = {}) {
  const parsed = SaveSchema.safeParse(saved);
  if (!parsed.success) return null;
  const { seed, records, checkpoint } = parsed.data;
  const { rng, world } = build(seed);
  let state = emptyState();
  let from = 0;
  const useCheckpoint = fromCheckpoint && checkpoint && checkpoint.at < records.length;
  if (useCheckpoint) {
    state = structuredClone(checkpoint.state);
    rng.restore(checkpoint.rng);
    from = checkpoint.at + 1;
  }
  for (let i = from; i < records.length; i++) state = apply(state, records[i]);
  const game = makeGame(seed, rng, world, createLog(records), state, useCheckpoint ? checkpoint : null);
  // 保險：套完紀錄後冒險者站在走不過去的格子上，表示紀錄跟這張地圖對不上，當成不相容
  if (!game.world.isPassable(state.player.x, state.player.y)) return null;
  return game;
}
