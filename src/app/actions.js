// 冒險者的動作：走一步、點地圖自動走、選定目標（查看）、Q 對目標動手（挖礦、伐木、採集、撬鎖、攻擊生物）、
// 戰鬥中結束回合、休息（F 威嚇、P 祈禱同一條）。花時間的動作要輪到冒險者才做，做完把回合交回排程；每個動作都寫進紀錄
// - 右鍵選定並查看（生物第一次見到要先花時間看：學識、洞察）；撞上樹幹或生物只選定，撞上村民是說話
// - Q：沒貼著目標先走到旁邊再動手（遠程武器在射程內直接射）；沒目標時採腳下那處；戰鬥中一步、一擊，生物接著動

import { findPath, findPathNextTo, stepDirection } from '../world/path.js';
import { createTargets } from './action-targets.js';
import { changedCells } from './changed-cells.js';
import { createMoverWatch } from './movers.js';
import { createPlayback } from './playback.js';
import { createWalker } from './walker.js';

// persist()：存檔並把訊息欄捲回最新；redraw()：重畫；describe(cell)：查看的文字；talk(npc)：打開對話框
export function createActions({ game, turns, worldView, describe, persist, redraw, talk = () => {} }) {
  const world = game.world;
  const player = () => game.state.player;
  const same = (a, b) => a && b && a.x === b.x && a.y === b.y;
  const targets = createTargets({ game, world, player });
  const { creatureSrc, npcSrc, inRange } = targets;
  let examined = null; // 查看中、選定成目標的那一格
  let targetId = null; // 選定的是生物時記牠的 id（牠會移動，格子跟著換）
  const playback = createPlayback({
    game,
    redraw: () => redraw(),
    invalidate: (ids) => worldView.invalidateCells(ids.flatMap((id) => world.creatureById(id)?.cells ?? [])),
  });

  // 新寫進的紀錄動到的格子（changed-cells.js）：丟掉畫面快取
  function refresh(fromId) {
    const cells = changedCells(game, fromId);
    if (cells.length) worldView.invalidateCells(cells);
  }

  // 選定的生物還活著（村民還在）就把目標格子換到牠現在的位置，不然收起
  const byId = (id) => (id?.startsWith('npc:') ? world.npcById(id) : world.creatureById(id));
  function followTarget() {
    const now = targetId && byId(targetId);
    examined = now ? { x: now.member.x, y: now.member.y } : null;
    if (!now) targetId = null;
  }

  // 動作前後比對附近誰動了：丟畫面快取、記朝向（movers.js）
  const wandered = createMoverWatch(world, worldView, player);

  // 做完之後，有生物移動就逐格播放（播放中不接受輸入）
  function played(fn) {
    const creatures = game.state.creatures;
    const fromId = game.log.size;
    const r = wandered(fn);
    playback.play(creatures, fromId);
    return r;
  }

  function act(fn) {
    if (!turns.playersTurn || playback.busy) return null;
    const before = game.log.size;
    const rec = played(fn);
    if (rec && !rec.refused) {
      turns.endTurn(rec.data?.duration ?? 0);
      refresh(before);
      // 選定的生物留著當目標（跟著牠走），其他動作收起
      if (targetId) followTarget();
      else examined = null;
      persist();
    }
    return rec;
  }

  // 戰鬥的動作（攻擊、結束回合、休息）：做不到時記一筆原因
  function fightAct(fn, target = null, cause = null) {
    const r = act(fn);
    if (r?.refused) note(() => game.refuse(r.refused, target, cause));
    return r;
  }

  function note(fn) {
    fn();
    persist();
  }

  // 寫了紀錄（沒被拒絕）才存檔，結果原樣回傳
  function saved(r) {
    if (!r.refused) persist();
    return r;
  }

  // 自動走（walker.js）：stop 收起路線，walk 照路線走、走完做 arrive
  const walker = createWalker({ game, turns, act, note, busy: () => playback.busy, player, redraw: () => redraw() });
  const { stop, walk } = walker;

  // 採 src 一次；變了的格子丟掉畫面快取
  function gatherAt(src, cause = null) {
    const rec = act(() => game.gather(src, cause));
    if (!rec) return;
    worldView.invalidateCells(Object.keys(rec.data.cells).map((k) => ({ x: +k.split(',')[0], y: +k.split(',')[1] })));
    if (game.sourceAt(src)) examined = { x: src.x, y: src.y };
  }

  // 跟村民說話（要貼著）：記一筆、打開對話框，村民留著當目標
  function talkTo(v, cause = null) {
    const rec = game.talk(v.id, cause);
    if (!rec) return;
    persist();
    targetId = v.id;
    followTarget();
    talk(world.npcById(v.id));
  }
  // 目標是生物或村民（會移動）時，每一步前照牠現在的位置重算走到旁邊的路（walker.js），選定的格子也跟著換
  function chase(id) {
    return () => {
      const now = byId(id);
      if (!now) return null;
      if (targetId === id) examined = { x: now.member.x, y: now.member.y };
      return findPathNextTo(world, player(), { x: now.member.x, y: now.member.y, cells: now.cells });
    };
  }
  // 走到旁邊再做 run；走不到回傳 false（撬鎖、採集、攻擊、說話共用）
  function approach(target, run) {
    const steps = findPathNextTo(world, player(), target);
    if (steps === null) return false;
    if (steps.length) walk(steps, target, run, target.id ? chase(target.id) : null);
    else run(null);
    return true;
  }
  // 撬開墓室的石門（盜竊對難度 16；撬不開會觸發機關）
  const unlockAt = (door, cause = null) => fightAct(() => game.unlock({ x: door.x, y: door.y }, cause), door, cause);
  // 攻擊一隻生物（花一個動作的刻數，生物接著動）；牠還活著就繼續當目標
  function attackAt(cr, cause = null) {
    targetId = cr.id;
    fightAct(() => game.attack(cr.id, cause), { x: cr.x, y: cr.y }, cause);
    followTarget();
  }
  function look(cell) {
    const src = game.sourceAt(cell);
    const cr = src ? null : (creatureSrc(cell) ?? npcSrc(cell));
    const at = src || cr ? { x: (src ?? cr).x, y: (src ?? cr).y } : cell;
    if (same(examined, at)) {
      examined = null;
      targetId = null;
      return;
    }
    examined = at;
    targetId = cr?.id ?? null;
    if (cr?.id && !cr.id.startsWith('npc:') && act(() => game.observe(cr.id))?.verb === 'observe') return; // 看透了
    note(() => game.examine(cell, describe(cell)));
  }
  return {
    get examined() {
      return examined;
    },
    // 生物的回合還在播放：不接受輸入；訊息欄只顯示到 logUpTo 那一筆（null＝全部）
    get busy() {
      return playback.busy;
    },
    get logUpTo() {
      return playback.upTo;
    },
    // 播放中按鍵或點地圖：畫面直接跳到結果，之後照常做那個動作
    skipPlayback() {
      return playback.skip();
    },
    get walking() {
      return walker.steps;
    },
    stop,
    look,
    // Esc：取消選定的目標（連帶收起查看與路線）；本來就沒選定回傳 false
    deselect() {
      if (!examined) return false;
      examined = null;
      targetId = null;
      return true;
    },
    step(dx, dy) {
      stop();
      const to = { x: player().x + dx, y: player().y + dy };
      const rec = act(() => game.move(stepDirection(player(), to)));
      if (rec) return;
      // 撞上村民就說話；撞上能採的來源或生物只選定
      const v = npcSrc(to);
      if (v) return talkTo(v);
      const src = game.sourceAt(to) ?? creatureSrc(to);
      if (src && !same(examined, src)) look(to);
    },
    rest() {
      stop();
      return fightAct(() => game.rest());
    },
    extra(kind, ...args) {
      stop();
      return fightAct(() => game[kind](...args));
    },
    // B 視窗：equip 換裝、craft 製造、repair 修理、smelt 熔煉、use 補給品（game 的同名方法），都花時間
    bag(kind, key) {
      stop();
      return fightAct(() => game[kind](key));
    },
    // K 技能視窗、C 角色頁：把可用經驗投進一項（可以只投一部分），或把這一級投的拿回來（不花時間）
    train: (kind, id) => saved(game.train(kind, id)),
    untrain: (kind, id) => saved(game.untrain(kind, id)),
    go(cell) {
      examined = null;
      targetId = null;
      const steps = findPath(world, player(), cell);
      if (steps.length) walk(steps, cell);
    },
    // 空白鍵：有選定的目標、畫出路線時出發，走到路線終點；能採的來源與生物走到旁邊，不動手（動手按 Q）
    startRoute() {
      if (!examined || walker.steps.length) return false;
      const target = examined;
      const route = this.shownPath();
      if (!route?.reachable || !route.steps.length) return false;
      walk(route.steps, target, null, targetId ? chase(targetId) : null);
      return true;
    },
    actOnTarget() {
      if (targetId) followTarget();
      // 村民：貼著就說話，不然先走到旁邊
      const v = npcSrc(examined);
      if (v) return void approach(v, (cause) => talkTo(npcSrc(examined) ?? v, cause));
      const cr = creatureSrc(examined);
      if (cr) {
        // 遠程武器看得到、在射程內就直接射；不然先走到旁邊
        if (game.hero.ranged && game.fight.foe(cr.id) && inRange(cr)) return attackAt(cr);
        return void approach(cr, (cause) => attackAt(creatureSrc(examined) ?? cr, cause));
      }
      const door = examined && game.doorAt(examined);
      if (door) return void approach(door, (cause) => unlockAt(door, cause));
      const src = (examined && game.sourceAt(examined)) || game.sourceAt(player());
      if (src) approach(src, (cause) => gatherAt(src, cause));
    },
    // 要畫的路線（action-targets.js）
    shownPath() {
      return targets.shownPath(examined, walker.steps);
    },
  };
}
